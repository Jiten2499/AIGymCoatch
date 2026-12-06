using LifeFitAI.Domain.Billing;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Results;

namespace LifeFitAI.Application.Billing;

public sealed class GooglePlayTokenHashKey
{
    public int Version { get; set; } = 1;

    public string Key { get; set; } = string.Empty;
}

public sealed class GooglePlayOptions
{
    public const string SectionName = "GooglePlay";

    public string PackageName { get; set; } = "com.growventur.growfit";

    public string ServiceAccountCredentialPath { get; set; } = string.Empty;

    public string? ServiceAccountJson { get; set; }

    public bool VerificationEnabled { get; set; }

    public bool AcknowledgementEnabled { get; set; }

    /// <summary>Deprecated. Consumable behavior is owned by PlanDefinition.IsConsumable.</summary>
    public bool TreatOneTimeAsConsumable { get; set; }

    /// <summary>Current Base64 HMAC key. Prefer TokenHashKeys for versioned rotation.</summary>
    public string TokenHashKey { get; set; } = string.Empty;

    public int TokenHashKeyVersion { get; set; } = 1;

    /// <summary>Current and previous HMAC keys. Highest Version is active for new hashes; all are tried for lookup.</summary>
    public List<GooglePlayTokenHashKey> TokenHashKeys { get; set; } = [];

    public int PurchaseIntentLifetimeMinutes { get; set; } = 60;

    public int PurchaseIntentPendingExtensionHours { get; set; } = 168;

    public int PurchaseIntentCreatedGraceHours { get; set; } = 72;
}

public sealed class DataProtectionOptions
{
    public const string SectionName = "DataProtection";

    public string KeysPath { get; set; } = string.Empty;

    public string CertificatePath { get; set; } = string.Empty;

    public string CertificatePassword { get; set; } = string.Empty;

    public string CertificateThumbprint { get; set; } = string.Empty;
}

public sealed record GooglePlayProductPurchaseResult(
    string PurchaseState,
    string ProductId,
    string? OrderId,
    string AcknowledgementState,
    string? ConsumptionState,
    DateTime? PurchasedAtUtc,
    bool IsTestPurchase,
    string? ObfuscatedExternalAccountId = null);

public sealed record GooglePlaySubscriptionPurchaseResult(
    string SubscriptionState,
    string ProductId,
    string? BasePlanId,
    string? OrderId,
    string AcknowledgementState,
    DateTime? StartTimeUtc,
    DateTime? ExpiryTimeUtc,
    bool? AutoRenewing,
    bool IsTestPurchase,
    bool MatchedLineItem,
    string? ObfuscatedExternalAccountId = null);

public sealed record GooglePlayPurchaseProbeResult(
    GooglePlayPurchaseType PurchaseType,
    string ProductId,
    string? BasePlanId,
    string State,
    string AcknowledgementState,
    string? OrderId,
    DateTime? PurchasedOrStartedAtUtc,
    DateTime? ExpiryTimeUtc,
    string? ObfuscatedExternalAccountId,
    bool IsTestPurchase,
    bool IsPending,
    bool IsActivePurchase);

public sealed record GooglePlayTokenHash(string Hash, int Version);

public interface IGooglePlayBillingClient
{
    Task<GooglePlayProductPurchaseResult> GetProductPurchaseAsync(string productId, string purchaseToken, CancellationToken cancellationToken);

    Task<GooglePlaySubscriptionPurchaseResult> GetSubscriptionPurchaseAsync(string expectedProductId, string? expectedBasePlanId, string purchaseToken, CancellationToken cancellationToken);

    /// <summary>
    /// Looks up a purchase token against Google Play without trusting the client product id.
    /// Uses the configured package name. Tries one-time products first, then subscriptions.
    /// </summary>
    Task<GooglePlayPurchaseProbeResult?> ProbePurchaseTokenAsync(string? productHint, string purchaseToken, CancellationToken cancellationToken);

    Task AcknowledgeProductAsync(string productId, string purchaseToken, CancellationToken cancellationToken);

    Task ConsumeProductAsync(string productId, string purchaseToken, CancellationToken cancellationToken);

    Task AcknowledgeSubscriptionAsync(string productId, string purchaseToken, CancellationToken cancellationToken);
}

public interface IGooglePlayPurchaseTokenProtector
{
    string Protect(string purchaseToken);

    string? Unprotect(string protectedPurchaseToken);

    GooglePlayTokenHash Hash(string purchaseToken);

    IReadOnlyList<GooglePlayTokenHash> HashCandidates(string purchaseToken);
}

public interface IGooglePlayPurchaseStore
{
    Task<GooglePlayPurchase?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<GooglePlayPurchase?> GetByTokenHashAsync(string purchaseTokenHash, CancellationToken cancellationToken);

    Task<GooglePlayPurchase?> GetByAnyTokenHashAsync(IEnumerable<string> purchaseTokenHashes, CancellationToken cancellationToken);

    Task AddPurchaseAsync(GooglePlayPurchase purchase, CancellationToken cancellationToken);

    /// <summary>
    /// Inserts the purchase row immediately. If the token hash is already claimed, returns the existing row
    /// (and does not keep the candidate tracked) so concurrent verify/restore calls stay idempotent.
    /// </summary>
    Task<GooglePlayPurchase> EnsurePurchaseRowAsync(GooglePlayPurchase purchase, CancellationToken cancellationToken);

    Task AddTransactionAsync(GooglePlayTransaction transaction, CancellationToken cancellationToken);

    Task<bool> TransactionExistsAsync(Guid purchaseId, string? googleOrderId, CancellationToken cancellationToken);

    Task<PlanDefinition?> GetPlanByProductIdForFulfillmentAsync(string productId, CancellationToken cancellationToken);

    Task<PlanDefinition?> GetPlanAsync(Guid planId, CancellationToken cancellationToken);

    Task AddIntentAsync(GooglePlayPurchaseIntent intent, CancellationToken cancellationToken);

    Task<GooglePlayPurchaseIntent?> GetIntentAsync(Guid intentId, CancellationToken cancellationToken);

    Task<IReadOnlyList<GooglePlayPurchase>> ListAcknowledgementPendingAsync(int take, CancellationToken cancellationToken);
}

public interface IGooglePlayAcknowledgementQueue
{
    void Enqueue(Guid purchaseId, Guid tenantId);
}

public sealed record CreateGooglePlayPurchaseIntentResponse(
    Guid PurchaseIntentId,
    Guid PlanId,
    string PlanCode,
    string ProductId,
    string PurchaseType,
    DateTime ExpiresAt,
    string Status);

public sealed record VerifyGooglePlayPurchaseResponse(
    Guid PurchaseId,
    Guid PlanId,
    string PlanCode,
    string PurchaseType,
    string VerificationState,
    string GooglePurchaseState,
    string? GoogleSubscriptionState,
    DateTime? ExpiresAt,
    bool EntitlementActive,
    Guid? SubscriptionId,
    Guid? PurchaseIntentId);

public static class GooglePlayBillingErrors
{
    public static readonly Error VerificationDisabled = new("billing.verification_disabled", "Google Play verification is disabled.");
    public static readonly Error InvalidRequest = new("billing.invalid_request", "Product id and purchase token are required.");
    public static readonly Error MappingMissing = new("billing.mapping_missing", "No Growventur personal plan maps to that Google Play product.");
    public static readonly Error PlanIneligible = new("billing.plan_ineligible", "That plan cannot be purchased.");
    public static readonly Error ProductMismatch = new("billing.product_mismatch", "The Google purchase product does not match the configured mapping.");
    public static readonly Error BasePlanMismatch = new("billing.base_plan_mismatch", "The Google subscription base plan does not match the configured mapping.");
    public static readonly Error PurchasePending = new("billing.purchase_pending", "The purchase is still pending and cannot activate access yet.");
    public static readonly Error PurchaseCancelled = new("billing.purchase_cancelled", "The purchase was cancelled.");
    public static readonly Error PurchaseExpired = new("billing.purchase_expired", "The subscription is expired.");
    public static readonly Error TokenClaimed = new("billing.token_claimed", "That purchase token is already linked to another account.");
    public static readonly Error GoogleUnavailable = new("billing.google_unavailable", "Google Play verification is temporarily unavailable.");
    public static readonly Error ReconciliationFailed = new("billing.reconciliation_failed", "Google purchase state could not be reconciled safely.");
    public static readonly Error IntentMissing = new("billing.intent_missing", "The purchase intent was not found.");
    public static readonly Error IntentForbidden = new("billing.intent_forbidden", "That purchase intent belongs to another account.");
    public static readonly Error IntentExpired = new("billing.intent_expired", "The purchase intent is no longer valid.");
    public static readonly Error IntentClaimed = new("billing.intent_claimed", "That purchase intent was already used.");
    public static readonly Error IntentProductMismatch = new("billing.intent_product_mismatch", "The product does not match the purchase intent.");
    public static readonly Error PersonalOnly = new("license.personal_only", "Personal plans are available on a personal account.");
    public static readonly Error AccountMismatch = new("billing.account_mismatch", "That Google Play purchase belongs to a different GrowFit account.");
    public static readonly Error RestoreTokenUnbound = new("billing.restore_token_unbound", "The restore intent is not bound to that purchase token.");
    public static readonly Error RestoreOwnershipUnproven = new("billing.restore_ownership_unproven", "That Google Play purchase cannot be safely linked to this account.");
}

public static class GooglePlayTimestampSources
{
    public const string GoogleCompletionTime = "GoogleCompletionTime";
    public const string Missing = "Missing";
    public const string GoogleSubscriptionStart = "GoogleSubscriptionStart";
}

public enum GooglePlaySubscriptionAccessDecision
{
    Grant = 1,
    DenyPending = 2,
    DenyExpired = 3,
    DenyInactive = 4,
    DenyCancelled = 5,
    ReconciliationFailed = 6,
}

public static class GooglePlaySubscriptionAccess
{
    /// <summary>
    /// Google subscription entitlement rules.
    /// SUBSCRIPTION_STATE_CANCELED retains access until verified expiryTime.
    /// </summary>
    public static GooglePlaySubscriptionAccessDecision Evaluate(string subscriptionState, DateTime? expiryUtc, DateTime utcNow)
    {
        var state = (subscriptionState ?? string.Empty).Trim().ToUpperInvariant();
        return state switch
        {
            "SUBSCRIPTION_STATE_PENDING" => GooglePlaySubscriptionAccessDecision.DenyPending,
            "SUBSCRIPTION_STATE_EXPIRED" or "SUBSCRIPTION_STATE_PENDING_PURCHASE_CANCELED" => GooglePlaySubscriptionAccessDecision.DenyExpired,
            "SUBSCRIPTION_STATE_ON_HOLD" or "SUBSCRIPTION_STATE_PAUSED" => GooglePlaySubscriptionAccessDecision.DenyInactive,
            "SUBSCRIPTION_STATE_ACTIVE" or "SUBSCRIPTION_STATE_IN_GRACE_PERIOD" =>
                expiryUtc is null ? GooglePlaySubscriptionAccessDecision.ReconciliationFailed
                : expiryUtc > utcNow ? GooglePlaySubscriptionAccessDecision.Grant
                : GooglePlaySubscriptionAccessDecision.DenyExpired,
            // Cancelled auto-renewal still entitles until expiryTime.
            "SUBSCRIPTION_STATE_CANCELED" or "SUBSCRIPTION_STATE_CANCELLED" =>
                expiryUtc is null ? GooglePlaySubscriptionAccessDecision.ReconciliationFailed
                : expiryUtc > utcNow ? GooglePlaySubscriptionAccessDecision.Grant
                : GooglePlaySubscriptionAccessDecision.DenyCancelled,
            _ => GooglePlaySubscriptionAccessDecision.ReconciliationFailed,
        };
    }
}

public static class GooglePlayPlanRules
{
    public static bool IsFulfillable(PlanDefinition plan) =>
        plan.AppliesTo == "Personal"
        && plan.Status is PlanStatus.Active or PlanStatus.Inactive
        && plan.PurchaseType is "OneTime" or "Subscription"
        && !string.IsNullOrWhiteSpace(plan.GooglePlayProductId);

    public static bool IsEligibleForNewPurchase(PlanDefinition plan) =>
        IsFulfillable(plan)
        && plan.Status == PlanStatus.Active
        && plan.ShowInGrowFit;
}

public sealed class GooglePlayBillingException : Exception
{
    public GooglePlayBillingException(string message, bool unavailable = false) : base(message) => Unavailable = unavailable;

    public bool Unavailable { get; }
}
