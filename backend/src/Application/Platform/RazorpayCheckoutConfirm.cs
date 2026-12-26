using LifeFitAI.Application.Email;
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
        var signed = local is not null && RazorpayOrders.IsOrder(local.RazorpaySubscriptionId) ? $"{request.SubscriptionId}|{request.PaymentId}" : $"{request.PaymentId}|{request.SubscriptionId}";
        if (signup is null || local is null || local.RazorpaySubscriptionId != request.SubscriptionId || string.IsNullOrWhiteSpace(secret) || !RazorpaySignatures.Matches(secret, signed, request.Signature))
        {
            return Result.Failure<TenantSignupStatusResponse>(SignupErrors.PaymentNotVerified);
        }

        if (RazorpayOrders.IsOrder(local.RazorpaySubscriptionId))
        {
            return await ConfirmOrderAsync(signup, local, setting!.KeyId!, secret, cancellationToken).ConfigureAwait(false);
        }

        var remote = await ReadSubscriptionAsync(setting!.KeyId!, secret, local, cancellationToken).ConfigureAwait(false);
        if (remote is not null && remote.PlanId != local.RazorpayPlanId)
        {
            return Result.Failure<TenantSignupStatusResponse>(SignupErrors.PaymentNotVerified);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        if (signup.Status == TenantSignupStatus.Completed)
        {
            return Result.Success(await WithSetupPathAsync(signup, null, cancellationToken).ConfigureAwait(false));
        }

        if (local.Status is "Cancelled" or "Failed" or "Halted" || signup.Status is not (TenantSignupStatus.AwaitingPayment or TenantSignupStatus.ProvisioningFailed) || signup.PriceSnapshot is null || signup.CurrencySnapshot is null)
        {
            return Result.Success(SignupDisplay.From(signup));
        }

        // A verified payment signature proves the customer paid; provisioning does not wait for Razorpay's status to settle.
        var completed = await _sender.Send(new CompletePaidTenantSignupCommand(signup.Id, new VerifiedPaymentContext("Razorpay", local.RazorpaySubscriptionId, signup.PriceSnapshot.Value, signup.CurrencySnapshot, false, true)), cancellationToken).ConfigureAwait(false);
        var provisioned = await _signups.FindByReferenceAsync(signup.SignupReference, cancellationToken).ConfigureAwait(false);
        if (completed.IsSuccess && provisioned?.CreatedTenantId is Guid tenantId)
        {
            local.LinkTenant(tenantId, _clock.UtcNow);
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        if (completed.IsFailure || provisioned is null)
        {
            return completed;
        }

        return Result.Success(await WithSetupPathAsync(provisioned, completed.Value.SetupPath, cancellationToken).ConfigureAwait(false));
    }

    public async Task<Result<SignupSetupPathResponse>> Handle(GetSignupSetupPathCommand request, CancellationToken cancellationToken)
    {
        var signup = await _signups.FindByReferenceAsync(request.Reference.Trim(), cancellationToken).ConfigureAwait(false);
        if (signup is null)
        {
            return Result.Failure<SignupSetupPathResponse>(SignupErrors.NotFound);
        }

        if (signup.Status != TenantSignupStatus.Completed)
        {
            return Result.Failure<SignupSetupPathResponse>(SignupErrors.PaymentNotVerified);
        }

        var ready = await WithSetupPathAsync(signup, null, cancellationToken).ConfigureAwait(false);
        return Result.Success(new SignupSetupPathResponse(ready.SetupPath));
    }

    private async Task<TenantSignupStatusResponse> WithSetupPathAsync(TenantSignup signup, string? setupPath, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(setupPath))
        {
            return SignupDisplay.From(signup) with { SetupPath = setupPath };
        }

        if (signup.CreatedAdministratorId is not Guid userId || signup.CreatedTenantId is not Guid tenantId)
        {
            return SignupDisplay.From(signup);
        }

        var names = SignupDisplay.SplitName(signup.OwnerName);
        var issued = await _activation.IssueSetupPathAsync(new AccountActivationNotice(userId, signup.OwnerEmail, names.First, names.Last, RoleNames.GymOwner, tenantId, signup.BusinessName, false, signup.PlanNameSnapshot), cancellationToken).ConfigureAwait(false);
        return SignupDisplay.From(signup) with { SetupPath = string.IsNullOrWhiteSpace(issued) ? null : issued };
    }

    private async Task<Result<TenantSignupStatusResponse>> ConfirmOrderAsync(TenantSignup signup, SaasSubscription local, string keyId, string secret, CancellationToken cancellationToken)
    {
        if (signup.Status == TenantSignupStatus.Completed)
        {
            return Result.Success(await WithSetupPathAsync(signup, null, cancellationToken).ConfigureAwait(false));
        }

        var paid = await RazorpayOrderSettlement.CapturedAsync(_gateway, keyId, secret, local, signup, cancellationToken).ConfigureAwait(false);
        if (paid.IsFailure)
        {
            return Result.Failure<TenantSignupStatusResponse>(paid.Error);
        }

        if (paid.Value is null || signup.Status is not (TenantSignupStatus.AwaitingPayment or TenantSignupStatus.ProvisioningFailed) || signup.PriceSnapshot is null || signup.CurrencySnapshot is null)
        {
            return Result.Success(SignupDisplay.From(signup));
        }

        local.NotePayment(paid.Value.Id, "captured", _clock.UtcNow);
        local.Move("Active", null, null, null, _clock.UtcNow);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        var completed = await _sender.Send(new CompletePaidTenantSignupCommand(signup.Id, new VerifiedPaymentContext("Razorpay", paid.Value.Id, signup.PriceSnapshot.Value, signup.CurrencySnapshot, true, false)), cancellationToken).ConfigureAwait(false);
        var provisioned = await _signups.FindByReferenceAsync(signup.SignupReference, cancellationToken).ConfigureAwait(false);
        if (completed.IsSuccess && provisioned?.CreatedTenantId is Guid tenantId)
        {
            local.LinkTenant(tenantId, _clock.UtcNow);
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return completed.IsFailure || provisioned is null
            ? completed
            : Result.Success(await WithSetupPathAsync(provisioned, completed.Value.SetupPath, cancellationToken).ConfigureAwait(false));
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
