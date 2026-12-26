using System.Security.Cryptography;
using System.Text;
using LifeFitAI.Domain.Platform;
using LifeFitAI.SharedKernel.Results;

namespace LifeFitAI.Application.Platform;

public static class RazorpaySignatures
{
    public static bool Matches(string secret, string payload, string? signature)
    {
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(signature))
        {
            return false;
        }

        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payload));
        var expected = Convert.ToHexString(hash).ToLowerInvariant();
        var provided = signature.Trim().ToLowerInvariant();
        var left = Encoding.UTF8.GetBytes(expected);
        var right = Encoding.UTF8.GetBytes(provided);
        return left.Length == right.Length && CryptographicOperations.FixedTimeEquals(left, right);
    }
}

public static class RazorpaySubscriptionState
{
    public static bool GrantsAccess(string status) => status is "Authenticated" or "Active";

    public static bool PaymentFailed(string status) => status is "Halted" or "Cancelled" or "Expired" or "Failed";

    public static string Normalize(string status) => status.ToLowerInvariant() switch
    {
        "authenticated" => "Authenticated",
        "active" => "Active",
        "pending" => "Pending",
        "halted" => "Halted",
        "cancelled" => "Cancelled",
        "completed" => "Completed",
        "paused" => "Paused",
        "created" => "Created",
        "expired" => "Expired",
        _ => status,
    };

    public static string FromEvent(string eventType) => eventType switch
    {
        "subscription.authenticated" => "Authenticated",
        "subscription.activated" or "subscription.charged" or "subscription.resumed" => "Active",
        "subscription.pending" => "Pending",
        "subscription.halted" => "Halted",
        "subscription.cancelled" => "Cancelled",
        "subscription.completed" => "Completed",
        "subscription.paused" => "Paused",
        "payment.failed" or "order.payment_failed" => "PastDue",
        _ => string.Empty,
    };

    public static bool CanMove(string current, string next)
    {
        if (string.Equals(current, next, StringComparison.Ordinal))
        {
            return true;
        }

        return (current, next) switch
        {
            ("Created", "PendingAuthorization" or "Authenticated" or "Active" or "Failed" or "Cancelled") => true,
            ("PendingAuthorization", "Authenticated" or "Active" or "Failed" or "Cancelled") => true,
            ("Failed", "Active") => true,
            ("Authenticated", "Active" or "Pending" or "PastDue" or "Halted" or "Cancelled" or "Paused") => true,
            ("Active", "Pending" or "PastDue" or "Halted" or "Paused" or "Cancelled" or "Completed") => true,
            ("Pending", "Active" or "Halted" or "Cancelled") => true,
            ("PastDue", "Active" or "Halted" or "Cancelled") => true,
            ("Halted", "Active" or "Cancelled") => true,
            ("Paused", "Active" or "Cancelled") => true,
            ("Failed", "PendingAuthorization" or "Authenticated" or "Active" or "Cancelled") => true,
            _ => false,
        };
    }
}

public static class RazorpayMoney
{
    public static bool TryMinor(decimal amount, string? currency, out int minor, out string normalized)
    {
        minor = 0;
        normalized = (currency ?? string.Empty).Trim().ToUpperInvariant();
        if (normalized.Length != 3 || amount <= 0)
        {
            return false;
        }

        var scaled = decimal.Round(amount * 100m, 0, MidpointRounding.AwayFromZero);
        if (scaled > int.MaxValue)
        {
            return false;
        }

        minor = (int)scaled;
        return true;
    }
}

public sealed record RazorpaySettingView(string Environment, bool Enabled, bool Checkout, bool Configured, string? KeyId, bool SecretConfigured, bool WebhookSecretConfigured, string Currency, bool? LastConnectionSucceeded, DateTime? LastConnectionAt, string? LastConnectionMessage, DateTime? LastWebhookAt);

public sealed record RazorpayWebhookInfo(string Environment, string Url, bool SecretConfigured, IReadOnlyList<string> Events);

public sealed record RazorpayCheckoutSession(string KeyId, string? SubscriptionId, string Name, string Description, decimal Amount, string Currency, string BusinessName, string Email, string? OrderId = null, int AmountMinor = 0);

public sealed record RazorpayRemoteOrder(string Id, string Status, int AmountMinor, string Currency)
{
    public bool Paid => Status == "paid";
}

public sealed record RazorpayRemoteSubscription(string Id, string Status, string PlanId, DateTime? NextBillingAt, DateTime? PeriodStart, DateTime? PeriodEnd, int PaidCount = 0)
{
    public bool PaymentRecorded => PaidCount > 0 || RazorpaySubscriptionState.GrantsAccess(RazorpaySubscriptionState.Normalize(Status));
}

public sealed record SaasSubscriptionView(Guid Id, string BusinessName, string PlanName, string BillingPeriod, string Status, string Environment, decimal Price, string Currency, DateTime CreatedAt, DateTime? NextBillingAt, string? LastPaymentStatus, Guid? TenantId);

public interface IRazorpayLinks
{
    string WebhookUrl(string environment);
}

public interface IRazorpaySecretProtector
{
    string Protect(string plaintext);

    string? Unprotect(string protectedValue);
}

public interface IRazorpayGateway
{
    Task<Result<string>> TestAsync(string keyId, string keySecret, CancellationToken cancellationToken);

    Task<Result<string>> CreatePlanAsync(string keyId, string keySecret, string period, int interval, int amountMinor, string currency, string name, string syncKey, CancellationToken cancellationToken);

    Task<Result<string?>> FindPlanIdAsync(string keyId, string keySecret, string syncKey, CancellationToken cancellationToken);

    Task<Result<RazorpayRemoteSubscription>> CreateSubscriptionAsync(string keyId, string keySecret, string planId, int totalCount, string signupId, string reference, CancellationToken cancellationToken);

    Task<Result<RazorpayRemoteSubscription>> GetSubscriptionAsync(string keyId, string keySecret, string subscriptionId, CancellationToken cancellationToken);

    Task<Result<RazorpayRemoteOrder>> CreateOrderAsync(string keyId, string keySecret, int amountMinor, string currency, string receipt, string signupId, string reference, CancellationToken cancellationToken);

    Task<Result<RazorpayRemoteOrder>> GetOrderAsync(string keyId, string keySecret, string orderId, CancellationToken cancellationToken);

    Task<Result<RazorpayRemotePayment?>> FindCapturedPaymentAsync(string keyId, string keySecret, string orderId, CancellationToken cancellationToken);
}

public sealed record RazorpayRemotePayment(string Id, string Status, int AmountMinor, string Currency);

/// <summary>One-time order checkout. Fixed-term plans are paid once per term; nothing is charged automatically.</summary>
public static class RazorpayOrders
{
    public const string OneTimePlan = "one-time";

    public static bool IsOrder(string? remoteId) => remoteId?.StartsWith("order_", StringComparison.Ordinal) == true;
}

public interface IRazorpayStore
{
    Task<IReadOnlyList<RazorpayEnvironmentSetting>> ListSettingsAsync(CancellationToken cancellationToken);

    Task<RazorpayEnvironmentSetting?> SettingAsync(string environment, CancellationToken cancellationToken);

    Task<RazorpayEnvironmentSetting?> CheckoutSettingAsync(CancellationToken cancellationToken);

    Task AddSettingAsync(RazorpayEnvironmentSetting setting, CancellationToken cancellationToken);

    Task<RazorpayPlanMapping?> ActiveMappingAsync(Guid planId, string period, string environment, CancellationToken cancellationToken);

    Task<RazorpayPlanMapping?> MappingForAmountAsync(Guid planId, string period, string environment, int amountMinor, string currency, CancellationToken cancellationToken);

    Task<IReadOnlyList<RazorpayPlanMapping>> MappingsAsync(CancellationToken cancellationToken);

    Task<int> NextMappingVersionAsync(Guid planId, string period, string environment, CancellationToken cancellationToken);

    Task AddMappingAsync(RazorpayPlanMapping mapping, CancellationToken cancellationToken);

    Task<SaasSubscription?> SubscriptionForSignupAsync(Guid signupId, CancellationToken cancellationToken);

    Task<SaasSubscription?> SubscriptionByRemoteAsync(string environment, string subscriptionId, CancellationToken cancellationToken);

    Task AddSubscriptionAsync(SaasSubscription subscription, CancellationToken cancellationToken);

    Task<bool> PaymentExistsAsync(string environment, string paymentId, CancellationToken cancellationToken);

    Task AddPaymentAsync(SaasPayment payment, CancellationToken cancellationToken);

    Task<bool> EventExistsAsync(string environment, string eventId, CancellationToken cancellationToken);

    Task AddEventAsync(RazorpayWebhookEvent webhook, CancellationToken cancellationToken);

    Task<IReadOnlyList<RazorpayWebhookEvent>> PendingEventsAsync(int take, CancellationToken cancellationToken);

    Task<IReadOnlyList<SaasSubscriptionView>> ListForAdminAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<SaasSubscriptionView>> ListForTenantAsync(Guid tenantId, CancellationToken cancellationToken);
}
