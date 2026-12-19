using FluentValidation;
using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Email;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Licensing;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Platform;

public sealed record ListTenantSignupsQuery(string? Status, string? Term, int Page, int PageSize) : IRequest<Result<PageResult<TenantSignupAdminItem>>>;

public sealed record GetTenantSignupQuery(Guid Id) : IRequest<Result<TenantSignupAdminDetail>>;

public sealed record CancelTenantSignupCommand(Guid Id) : IRequest<Result>;

public sealed record ExpireTenantSignupCommand(Guid Id) : IRequest<Result>;

public sealed record RetryTenantSignupCommand(Guid Id) : IRequest<Result>;

public sealed record ResendTenantSignupSetupCommand(Guid Id) : IRequest<Result>;

public sealed record ResendTenantSignupVerificationByAdminCommand(Guid Id) : IRequest<Result>;

public sealed record CompletePaidTenantSignupCommand(Guid SignupId, VerifiedPaymentContext Payment) : IRequest<Result<TenantSignupStatusResponse>>;

public sealed class CompletePaidTenantSignupCommandValidator : AbstractValidator<CompletePaidTenantSignupCommand>
{
    public CompletePaidTenantSignupCommandValidator()
    {
        RuleFor(command => command.SignupId).NotEmpty();
        RuleFor(command => command.Payment).NotNull();
    }
}

/// <summary>
/// Trusted payment completion. A future Razorpay webhook verifies the provider payload,
/// then sends this command. There is no public endpoint. The client cannot supply the context.
/// </summary>
public sealed partial class TenantSignupAdminHandler :
    IRequestHandler<ListTenantSignupsQuery, Result<PageResult<TenantSignupAdminItem>>>,
    IRequestHandler<GetTenantSignupQuery, Result<TenantSignupAdminDetail>>,
    IRequestHandler<CancelTenantSignupCommand, Result>,
    IRequestHandler<ExpireTenantSignupCommand, Result>,
    IRequestHandler<RetryTenantSignupCommand, Result>,
    IRequestHandler<ResendTenantSignupSetupCommand, Result>,
    IRequestHandler<ResendTenantSignupVerificationByAdminCommand, Result>,
    IRequestHandler<CompletePaidTenantSignupCommand, Result<TenantSignupStatusResponse>>
{
    private readonly ICurrentActor _actor;
    private readonly IRoleRepository _roles;
    private readonly IPermissionService _permissions;
    private readonly ITenantSignupStore _signups;
    private readonly ILicenseAdminStore _plans;
    private readonly ITenantProvisioningService _provisioning;
    private readonly IAccountActivationMailer _activation;
    private readonly ISecretTokenFactory _tokens;
    private readonly ISignupMailer _mailer;
    private readonly IAuditLogRepository _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IClientContext _client;

    public TenantSignupAdminHandler(ICurrentActor actor, IRoleRepository roles, IPermissionService permissions, ITenantSignupStore signups, ILicenseAdminStore plans, ITenantProvisioningService provisioning, IAccountActivationMailer activation, ISecretTokenFactory tokens, ISignupMailer mailer, IAuditLogRepository audit, IUnitOfWork unitOfWork, IDateTimeProvider clock, IClientContext client)
    {
        _actor = actor;
        _roles = roles;
        _permissions = permissions;
        _signups = signups;
        _plans = plans;
        _provisioning = provisioning;
        _activation = activation;
        _tokens = tokens;
        _mailer = mailer;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _client = client;
    }

    public async Task<Result<PageResult<TenantSignupAdminItem>>> Handle(ListTenantSignupsQuery request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<PageResult<TenantSignupAdminItem>>(denied.Error);
        }

        var page = Math.Max(1, request.Page);
        var size = Math.Clamp(request.PageSize, 1, 100);
        var found = await _signups.SearchAsync(request.Status, request.Term, page, size, cancellationToken).ConfigureAwait(false);
        var items = found.Items.Select(signup => new TenantSignupAdminItem(signup.Id, signup.SignupReference, signup.BusinessName, signup.OwnerName, signup.OwnerEmail, signup.PlanNameSnapshot, signup.BillingPeriod.ToString(), signup.Status.ToString(), signup.EmailVerifiedAt is null ? "Pending" : "Verified", signup.PaymentStatus.ToString(), signup.CreatedAt)).ToArray();
        return Result.Success(new PageResult<TenantSignupAdminItem>(items, page, size, found.Total));
    }

    public async Task<Result<TenantSignupAdminDetail>> Handle(GetTenantSignupQuery request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<TenantSignupAdminDetail>(denied.Error);
        }

        var signup = await _signups.FindAsync(request.Id, cancellationToken).ConfigureAwait(false);
        if (signup is null)
        {
            return Result.Failure<TenantSignupAdminDetail>(SignupErrors.NotFound);
        }

        var history = await _signups.HistoryAsync(signup.Id, cancellationToken).ConfigureAwait(false);
        return Result.Success(Map(signup, history));
    }

    public Task<Result> Handle(CancelTenantSignupCommand request, CancellationToken cancellationToken) =>
        ChangeAsync(request.Id, signup => signup.Cancel(), "SignupCancelled", cancellationToken);

    public Task<Result> Handle(ExpireTenantSignupCommand request, CancellationToken cancellationToken) =>
        ChangeAsync(request.Id, signup => signup.Expire(), "SignupExpired", cancellationToken);

    public async Task<Result> Handle(RetryTenantSignupCommand request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return denied;
        }

        var signup = await _signups.FindAsync(request.Id, cancellationToken).ConfigureAwait(false);
        if (signup is null)
        {
            return Result.Failure(SignupErrors.NotFound);
        }

        if (signup.Status != TenantSignupStatus.ProvisioningFailed || signup.PaymentStatus != SignupPaymentStatus.NotRequired)
        {
            return Result.Failure(signup.PaymentStatus == SignupPaymentStatus.NotRequired ? SignupErrors.Conflict : SignupErrors.PaymentNotVerified);
        }

        var plan = await _plans.GetPlanAsync(signup.SelectedPlanId, cancellationToken).ConfigureAwait(false);
        if (plan is null)
        {
            return Result.Failure(SignupErrors.PlanUnavailable);
        }

        TenantProvisioningResult? provisioned = null;
        try
        {
            await _unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                provisioned = await new SignupActivation(_provisioning, _audit, _clock, _client).ProvisionAsync(signup, plan, SignupPaymentStatus.NotRequired, ct).ConfigureAwait(false);
                await _unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (TenantSignupHandler.SignupRejectedException exception)
        {
            signup.Fail(exception.Error.Description);
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Failure(exception.Error);
        }

        if (provisioned is not null)
        {
            await QueueSetupAsync(signup, provisioned, cancellationToken).ConfigureAwait(false);
        }

        return Result.Success();
    }

    public async Task<Result> Handle(ResendTenantSignupSetupCommand request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return denied;
        }

        var signup = await _signups.FindAsync(request.Id, cancellationToken).ConfigureAwait(false);
        if (signup?.CreatedAdministratorId is not Guid userId || signup.CreatedTenantId is not Guid tenantId || signup.Status != TenantSignupStatus.Completed)
        {
            return Result.Failure(SignupErrors.Conflict);
        }

        return await _activation.ResendAsync(userId, tenantId, RoleNames.GymOwner, signup.BusinessName, cancellationToken).ConfigureAwait(false);
    }

    public async Task<Result> Handle(ResendTenantSignupVerificationByAdminCommand request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return denied;
        }

        var signup = await _signups.FindAsync(request.Id, cancellationToken).ConfigureAwait(false);
        if (signup is null)
        {
            return Result.Failure(SignupErrors.NotFound);
        }

        if (signup.Status != TenantSignupStatus.EmailVerificationPending)
        {
            return Result.Failure(SignupErrors.Conflict);
        }

        var now = _clock.UtcNow;
        if (signup.LastVerificationSentAt is DateTime sent && now - sent < TimeSpan.FromMinutes(1))
        {
            return Result.Failure(SignupErrors.ResendCooldown);
        }

        var raw = _tokens.Create();
        await _signups.RevokeActiveTokensAsync(signup.Id, now, cancellationToken).ConfigureAwait(false);
        await _signups.AddTokenAsync(SignupVerificationToken.Create(Guid.NewGuid(), signup.Id, _tokens.Hash(raw), now, now.AddMinutes(TenantSignup.VerificationMinutes)), cancellationToken).ConfigureAwait(false);
        signup.MarkVerificationSent(now);
        await AuditAsync(signup, "SignupVerificationResent", signup.OwnerEmail, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await _mailer.SendVerificationAsync(signup, raw, now.AddMinutes(TenantSignup.VerificationMinutes), cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    public async Task<Result<TenantSignupStatusResponse>> Handle(CompletePaidTenantSignupCommand request, CancellationToken cancellationToken)
    {
        var signup = await _signups.FindAsync(request.SignupId, cancellationToken).ConfigureAwait(false);
        if (signup is null)
        {
            return Result.Failure<TenantSignupStatusResponse>(SignupErrors.NotFound);
        }

        if (signup.Status == TenantSignupStatus.Completed && signup.CreatedTenantId is not null)
        {
            return Result.Success(SignupDisplay.From(signup));
        }

        var payment = request.Payment;
        var currencyMatches = string.Equals(signup.CurrencySnapshot, payment.Currency, StringComparison.OrdinalIgnoreCase);
        var captured = payment.Captured && currencyMatches && signup.PriceSnapshot == payment.Amount;
        var authorized = payment.SubscriptionAuthorized && currencyMatches && string.Equals(payment.Provider, "Razorpay", StringComparison.Ordinal);
        if (string.IsNullOrWhiteSpace(payment.Provider) || string.IsNullOrWhiteSpace(payment.ProviderReference) || signup.Status != TenantSignupStatus.AwaitingPayment || (!captured && !authorized))
        {
            return Result.Failure<TenantSignupStatusResponse>(SignupErrors.PaymentNotVerified);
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
                if (captured)
                {
                    signup.MarkPaymentCaptured(payment.Amount, payment.Currency.ToUpperInvariant());
                }
                else
                {
                    signup.MarkSubscriptionAuthorized();
                }
                provisioned = await new SignupActivation(_provisioning, _audit, _clock, _client).ProvisionAsync(signup, plan, SignupPaymentStatus.Paid, ct).ConfigureAwait(false);
                await AuditAsync(signup, "SignupPaymentVerified", payment.ProviderReference, ct).ConfigureAwait(false);
                await _unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (TenantSignupHandler.SignupRejectedException exception)
        {
            return Result.Failure<TenantSignupStatusResponse>(exception.Error);
        }

        string? setupPath = null;
        if (provisioned is not null)
        {
            setupPath = await QueueSetupAsync(signup, provisioned, cancellationToken).ConfigureAwait(false);
        }

        return Result.Success(SignupDisplay.From(signup) with { SetupPath = string.IsNullOrWhiteSpace(setupPath) ? null : setupPath });
    }
}
