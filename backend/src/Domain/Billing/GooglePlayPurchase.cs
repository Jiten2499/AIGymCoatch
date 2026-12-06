using LifeFitAI.SharedKernel.Primitives;

namespace LifeFitAI.Domain.Billing;

public enum GooglePlayPurchaseType
{
    OneTime = 1,
    Subscription = 2,
}

public enum GooglePlayVerificationState
{
    Pending = 1,
    VerificationInProgress = 2,
    Verified = 3,
    AcknowledgementPending = 4,
    Acknowledged = 5,
    Consumed = 6,
    Failed = 7,
    Cancelled = 8,
    Expired = 9,
    Revoked = 10,
}

public enum GooglePlayAcknowledgementState
{
    Pending = 1,
    Acknowledged = 2,
    NotRequired = 3,
    Failed = 4,
}

public enum GooglePlayConsumptionState
{
    NotConsumed = 1,
    Consumed = 2,
    NotApplicable = 3,
}

public sealed class GooglePlayPurchase : BaseEntity
{
    private GooglePlayPurchase()
    {
    }

    public Guid UserId { get; private set; }

    public Guid PlanId { get; private set; }

    public Guid? SubscriptionId { get; private set; }

    public Guid? PurchaseIntentId { get; private set; }

    public string ProductId { get; private set; } = string.Empty;

    public string? BasePlanId { get; private set; }

    /// <summary>Authenticated-encrypted purchase token. Never expose in ordinary API responses.</summary>
    public string PurchaseToken { get; private set; } = string.Empty;

    /// <summary>Stable HMAC-SHA256 hex digest used for unique lookup.</summary>
    public string PurchaseTokenHash { get; private set; } = string.Empty;

    public int PurchaseTokenHashVersion { get; private set; } = 1;

    public string? PurchaseTimestampSource { get; private set; }

    public string? GoogleOrderId { get; private set; }

    public GooglePlayPurchaseType PurchaseType { get; private set; }

    public string GooglePurchaseState { get; private set; } = "UNKNOWN";

    public string? GoogleSubscriptionState { get; private set; }

    public GooglePlayVerificationState VerificationState { get; private set; }

    public GooglePlayAcknowledgementState AcknowledgementState { get; private set; }

    public GooglePlayConsumptionState ConsumptionState { get; private set; }

    public bool? AutoRenewEnabled { get; private set; }

    public DateTime? PurchasedAt { get; private set; }

    public DateTime? VerifiedAt { get; private set; }

    public DateTime? ExpiresAt { get; private set; }

    public DateTime? LastVerifiedAt { get; private set; }

    public bool IsTestPurchase { get; private set; }

    public static GooglePlayPurchase Create(
        Guid id,
        Guid userId,
        Guid planId,
        Guid purchaseIntentId,
        string productId,
        string protectedPurchaseToken,
        string purchaseTokenHash,
        int purchaseTokenHashVersion,
        GooglePlayPurchaseType purchaseType,
        string? basePlanId,
        bool isConsumable,
        DateTime utcNow)
    {
        return new GooglePlayPurchase
        {
            Id = id,
            UserId = userId,
            PlanId = planId,
            PurchaseIntentId = purchaseIntentId,
            ProductId = productId.Trim(),
            BasePlanId = string.IsNullOrWhiteSpace(basePlanId) ? null : basePlanId.Trim(),
            PurchaseToken = protectedPurchaseToken,
            PurchaseTokenHash = purchaseTokenHash,
            PurchaseTokenHashVersion = purchaseTokenHashVersion,
            PurchaseType = purchaseType,
            GooglePurchaseState = "UNKNOWN",
            VerificationState = GooglePlayVerificationState.VerificationInProgress,
            AcknowledgementState = GooglePlayAcknowledgementState.Pending,
            ConsumptionState = purchaseType == GooglePlayPurchaseType.OneTime && isConsumable
                ? GooglePlayConsumptionState.NotConsumed
                : GooglePlayConsumptionState.NotApplicable,
            LastVerifiedAt = utcNow,
        };
    }

    public void MarkPending(string googlePurchaseState, string? googleSubscriptionState, DateTime utcNow)
    {
        GooglePurchaseState = googlePurchaseState;
        GoogleSubscriptionState = googleSubscriptionState;
        VerificationState = GooglePlayVerificationState.Pending;
        LastVerifiedAt = utcNow;
    }

    public void MarkCancelled(string googlePurchaseState, string? googleSubscriptionState, DateTime utcNow)
    {
        GooglePurchaseState = googlePurchaseState;
        GoogleSubscriptionState = googleSubscriptionState;
        VerificationState = GooglePlayVerificationState.Cancelled;
        LastVerifiedAt = utcNow;
    }

    public void MarkFailed(DateTime utcNow)
    {
        VerificationState = GooglePlayVerificationState.Failed;
        LastVerifiedAt = utcNow;
    }

    public void MarkReconciliationFailed(string googlePurchaseState, string? googleSubscriptionState, DateTime utcNow)
    {
        GooglePurchaseState = googlePurchaseState;
        GoogleSubscriptionState = googleSubscriptionState;
        VerificationState = GooglePlayVerificationState.Failed;
        LastVerifiedAt = utcNow;
    }

    public void MarkExpired(DateTime utcNow)
    {
        VerificationState = GooglePlayVerificationState.Expired;
        LastVerifiedAt = utcNow;
    }

    public void ApplyVerified(
        string googlePurchaseState,
        string? googleSubscriptionState,
        string? googleOrderId,
        DateTime? purchasedAt,
        DateTime? expiresAt,
        bool? autoRenewEnabled,
        bool isTestPurchase,
        bool requiresAcknowledgement,
        string? purchaseTimestampSource,
        DateTime utcNow)
    {
        GooglePurchaseState = googlePurchaseState;
        GoogleSubscriptionState = googleSubscriptionState;
        GoogleOrderId = string.IsNullOrWhiteSpace(googleOrderId) ? GoogleOrderId : googleOrderId.Trim();
        PurchasedAt = purchasedAt ?? PurchasedAt;
        PurchaseTimestampSource = purchaseTimestampSource;
        ExpiresAt = expiresAt;
        AutoRenewEnabled = autoRenewEnabled;
        IsTestPurchase = isTestPurchase;
        VerifiedAt = utcNow;
        LastVerifiedAt = utcNow;
        VerificationState = requiresAcknowledgement
            ? GooglePlayVerificationState.AcknowledgementPending
            : GooglePlayVerificationState.Verified;
        AcknowledgementState = requiresAcknowledgement
            ? GooglePlayAcknowledgementState.Pending
            : GooglePlayAcknowledgementState.NotRequired;
    }

    public void SetPurchaseTimestampSource(string source) => PurchaseTimestampSource = source;

    public void AttachSubscription(Guid subscriptionId) => SubscriptionId = subscriptionId;

    public void MarkAcknowledged(DateTime utcNow)
    {
        AcknowledgementState = GooglePlayAcknowledgementState.Acknowledged;
        if (VerificationState == GooglePlayVerificationState.AcknowledgementPending)
        {
            VerificationState = GooglePlayVerificationState.Acknowledged;
        }

        LastVerifiedAt = utcNow;
    }

    public void MarkConsumed(DateTime utcNow)
    {
        ConsumptionState = GooglePlayConsumptionState.Consumed;
        AcknowledgementState = GooglePlayAcknowledgementState.Acknowledged;
        VerificationState = GooglePlayVerificationState.Consumed;
        LastVerifiedAt = utcNow;
    }

    public void MarkAcknowledgementFailed(DateTime utcNow)
    {
        AcknowledgementState = GooglePlayAcknowledgementState.Failed;
        LastVerifiedAt = utcNow;
    }

    public void ResetAcknowledgementPending(DateTime utcNow)
    {
        if (AcknowledgementState is GooglePlayAcknowledgementState.Failed or GooglePlayAcknowledgementState.Pending)
        {
            AcknowledgementState = GooglePlayAcknowledgementState.Pending;
            if (VerificationState is GooglePlayVerificationState.Verified
                or GooglePlayVerificationState.AcknowledgementPending
                or GooglePlayVerificationState.Acknowledged)
            {
                VerificationState = GooglePlayVerificationState.AcknowledgementPending;
            }

            LastVerifiedAt = utcNow;
        }
    }

    public bool EntitlementActive(DateTime utcNow) =>
        VerificationState is GooglePlayVerificationState.Verified
            or GooglePlayVerificationState.AcknowledgementPending
            or GooglePlayVerificationState.Acknowledged
            or GooglePlayVerificationState.Consumed
        && (ExpiresAt is null || ExpiresAt > utcNow);
}

public sealed class GooglePlayTransaction : BaseEntity
{
    private GooglePlayTransaction()
    {
    }

    public Guid PurchaseId { get; private set; }

    public Guid UserId { get; private set; }

    public string? GoogleOrderId { get; private set; }

    public string ProductId { get; private set; } = string.Empty;

    public string TransactionType { get; private set; } = "Verification";

    public decimal? Amount { get; private set; }

    public string? Currency { get; private set; }

    public DateTime TransactionDate { get; private set; }

    public string Status { get; private set; } = "Recorded";

    public static GooglePlayTransaction Create(
        Guid id,
        Guid purchaseId,
        Guid userId,
        string productId,
        string transactionType,
        string? googleOrderId,
        DateTime transactionDate,
        string status,
        decimal? amount = null,
        string? currency = null)
    {
        return new GooglePlayTransaction
        {
            Id = id,
            PurchaseId = purchaseId,
            UserId = userId,
            ProductId = productId.Trim(),
            TransactionType = transactionType,
            GoogleOrderId = string.IsNullOrWhiteSpace(googleOrderId) ? null : googleOrderId.Trim(),
            TransactionDate = transactionDate,
            Status = status,
            Amount = amount,
            Currency = string.IsNullOrWhiteSpace(currency) ? null : currency.Trim().ToUpperInvariant(),
        };
    }
}
