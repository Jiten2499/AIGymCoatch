using FluentValidation;
using LifeFitAI.Application.Email;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Licensing;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Platform;

public sealed record CreateTenantSignupCommand(
    string BusinessName,
    string BusinessType,
    string BusinessEmail,
    string BusinessPhone,
    string Country,
    string State,
    string City,
    string Address,
    string PostalCode,
    string? Website,
    string OwnerName,
    string OwnerEmail,
    string OwnerPhone,
    string Designation,
    Guid PlanId,
    string BillingPeriod) : IRequest<Result<TenantSignupCreated>>;

public sealed class CreateTenantSignupCommandValidator : AbstractValidator<CreateTenantSignupCommand>
{
    public CreateTenantSignupCommandValidator()
    {
        RuleFor(command => command.BusinessName).NotEmpty().MaximumLength(200);
        RuleFor(command => command.BusinessType).Must(type => Enum.TryParse<TenantType>(type, out var parsed) && RoleNames.IsBusiness(parsed));
        RuleFor(command => command.BusinessEmail).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(command => command.OwnerEmail).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(command => command.OwnerName).NotEmpty().MaximumLength(200);
        RuleFor(command => command.Designation).NotEmpty().MaximumLength(80);
        RuleFor(command => command.Country).NotEmpty().MaximumLength(80);
        RuleFor(command => command.State).NotEmpty().MaximumLength(80);
        RuleFor(command => command.City).NotEmpty().MaximumLength(80);
        RuleFor(command => command.Address).NotEmpty().MaximumLength(300);
        RuleFor(command => command.PostalCode).NotEmpty().MaximumLength(20);
        RuleFor(command => command.Website).MaximumLength(200);
        RuleFor(command => command.BusinessPhone).Must(PhoneOk);
        RuleFor(command => command.OwnerPhone).Must(PhoneOk);
        RuleFor(command => command.PlanId).NotEmpty();
        RuleFor(command => command.BillingPeriod).Must(period => period is "Free" or "Monthly" or "Yearly");
    }

    private static bool PhoneOk(string? phone) =>
        !string.IsNullOrWhiteSpace(phone) && phone.Count(char.IsDigit) is >= 8 and <= 15 && phone.Length <= 32;
}

public sealed record VerifyTenantSignupCommand(string Token) : IRequest<Result<TenantSignupStatusResponse>>;

public sealed class VerifyTenantSignupCommandValidator : AbstractValidator<VerifyTenantSignupCommand>
{
    public VerifyTenantSignupCommandValidator() => RuleFor(command => command.Token).NotEmpty().MaximumLength(200);
}

public sealed record ResendTenantSignupVerificationCommand(string Reference) : IRequest<Result>;

public sealed class ResendTenantSignupVerificationCommandValidator : AbstractValidator<ResendTenantSignupVerificationCommand>
{
    public ResendTenantSignupVerificationCommandValidator() => RuleFor(command => command.Reference).NotEmpty().MaximumLength(32);
}

public sealed record GetTenantSignupStatusQuery(string Reference) : IRequest<Result<TenantSignupStatusResponse>>;

public sealed class GetTenantSignupStatusQueryValidator : AbstractValidator<GetTenantSignupStatusQuery>
{
    public GetTenantSignupStatusQueryValidator() => RuleFor(query => query.Reference).NotEmpty().MaximumLength(32);
}

public sealed partial class TenantSignupHandler :
    IRequestHandler<CreateTenantSignupCommand, Result<TenantSignupCreated>>,
    IRequestHandler<VerifyTenantSignupCommand, Result<TenantSignupStatusResponse>>,
    IRequestHandler<ResendTenantSignupVerificationCommand, Result>,
    IRequestHandler<GetTenantSignupStatusQuery, Result<TenantSignupStatusResponse>>
{
    private readonly ITenantSignupStore _signups;
    private readonly ILicenseAdminStore _plans;
    private readonly ISecretTokenFactory _tokens;
    private readonly ISignupMailer _mailer;
    private readonly IAccountActivationMailer _activation;
    private readonly ITenantProvisioningService _provisioning;
    private readonly IAuditLogRepository _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IClientContext _client;

    public TenantSignupHandler(
        ITenantSignupStore signups,
        ILicenseAdminStore plans,
        ISecretTokenFactory tokens,
        ISignupMailer mailer,
        IAccountActivationMailer activation,
        ITenantProvisioningService provisioning,
        IAuditLogRepository audit,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IClientContext client)
    {
        _signups = signups;
        _plans = plans;
        _tokens = tokens;
        _mailer = mailer;
        _activation = activation;
        _provisioning = provisioning;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _client = client;
    }

    public async Task<Result<TenantSignupCreated>> Handle(CreateTenantSignupCommand request, CancellationToken cancellationToken)
    {
        var ownerEmail = request.OwnerEmail.Trim().ToLowerInvariant();
        var plan = await _plans.GetPlanAsync(request.PlanId, cancellationToken).ConfigureAwait(false);
        if (!SignupPlanRules.TryOffer(plan, request.BillingPeriod, out var period, out var price, out var currency))
        {
            var visible = plan is { ShowOnWebsite: true, Status: PlanStatus.Active };
            return Result.Failure<TenantSignupCreated>(visible ? SignupErrors.PeriodUnsupported : SignupErrors.PlanUnavailable);
        }

        if (await _signups.OwnerEmailExistsAsync(ownerEmail, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure<TenantSignupCreated>(SignupErrors.EmailRegistered);
        }

        var open = await _signups.FindOpenByOwnerEmailAsync(ownerEmail, cancellationToken).ConfigureAwait(false);
        if (open is not null)
        {
            return await ResumeAsync(open, request, plan!, period, price, currency, cancellationToken).ConfigureAwait(false);
        }

        if (await _signups.PhoneTakenAsync(request.OwnerPhone.Trim(), cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure<TenantSignupCreated>(SignupErrors.PhoneInUse);
        }

        if (await _signups.BusinessNameTakenAsync(request.BusinessName, ownerEmail, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure<TenantSignupCreated>(SignupErrors.BusinessNameUsed);
        }

        var now = _clock.UtcNow;
        var signup = TenantSignup.CreatePending(Guid.NewGuid(), TenantSignup.NewReference(), request.BusinessName, request.BusinessType, request.BusinessEmail, request.BusinessPhone, request.Country, request.State, request.City, request.Address, request.PostalCode, request.Website, request.OwnerName, ownerEmail, request.OwnerPhone, request.Designation, plan!.Id, plan.Name, period, price, currency, plan.FreeSelfService && price is null or 0, now);
        await _signups.AddAsync(signup, cancellationToken).ConfigureAwait(false);
        await AuditAsync(signup, "SignupCreated", signup.PlanNameSnapshot, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        var raw = await IssueTokenAsync(signup, now, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await _mailer.SendVerificationAsync(signup, raw, now.AddMinutes(TenantSignup.VerificationMinutes), cancellationToken).ConfigureAwait(false);
        return Result.Success(new TenantSignupCreated(signup.SignupReference, signup.Status.ToString(), SignupDisplay.MaskEmail(signup.OwnerEmail), signup.ExpiresAt));
    }

    public async Task<Result<TenantSignupStatusResponse>> Handle(VerifyTenantSignupCommand request, CancellationToken cancellationToken)
    {
        var token = await _signups.TokenByHashAsync(_tokens.Hash(request.Token.Trim()), cancellationToken).ConfigureAwait(false);
        if (token is null)
        {
            return Result.Failure<TenantSignupStatusResponse>(SignupErrors.VerificationInvalid);
        }

        var signup = await _signups.FindAsync(token.TenantSignupId, cancellationToken).ConfigureAwait(false);
        if (signup is null || signup.Status is TenantSignupStatus.Cancelled or TenantSignupStatus.Rejected)
        {
            return Result.Failure<TenantSignupStatusResponse>(SignupErrors.VerificationInvalid);
        }

        if (token.ConsumedAt is not null || signup.Status is TenantSignupStatus.Completed or TenantSignupStatus.AwaitingPayment or TenantSignupStatus.Provisioning)
        {
            return Result.Success(SignupDisplay.From(signup));
        }

        var now = _clock.UtcNow;
        if (!token.IsActive(now) || signup.ExpiresAt <= now)
        {
            return Result.Failure<TenantSignupStatusResponse>(SignupErrors.VerificationInvalid);
        }

        if (signup.PaymentStatus == SignupPaymentStatus.NotRequired && await _signups.PhoneTakenAsync(signup.OwnerPhone, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure<TenantSignupStatusResponse>(SignupErrors.PhoneInUse);
        }

        var plan = await _plans.GetPlanAsync(signup.SelectedPlanId, cancellationToken).ConfigureAwait(false);
        if (plan is null || plan.Status != PlanStatus.Active)
        {
            return Result.Failure<TenantSignupStatusResponse>(SignupErrors.PlanUnavailable);
        }

        TenantProvisioningResult? provisioned = null;
        try
        {
            await _unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                token.Consume(now);
                signup.MarkEmailVerified(now);
                if (signup.PaymentStatus == SignupPaymentStatus.NotRequired)
                {
                    provisioned = await new SignupActivation(_provisioning, _audit, _clock, _client).ProvisionAsync(signup, plan, SignupPaymentStatus.NotRequired, ct).ConfigureAwait(false);
                }
                else
                {
                    signup.MarkAwaitingPayment();
                    await AuditAsync(signup, "SignupAwaitingPayment", signup.PlanNameSnapshot, ct).ConfigureAwait(false);
                }

                await _unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (SignupRejectedException exception)
        {
            return Result.Failure<TenantSignupStatusResponse>(exception.Error);
        }

        if (provisioned is not null)
        {
            await QueueSetupAsync(signup, provisioned, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await _mailer.SendReceivedAsync(signup, cancellationToken).ConfigureAwait(false);
        }

        return Result.Success(SignupDisplay.From(signup));
    }

    public async Task<Result> Handle(ResendTenantSignupVerificationCommand request, CancellationToken cancellationToken)
    {
        var signup = await _signups.FindByReferenceAsync(request.Reference.Trim(), cancellationToken).ConfigureAwait(false);
        if (signup is null || signup.Status != TenantSignupStatus.EmailVerificationPending)
        {
            return Result.Failure(SignupErrors.VerificationInvalid);
        }

        var now = _clock.UtcNow;
        if (signup.LastVerificationSentAt is DateTime sent && now - sent < TimeSpan.FromMinutes(1))
        {
            return Result.Failure(SignupErrors.ResendCooldown);
        }

        var raw = await IssueTokenAsync(signup, now, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await _mailer.SendVerificationAsync(signup, raw, now.AddMinutes(TenantSignup.VerificationMinutes), cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    public async Task<Result<TenantSignupStatusResponse>> Handle(GetTenantSignupStatusQuery request, CancellationToken cancellationToken)
    {
        var signup = await _signups.FindByReferenceAsync(request.Reference.Trim(), cancellationToken).ConfigureAwait(false);
        return signup is null
            ? Result.Failure<TenantSignupStatusResponse>(SignupErrors.NotFound)
            : Result.Success(SignupDisplay.From(signup));
    }

    private async Task<Result<TenantSignupCreated>> ResumeAsync(TenantSignup signup, CreateTenantSignupCommand request, PlanDefinition plan, SignupBillingPeriod period, decimal? price, string? currency, CancellationToken cancellationToken)
    {
        if (await _signups.PhoneTakenAsync(request.OwnerPhone.Trim(), cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure<TenantSignupCreated>(SignupErrors.PhoneInUse);
        }

        if (!signup.RevisePending(request.BusinessName, request.BusinessType, request.BusinessEmail, request.BusinessPhone, request.Country, request.State, request.City, request.Address, request.PostalCode, request.Website, request.OwnerName, request.OwnerPhone, request.Designation, plan.Id, plan.Name, period, price, currency, plan.FreeSelfService && price is null or 0))
        {
            return Result.Failure<TenantSignupCreated>(SignupErrors.Conflict);
        }

        if (await _signups.BusinessNameTakenAsync(request.BusinessName, signup.OwnerEmail, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure<TenantSignupCreated>(SignupErrors.BusinessNameUsed);
        }

        if (signup.Status == TenantSignupStatus.AwaitingPayment)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success(new TenantSignupCreated(signup.SignupReference, signup.Status.ToString(), SignupDisplay.MaskEmail(signup.OwnerEmail), signup.ExpiresAt));
        }

        var now = _clock.UtcNow;
        if (signup.LastVerificationSentAt is DateTime sent && now - sent < TimeSpan.FromMinutes(1))
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success(new TenantSignupCreated(signup.SignupReference, signup.Status.ToString(), SignupDisplay.MaskEmail(signup.OwnerEmail), signup.ExpiresAt));
        }

        var raw = await IssueTokenAsync(signup, now, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await _mailer.SendVerificationAsync(signup, raw, now.AddMinutes(TenantSignup.VerificationMinutes), cancellationToken).ConfigureAwait(false);
        return Result.Success(new TenantSignupCreated(signup.SignupReference, signup.Status.ToString(), SignupDisplay.MaskEmail(signup.OwnerEmail), signup.ExpiresAt));
    }
}
