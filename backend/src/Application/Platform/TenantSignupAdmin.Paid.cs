using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Results;

namespace LifeFitAI.Application.Platform;

public sealed partial class TenantSignupAdminHandler
{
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
        if (string.IsNullOrWhiteSpace(payment.Provider) || string.IsNullOrWhiteSpace(payment.ProviderReference) || signup.Status is not (TenantSignupStatus.AwaitingPayment or TenantSignupStatus.ProvisioningFailed) || (!captured && !authorized))
        {
            return Result.Failure<TenantSignupStatusResponse>(SignupErrors.PaymentNotVerified);
        }

        // The customer has paid, so a plan retired or deleted after checkout must not strand the signup.
        var plan = await _plans.GetPlanIncludingDeletedAsync(signup.SelectedPlanId, cancellationToken).ConfigureAwait(false);
        if (plan is null)
        {
            return Result.Failure<TenantSignupStatusResponse>(await RecordPaidFailureAsync(signup, captured, payment, SignupErrors.PlanUnavailable, cancellationToken).ConfigureAwait(false));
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
                provisioned = await new SignupActivation(_provisioning, _audit, _clock, _client).ProvisionAsync(signup, plan, SignupPaymentStatus.Paid, ct, allowInactivePlan: true).ConfigureAwait(false);
                await AuditAsync(signup, "SignupPaymentVerified", payment.ProviderReference, ct).ConfigureAwait(false);
                await _unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (TenantSignupHandler.SignupRejectedException exception)
        {
            return Result.Failure<TenantSignupStatusResponse>(await RecordPaidFailureAsync(signup, captured, payment, exception.Error, cancellationToken).ConfigureAwait(false));
        }

        string? setupPath = null;
        if (provisioned is not null)
        {
            setupPath = await QueueSetupAsync(signup, provisioned, cancellationToken).ConfigureAwait(false);
        }

        return Result.Success(SignupDisplay.From(signup) with { SetupPath = string.IsNullOrWhiteSpace(setupPath) ? null : setupPath });
    }

    private async Task<Error> RecordPaidFailureAsync(TenantSignup signup, bool captured, VerifiedPaymentContext payment, Error error, CancellationToken cancellationToken)
    {
        if (captured)
        {
            signup.MarkPaymentCaptured(payment.Amount, payment.Currency.ToUpperInvariant());
        }
        else
        {
            signup.MarkSubscriptionAuthorized();
        }

        signup.Fail(error.Description);
        await AuditAsync(signup, "SignupProvisioningFailed", error.Code, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return error;
    }
}
