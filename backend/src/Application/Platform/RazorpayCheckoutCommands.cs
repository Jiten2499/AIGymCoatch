using FluentValidation;
using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.Email;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Licensing;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Platform;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Platform;

public sealed record StartRazorpayCheckoutCommand(string Reference) : IRequest<Result<RazorpayCheckoutSession>>;

public sealed record ConfirmRazorpayCheckoutCommand(string Reference, string PaymentId, string SubscriptionId, string Signature) : IRequest<Result<TenantSignupStatusResponse>>;

public sealed record GetSignupSetupPathCommand(string Reference) : IRequest<Result<SignupSetupPathResponse>>;

public sealed record SignupSetupPathResponse(string? SetupPath);

public sealed record ListSaasSubscriptionsQuery : IRequest<Result<IReadOnlyList<SaasSubscriptionView>>>;

public sealed record GetMySaasBillingQuery : IRequest<Result<IReadOnlyList<SaasSubscriptionView>>>;

public sealed class StartRazorpayCheckoutValidator : AbstractValidator<StartRazorpayCheckoutCommand>
{
    public StartRazorpayCheckoutValidator() => RuleFor(command => command.Reference).NotEmpty();
}

public sealed class ConfirmRazorpayCheckoutValidator : AbstractValidator<ConfirmRazorpayCheckoutCommand>
{
    public ConfirmRazorpayCheckoutValidator()
    {
        RuleFor(command => command.Reference).NotEmpty();
        RuleFor(command => command.PaymentId).NotEmpty();
        RuleFor(command => command.SubscriptionId).NotEmpty();
        RuleFor(command => command.Signature).NotEmpty();
    }
}

public sealed partial class RazorpayCheckoutHandler :
    IRequestHandler<StartRazorpayCheckoutCommand, Result<RazorpayCheckoutSession>>,
    IRequestHandler<ConfirmRazorpayCheckoutCommand, Result<TenantSignupStatusResponse>>,
    IRequestHandler<GetSignupSetupPathCommand, Result<SignupSetupPathResponse>>,
    IRequestHandler<ListSaasSubscriptionsQuery, Result<IReadOnlyList<SaasSubscriptionView>>>,
    IRequestHandler<GetMySaasBillingQuery, Result<IReadOnlyList<SaasSubscriptionView>>>
{
    private readonly ITenantSignupStore _signups;
    private readonly IRazorpayStore _store;
    private readonly IRazorpayGateway _gateway;
    private readonly IRazorpaySecretProtector _secrets;
    private readonly ICurrentActor _actor;
    private readonly IRoleRepository _roles;
    private readonly IPermissionService _permissions;
    private readonly ISender _sender;
    private readonly IAccountActivationMailer _activation;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public RazorpayCheckoutHandler(ITenantSignupStore signups, IRazorpayStore store, IRazorpayGateway gateway, IRazorpaySecretProtector secrets, ICurrentActor actor, IRoleRepository roles, IPermissionService permissions, ISender sender, IAccountActivationMailer activation, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    {
        _signups = signups;
        _store = store;
        _gateway = gateway;
        _secrets = secrets;
        _actor = actor;
        _roles = roles;
        _permissions = permissions;
        _sender = sender;
        _activation = activation;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<Result<RazorpayCheckoutSession>> Handle(StartRazorpayCheckoutCommand request, CancellationToken cancellationToken)
    {
        var signup = await ReadySignupAsync(request.Reference, cancellationToken).ConfigureAwait(false);
        if (signup.IsFailure)
        {
            return Result.Failure<RazorpayCheckoutSession>(signup.Error);
        }

        var ready = await ReadyGatewayAsync(signup.Value, cancellationToken).ConfigureAwait(false);
        if (ready.IsFailure)
        {
            return Result.Failure<RazorpayCheckoutSession>(ready.Error);
        }

        var existing = await _store.SubscriptionForSignupAsync(signup.Value.Id, cancellationToken).ConfigureAwait(false);
        if (existing is not null && existing.MatchesOffer(signup.Value.PriceSnapshot!.Value, signup.Value.CurrencySnapshot!, ready.Value.Mapping.RazorpayPlanId!))
        {
            return Result.Success(Session(ready.Value.Setting, signup.Value, ready.Value.Mapping, existing.RazorpaySubscriptionId));
        }

        if (existing is not null && !existing.CanReplace())
        {
            return Result.Failure<RazorpayCheckoutSession>(SignupErrors.Conflict);
        }

        var cycles = signup.Value.BillingPeriod == SignupBillingPeriod.Yearly ? 5 : 12;
        var created = await _gateway.CreateSubscriptionAsync(ready.Value.Setting.KeyId!, ready.Value.Secret, ready.Value.Mapping.RazorpayPlanId!, cycles, signup.Value.Id.ToString("D"), signup.Value.SignupReference, cancellationToken).ConfigureAwait(false);
        if (created.IsFailure)
        {
            return Result.Failure<RazorpayCheckoutSession>(created.Error);
        }

        if (existing is null)
        {
            await _store.AddSubscriptionAsync(SaasSubscription.Open(Guid.NewGuid(), signup.Value.Id, signup.Value.SelectedPlanId, signup.Value.BillingPeriod.ToString(), signup.Value.PriceSnapshot!.Value, signup.Value.CurrencySnapshot!, ready.Value.Setting.Environment, ready.Value.Mapping.RazorpayPlanId!, created.Value.Id, _clock.UtcNow), cancellationToken).ConfigureAwait(false);
        }
        else
        {
            existing.Retarget(signup.Value.SelectedPlanId, signup.Value.BillingPeriod.ToString(), signup.Value.PriceSnapshot!.Value, signup.Value.CurrencySnapshot!, ready.Value.Setting.Environment, ready.Value.Mapping.RazorpayPlanId!, created.Value.Id, _clock.UtcNow);
        }

        signup.Value.RememberRazorpay(ready.Value.Mapping.RazorpayPlanId!, created.Value.Id);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(Session(ready.Value.Setting, signup.Value, ready.Value.Mapping, created.Value.Id));
    }

    public async Task<Result<IReadOnlyList<SaasSubscriptionView>>> Handle(ListSaasSubscriptionsQuery request, CancellationToken cancellationToken)
    {
        if (_actor.UserId is not Guid userId || _actor.TenantId is not Guid tenantId)
        {
            return Result.Failure<IReadOnlyList<SaasSubscriptionView>>(IdentityErrors.InvalidCredentials);
        }

        var roles = await _roles.GetRoleNamesAsync(userId, tenantId, cancellationToken).ConfigureAwait(false);
        if (!roles.Contains(RoleNames.SuperAdmin, StringComparer.Ordinal) || !await _permissions.HasPermissionAsync(userId, tenantId, PermissionCodes.PlatformAdmin, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure<IReadOnlyList<SaasSubscriptionView>>(IdentityErrors.Forbidden);
        }

        return Result.Success(await _store.ListForAdminAsync(cancellationToken).ConfigureAwait(false));
    }

    public async Task<Result<IReadOnlyList<SaasSubscriptionView>>> Handle(GetMySaasBillingQuery request, CancellationToken cancellationToken)
    {
        if (_actor.UserId is not Guid || _actor.TenantId is not Guid tenantId)
        {
            return Result.Failure<IReadOnlyList<SaasSubscriptionView>>(IdentityErrors.InvalidCredentials);
        }

        return Result.Success(await _store.ListForTenantAsync(tenantId, cancellationToken).ConfigureAwait(false));
    }

    private async Task<Result<TenantSignup>> ReadySignupAsync(string reference, CancellationToken cancellationToken)
    {
        var signup = await _signups.FindByReferenceAsync(reference.Trim(), cancellationToken).ConfigureAwait(false);
        if (signup is null)
        {
            return Result.Failure<TenantSignup>(SignupErrors.NotFound);
        }

        if (signup.Status != TenantSignupStatus.AwaitingPayment || signup.EmailVerifiedAt is null || signup.ExpiresAt <= _clock.UtcNow || signup.PriceSnapshot is null || signup.CurrencySnapshot is null)
        {
            return Result.Failure<TenantSignup>(SignupErrors.Conflict);
        }

        return Result.Success(signup);
    }

    private async Task<Result<(RazorpayEnvironmentSetting Setting, string Secret, RazorpayPlanMapping Mapping)>> ReadyGatewayAsync(TenantSignup signup, CancellationToken cancellationToken)
    {
        var setting = await _store.CheckoutSettingAsync(cancellationToken).ConfigureAwait(false);
        var secret = setting?.ProtectedKeySecret is string protectedSecret ? _secrets.Unprotect(protectedSecret) : null;
        if (setting is null || !setting.Enabled || string.IsNullOrWhiteSpace(setting.KeyId) || string.IsNullOrWhiteSpace(secret))
        {
            return Result.Failure<(RazorpayEnvironmentSetting, string, RazorpayPlanMapping)>(SignupErrors.RazorpayNotReady);
        }

        if (!RazorpayMoney.TryMinor(signup.PriceSnapshot!.Value, signup.CurrencySnapshot, out var minor, out var currency))
        {
            return Result.Failure<(RazorpayEnvironmentSetting, string, RazorpayPlanMapping)>(SignupErrors.PlanUnavailable);
        }

        var mapping = await _store.MappingForAmountAsync(signup.SelectedPlanId, signup.BillingPeriod.ToString(), setting.Environment, minor, currency, cancellationToken).ConfigureAwait(false);
        return mapping?.RazorpayPlanId is null
            ? Result.Failure<(RazorpayEnvironmentSetting, string, RazorpayPlanMapping)>(SignupErrors.RazorpayNotReady)
            : Result.Success((setting, secret, mapping));
    }

    private static RazorpayCheckoutSession Session(RazorpayEnvironmentSetting setting, TenantSignup signup, RazorpayPlanMapping mapping, string subscriptionId) =>
        new(setting.KeyId!, subscriptionId, "Growventur", $"{signup.PlanNameSnapshot} · {BusinessPlanLabels.TermLabel(RazorpayPlanTerm.Months(mapping))}", signup.PriceSnapshot!.Value, signup.CurrencySnapshot!, signup.BusinessName, signup.OwnerEmail);
}
