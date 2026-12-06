using LifeFitAI.SharedKernel.Primitives;

namespace LifeFitAI.Domain.Billing;

public enum GooglePlayPurchaseIntentStatus
{
    Created = 1,
    PendingPayment = 2,
    Consumed = 3,
    Expired = 4,
    Cancelled = 5,
}

public sealed class GooglePlayPurchaseIntent : BaseEntity
{
    private GooglePlayPurchaseIntent()
    {
    }

    public Guid UserId { get; private set; }

    public Guid PlanId { get; private set; }

    public string ProductId { get; private set; } = string.Empty;

    public GooglePlayPurchaseType PurchaseType { get; private set; }

    public GooglePlayPurchaseIntentStatus Status { get; private set; }

    public DateTime ExpiresAt { get; private set; }

    public Guid? ClaimedPurchaseId { get; private set; }

    public bool PlanEligibleAtCreation { get; private set; }

    public bool IsRestore { get; private set; }

    public string? BoundPurchaseTokenHash { get; private set; }

    public int? BoundPurchaseTokenHashVersion { get; private set; }

    public string? ExpectedObfuscatedAccountId { get; private set; }

    public string? GoogleOrderId { get; private set; }

    public static GooglePlayPurchaseIntent Create(
        Guid id,
        Guid userId,
        Guid planId,
        string productId,
        GooglePlayPurchaseType purchaseType,
        DateTime expiresAt,
        string? expectedObfuscatedAccountId = null)
    {
        return new GooglePlayPurchaseIntent
        {
            Id = id,
            UserId = userId,
            PlanId = planId,
            ProductId = productId.Trim(),
            PurchaseType = purchaseType,
            Status = GooglePlayPurchaseIntentStatus.Created,
            ExpiresAt = expiresAt,
            PlanEligibleAtCreation = true,
            IsRestore = false,
            ExpectedObfuscatedAccountId = NormalizeAccountId(expectedObfuscatedAccountId),
        };
    }

    /// <summary>
    /// Restore intents may fulfill historical purchases against fulfillable inactive plans.
    /// They must be bound to a specific Google purchase token before verification.
    /// </summary>
    public static GooglePlayPurchaseIntent CreateRestore(
        Guid id,
        Guid userId,
        Guid planId,
        string productId,
        GooglePlayPurchaseType purchaseType,
        DateTime expiresAt,
        string boundPurchaseTokenHash,
        int boundPurchaseTokenHashVersion,
        string? expectedObfuscatedAccountId,
        string? googleOrderId)
    {
        var intent = new GooglePlayPurchaseIntent
        {
            Id = id,
            UserId = userId,
            PlanId = planId,
            ProductId = productId.Trim(),
            PurchaseType = purchaseType,
            Status = GooglePlayPurchaseIntentStatus.Created,
            ExpiresAt = expiresAt,
            PlanEligibleAtCreation = true,
            IsRestore = true,
            ExpectedObfuscatedAccountId = NormalizeAccountId(expectedObfuscatedAccountId),
        };
        intent.BindGooglePurchase(boundPurchaseTokenHash, boundPurchaseTokenHashVersion, googleOrderId);
        return intent;
    }

    public void BindGooglePurchase(string purchaseTokenHash, int purchaseTokenHashVersion, string? googleOrderId)
    {
        BoundPurchaseTokenHash = purchaseTokenHash.Trim();
        BoundPurchaseTokenHashVersion = purchaseTokenHashVersion;
        if (!string.IsNullOrWhiteSpace(googleOrderId))
        {
            GoogleOrderId = googleOrderId.Trim();
        }
    }

    public bool MatchesBoundToken(string purchaseTokenHash) =>
        string.IsNullOrWhiteSpace(BoundPurchaseTokenHash)
        || string.Equals(BoundPurchaseTokenHash, purchaseTokenHash, StringComparison.Ordinal);

    public bool MatchesObfuscatedAccount(string? googleObfuscatedAccountId)
    {
        if (string.IsNullOrWhiteSpace(googleObfuscatedAccountId))
        {
            // Google did not attach an account id — allow older purchases without binding.
            return true;
        }

        if (string.IsNullOrWhiteSpace(ExpectedObfuscatedAccountId))
        {
            // Google bound the purchase to an account, but this intent has no expected value.
            return false;
        }

        return string.Equals(
            NormalizeAccountId(googleObfuscatedAccountId),
            ExpectedObfuscatedAccountId,
            StringComparison.Ordinal);
    }

    public bool AllowsVerification(DateTime utcNow, TimeSpan createdGrace)
    {
        if (!PlanEligibleAtCreation || ClaimedPurchaseId is not null)
        {
            return false;
        }

        if (IsRestore && string.IsNullOrWhiteSpace(BoundPurchaseTokenHash))
        {
            return false;
        }

        return Status switch
        {
            GooglePlayPurchaseIntentStatus.PendingPayment => true,
            GooglePlayPurchaseIntentStatus.Created => utcNow <= ExpiresAt.Add(createdGrace),
            _ => false,
        };
    }

    public void MarkPendingPayment(DateTime utcNow, TimeSpan extension)
    {
        Status = GooglePlayPurchaseIntentStatus.PendingPayment;
        var extended = utcNow.Add(extension);
        if (extended > ExpiresAt)
        {
            ExpiresAt = extended;
        }
    }

    public void MarkConsumed(Guid purchaseId)
    {
        Status = GooglePlayPurchaseIntentStatus.Consumed;
        ClaimedPurchaseId = purchaseId;
    }

    public void MarkExpiredIfStale(DateTime utcNow, TimeSpan createdGrace)
    {
        if (Status == GooglePlayPurchaseIntentStatus.Created && utcNow > ExpiresAt.Add(createdGrace))
        {
            Status = GooglePlayPurchaseIntentStatus.Expired;
        }
    }

    private static string? NormalizeAccountId(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public static class GooglePlayAccountBinding
{
    public static string ForUser(Guid userId) => userId.ToString("N");
}
