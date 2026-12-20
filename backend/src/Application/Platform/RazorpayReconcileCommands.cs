using LifeFitAI.Application.Authorization;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Platform;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Platform;

public sealed record ReconcileSignupPaymentCommand(Guid SignupId) : IRequest<Result<TenantSignupStatusResponse>>;

public sealed record ReconcilePendingSignupsCommand : IRequest<Result<int>>;

/// <summary>
/// Asks Razorpay directly whether a signup subscription has been paid, and provisions the tenant when it has.
/// Covers the case where the browser confirmation never reached the API and no webhook arrived.
/// </summary>
public sealed class RazorpayReconcileHandler :
    IRequestHandler<ReconcileSignupPaymentCommand, Result<TenantSignupStatusResponse>>,
    IRequestHandler<ReconcilePendingSignupsCommand, Result<int>>
{
    private readonly ICurrentActor _actor;
    private readonly IRoleRepository _roles;
    private readonly IPermissionService _permissions;
    private readonly ITenantSignupStore _signups;
    private readonly IRazorpayStore _store;
    private readonly IRazorpayGateway _gateway;
    private readonly IRazorpaySecretProtector _secrets;
    private readonly ISender _sender;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public RazorpayReconcileHandler(ICurrentActor actor, IRoleRepository roles, IPermissionService permissions, ITenantSignupStore signups, IRazorpayStore store, IRazorpayGateway gateway, IRazorpaySecretProtector secrets, ISender sender, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    {
        _actor = actor;
        _roles = roles;
        _permissions = permissions;
        _signups = signups;
        _store = store;
        _gateway = gateway;
        _secrets = secrets;
        _sender = sender;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<Result<TenantSignupStatusResponse>> Handle(ReconcileSignupPaymentCommand request, CancellationToken cancellationToken)
    {
        if (await GateAsync(cancellationToken).ConfigureAwait(false) is { IsFailure: true } denied)
        {
            return Result.Failure<TenantSignupStatusResponse>(denied.Error);
        }

        var signup = await _signups.FindAsync(request.SignupId, cancellationToken).ConfigureAwait(false);
        if (signup is null)
        {
            return Result.Failure<TenantSignupStatusResponse>(SignupErrors.NotFound);
        }

        if (signup.Status == TenantSignupStatus.Completed)
        {
            return Result.Success(SignupDisplay.From(signup));
        }

        var outcome = await ReconcileAsync(signup, cancellationToken).ConfigureAwait(false);
        return outcome.IsFailure ? Result.Failure<TenantSignupStatusResponse>(outcome.Error) : Result.Success(SignupDisplay.From(signup));
    }

    public async Task<Result<int>> Handle(ReconcilePendingSignupsCommand request, CancellationToken cancellationToken)
    {
        var settled = 0;
        foreach (var signup in await _signups.ListUnsettledCheckoutsAsync(20, cancellationToken).ConfigureAwait(false))
        {
            try
            {
                if ((await ReconcileAsync(signup, cancellationToken).ConfigureAwait(false)).IsSuccess)
                {
                    settled++;
                }
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                // One unreachable subscription must not stop the rest; the next run retries it.
            }
        }

        return Result.Success(settled);
    }

    private async Task<Result> ReconcileAsync(TenantSignup signup, CancellationToken cancellationToken)
    {
        if (signup.Status is not (TenantSignupStatus.AwaitingPayment or TenantSignupStatus.ProvisioningFailed) || signup.PriceSnapshot is null || signup.CurrencySnapshot is null)
        {
            return Result.Failure(SignupErrors.Conflict);
        }

        var local = await _store.SubscriptionForSignupAsync(signup.Id, cancellationToken).ConfigureAwait(false);
        var setting = local is null ? null : await _store.SettingAsync(local.Environment, cancellationToken).ConfigureAwait(false);
        var secret = setting?.ProtectedKeySecret is string protectedSecret ? _secrets.Unprotect(protectedSecret) : null;
        if (local is null || string.IsNullOrWhiteSpace(setting?.KeyId) || string.IsNullOrWhiteSpace(secret))
        {
            return Result.Failure(SignupErrors.PaymentNotVerified);
        }

        var fetched = await _gateway.GetSubscriptionAsync(setting.KeyId, secret, local.RazorpaySubscriptionId, cancellationToken).ConfigureAwait(false);
        if (fetched.IsFailure)
        {
            return Result.Failure(fetched.Error);
        }

        var remote = fetched.Value;
        var status = RazorpaySubscriptionState.Normalize(remote.Status);
        if (RazorpaySubscriptionState.CanMove(local.Status, status))
        {
            local.Move(status, remote.NextBillingAt, remote.PeriodStart, remote.PeriodEnd, _clock.UtcNow);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        if (!remote.PaymentRecorded || remote.PlanId != local.RazorpayPlanId)
        {
            return Result.Failure(new Error("signup.payment_pending", $"Razorpay shows this subscription as {status} with {remote.PaidCount} payment(s). No payment has been recorded yet."));
        }

        var completed = await _sender.Send(new CompletePaidTenantSignupCommand(signup.Id, new VerifiedPaymentContext("Razorpay", local.RazorpaySubscriptionId, signup.PriceSnapshot.Value, signup.CurrencySnapshot, false, true)), cancellationToken).ConfigureAwait(false);
        if (completed.IsFailure)
        {
            return Result.Failure(completed.Error);
        }

        if (signup.CreatedTenantId is Guid tenantId)
        {
            local.LinkTenant(tenantId, _clock.UtcNow);
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return Result.Success();
    }

    private async Task<Result> GateAsync(CancellationToken cancellationToken)
    {
        if (_actor.UserId is not Guid userId || _actor.TenantId is not Guid tenantId)
        {
            return Result.Failure(IdentityErrors.InvalidCredentials);
        }

        var roles = await _roles.GetRoleNamesAsync(userId, tenantId, cancellationToken).ConfigureAwait(false);
        return roles.Contains(RoleNames.SuperAdmin, StringComparer.Ordinal) && await _permissions.HasPermissionAsync(userId, tenantId, PermissionCodes.PlatformAdmin, cancellationToken).ConfigureAwait(false)
            ? Result.Success()
            : Result.Failure(IdentityErrors.Forbidden);
    }
}
