using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Platform;
using LifeFitAI.SharedKernel.Results;

namespace LifeFitAI.Application.Platform;

/// <summary>Checks a one-time order with Razorpay and returns the captured payment only when its amount matches the signup price.</summary>
public static class RazorpayOrderSettlement
{
    public static async Task<Result<RazorpayRemotePayment?>> CapturedAsync(IRazorpayGateway gateway, string keyId, string secret, SaasSubscription local, TenantSignup signup, CancellationToken cancellationToken)
    {
        if (signup.PriceSnapshot is not decimal price || !RazorpayMoney.TryMinor(price, signup.CurrencySnapshot, out var minor, out var currency))
        {
            return Result.Failure<RazorpayRemotePayment?>(SignupErrors.PaymentNotVerified);
        }

        var order = await gateway.GetOrderAsync(keyId, secret, local.RazorpaySubscriptionId, cancellationToken).ConfigureAwait(false);
        if (order.IsFailure)
        {
            return Result.Failure<RazorpayRemotePayment?>(order.Error);
        }

        if (order.Value.AmountMinor != minor || !string.Equals(order.Value.Currency, currency, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<RazorpayRemotePayment?>(SignupErrors.PaymentNotVerified);
        }

        if (!order.Value.Paid)
        {
            return Result.Success<RazorpayRemotePayment?>(null);
        }

        var payment = await gateway.FindCapturedPaymentAsync(keyId, secret, local.RazorpaySubscriptionId, cancellationToken).ConfigureAwait(false);
        if (payment.IsFailure)
        {
            return Result.Failure<RazorpayRemotePayment?>(payment.Error);
        }

        return payment.Value is null || (payment.Value.AmountMinor == minor && string.Equals(payment.Value.Currency, currency, StringComparison.OrdinalIgnoreCase))
            ? payment
            : Result.Failure<RazorpayRemotePayment?>(SignupErrors.PaymentNotVerified);
    }
}
