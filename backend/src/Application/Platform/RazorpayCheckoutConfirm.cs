using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Platform;
using LifeFitAI.SharedKernel.Results;

namespace LifeFitAI.Application.Platform;

public sealed partial class RazorpayCheckoutHandler
{
    public async Task<Result<TenantSignupStatusResponse>> Handle(ConfirmRazorpayCheckoutCommand request, CancellationToken cancellationToken)
    {
        var signup = await _signups.FindByReferenceAsync(request.Reference.Trim(), cancellationToken).ConfigureAwait(false);
        var local = signup is null ? null : await _store.SubscriptionForSignupAsync(signup.Id, cancellationToken).ConfigureAwait(false);
        var setting = local is null ? null : await _store.SettingAsync(local.Environment, cancellationToken).ConfigureAwait(false);
        var secret = setting?.ProtectedKeySecret is string protectedSecret ? _secrets.Unprotect(protectedSecret) : null;
        if (signup is null || local is null || local.RazorpaySubscriptionId != request.SubscriptionId || string.IsNullOrWhiteSpace(secret) || !RazorpaySignatures.Matches(secret, $"{request.PaymentId}|{request.SubscriptionId}", request.Signature))
        {
            return Result.Failure<TenantSignupStatusResponse>(SignupErrors.PaymentNotVerified);
        }

        var remote = await ReadSubscriptionAsync(setting!.KeyId!, secret, local, cancellationToken).ConfigureAwait(false);
        if (remote is not null && remote.PlanId != local.RazorpayPlanId)
        {
            return Result.Failure<TenantSignupStatusResponse>(SignupErrors.PaymentNotVerified);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        if (signup.Status == TenantSignupStatus.Completed)
        {
            return Result.Success(SignupDisplay.From(signup));
        }

        if (local.Status is "Cancelled" or "Failed" or "Halted" || signup.Status != TenantSignupStatus.AwaitingPayment || signup.PriceSnapshot is null || signup.CurrencySnapshot is null)
        {
            return Result.Success(SignupDisplay.From(signup));
        }

        if (remote is not null && !RazorpaySubscriptionState.GrantsAccess(local.Status) && local.Status is not ("Created" or "PendingAuthorization"))
        {
            return Result.Success(SignupDisplay.From(signup));
        }

        var completed = await _sender.Send(new CompletePaidTenantSignupCommand(signup.Id, new VerifiedPaymentContext("Razorpay", local.RazorpaySubscriptionId, signup.PriceSnapshot.Value, signup.CurrencySnapshot, false, true)), cancellationToken).ConfigureAwait(false);
        var provisioned = await _signups.FindByReferenceAsync(signup.SignupReference, cancellationToken).ConfigureAwait(false);
        if (completed.IsSuccess && provisioned?.CreatedTenantId is Guid tenantId)
        {
            local.LinkTenant(tenantId, _clock.UtcNow);
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return completed;
    }

    private async Task<RazorpayRemoteSubscription?> ReadSubscriptionAsync(string keyId, string secret, SaasSubscription local, CancellationToken cancellationToken)
    {
        RazorpayRemoteSubscription? remote = null;
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var fetched = await _gateway.GetSubscriptionAsync(keyId, secret, local.RazorpaySubscriptionId, cancellationToken).ConfigureAwait(false);
            if (fetched.IsSuccess)
            {
                remote = fetched.Value;
                var status = Normalized(remote.Status);
                if (RazorpaySubscriptionState.CanMove(local.Status, status))
                {
                    local.Move(status, remote.NextBillingAt, remote.PeriodStart, remote.PeriodEnd, _clock.UtcNow);
                }

                if (RazorpaySubscriptionState.GrantsAccess(local.Status) || local.Status is "Cancelled" or "Failed" or "Halted")
                {
                    break;
                }
            }

            if (attempt < 2)
            {
                await Task.Delay(400, cancellationToken).ConfigureAwait(false);
            }
        }

        return remote;
    }

    private static string Normalized(string status) => status.ToLowerInvariant() switch
    {
        "authenticated" => "Authenticated",
        "active" => "Active",
        "pending" => "Pending",
        "halted" => "Halted",
        "cancelled" => "Cancelled",
        "completed" => "Completed",
        "paused" => "Paused",
        "created" => "Created",
        _ => status,
    };
}
