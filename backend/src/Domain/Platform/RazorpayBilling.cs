namespace LifeFitAI.Domain.Platform;

public sealed class RazorpayEnvironmentSetting
{
    public const string Test = "Test";
    public const string Live = "Live";

    private RazorpayEnvironmentSetting()
    {
    }

    public string Environment { get; private set; } = string.Empty;

    public bool Enabled { get; private set; }

    public bool IsCheckoutEnvironment { get; private set; }

    public string? KeyId { get; private set; }

    public string? ProtectedKeySecret { get; private set; }

    public string? ProtectedWebhookSecret { get; private set; }

    public string Currency { get; private set; } = "INR";

    public bool? LastConnectionSucceeded { get; private set; }

    public DateTime? LastConnectionAt { get; private set; }

    public string? LastConnectionMessage { get; private set; }

    public DateTime? LastWebhookAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public static RazorpayEnvironmentSetting Create(string environment, DateTime utcNow) =>
        new() { Environment = environment, Currency = "INR", UpdatedAt = utcNow };

    public void Save(bool enabled, bool checkout, string? keyId, string? protectedKeySecret, string? protectedWebhookSecret, string currency, DateTime utcNow)
    {
        Enabled = enabled;
        IsCheckoutEnvironment = checkout;
        KeyId = string.IsNullOrWhiteSpace(keyId) ? null : keyId.Trim();
        if (!string.IsNullOrWhiteSpace(protectedKeySecret))
        {
            ProtectedKeySecret = protectedKeySecret;
        }

        if (!string.IsNullOrWhiteSpace(protectedWebhookSecret))
        {
            ProtectedWebhookSecret = protectedWebhookSecret;
        }

        Currency = currency;
        UpdatedAt = utcNow;
    }

    public void ClearCheckout() => IsCheckoutEnvironment = false;

    public void SetEnabled(bool enabled, DateTime utcNow)
    {
        Enabled = enabled;
        UpdatedAt = utcNow;
    }

    public void RecordConnection(bool succeeded, string message, DateTime utcNow)
    {
        LastConnectionSucceeded = succeeded;
        LastConnectionMessage = message.Length <= 300 ? message : message[..300];
        LastConnectionAt = utcNow;
        UpdatedAt = utcNow;
    }

    public void RecordWebhook(DateTime utcNow)
    {
        LastWebhookAt = utcNow;
        UpdatedAt = utcNow;
    }
}

public sealed class RazorpayPlanMapping
{
    private RazorpayPlanMapping()
    {
    }

    public Guid Id { get; private set; }

    public Guid PlanId { get; private set; }

    public string BillingPeriod { get; private set; } = string.Empty;

    public string Environment { get; private set; } = string.Empty;

    public string? RazorpayPlanId { get; private set; }

    public int AmountMinorUnits { get; private set; }

    public string Currency { get; private set; } = string.Empty;

    public int MappingVersion { get; private set; }

    public string Status { get; private set; } = "Pending";

    public string SyncKey { get; private set; } = string.Empty;

    public DateTime CreatedAt { get; private set; }

    public DateTime? LastSyncedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public static RazorpayPlanMapping Start(Guid id, Guid planId, string period, string environment, int amountMinor, string currency, int version, string syncKey, Guid? createdBy, DateTime utcNow) =>
        new()
        {
            Id = id,
            PlanId = planId,
            BillingPeriod = period,
            Environment = environment,
            AmountMinorUnits = amountMinor,
            Currency = currency,
            MappingVersion = version,
            Status = "Pending",
            SyncKey = syncKey,
            CreatedAt = utcNow,
            CreatedBy = createdBy,
        };

    public void Activate(string razorpayPlanId, DateTime utcNow)
    {
        RazorpayPlanId = razorpayPlanId;
        Status = "Active";
        LastSyncedAt = utcNow;
    }

    public void Fail(DateTime utcNow)
    {
        Status = "Failed";
        LastSyncedAt = utcNow;
    }

    public void Supersede() => Status = "Superseded";
}

public sealed class SaasSubscription
{
    private SaasSubscription()
    {
    }

    public Guid Id { get; private set; }

    public Guid SignupId { get; private set; }

    public Guid? TenantId { get; private set; }

    public Guid PlanId { get; private set; }

    public string BillingPeriod { get; private set; } = string.Empty;

    public decimal PriceSnapshot { get; private set; }

    public string Currency { get; private set; } = string.Empty;

    public string Environment { get; private set; } = string.Empty;

    public string RazorpayPlanId { get; private set; } = string.Empty;

    public string RazorpaySubscriptionId { get; private set; } = string.Empty;

    public string Status { get; private set; } = "Created";

    public DateTime? NextBillingAt { get; private set; }

    public DateTime? CurrentPeriodStart { get; private set; }

    public DateTime? CurrentPeriodEnd { get; private set; }

    public DateTime? CancelledAt { get; private set; }

    public string? LastPaymentId { get; private set; }

    public string? LastPaymentStatus { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public static SaasSubscription Open(Guid id, Guid signupId, Guid planId, string period, decimal price, string currency, string environment, string razorpayPlanId, string razorpaySubscriptionId, DateTime utcNow) =>
        new()
        {
            Id = id,
            SignupId = signupId,
            PlanId = planId,
            BillingPeriod = period,
            PriceSnapshot = price,
            Currency = currency,
            Environment = environment,
            RazorpayPlanId = razorpayPlanId,
            RazorpaySubscriptionId = razorpaySubscriptionId,
            Status = "Created",
            CreatedAt = utcNow,
            UpdatedAt = utcNow,
        };

    public bool MatchesOffer(decimal price, string currency, string razorpayPlanId) =>
        TenantId is null && PriceSnapshot == price && Currency == currency && RazorpayPlanId == razorpayPlanId;

    public bool CanReplace() => TenantId is null && Status is "Created" or "PendingAuthorization" or "Failed" or "Cancelled" or "Halted" or "Expired";

    public void Retarget(Guid planId, string period, decimal price, string currency, string environment, string razorpayPlanId, string razorpaySubscriptionId, DateTime utcNow)
    {
        PlanId = planId;
        BillingPeriod = period;
        PriceSnapshot = price;
        Currency = currency;
        Environment = environment;
        RazorpayPlanId = razorpayPlanId;
        RazorpaySubscriptionId = razorpaySubscriptionId;
        Status = "Created";
        UpdatedAt = utcNow;
    }

    public void Move(string status, DateTime? nextBilling, DateTime? periodStart, DateTime? periodEnd, DateTime utcNow)
    {
        Status = status;
        NextBillingAt = nextBilling ?? NextBillingAt;
        CurrentPeriodStart = periodStart ?? CurrentPeriodStart;
        CurrentPeriodEnd = periodEnd ?? CurrentPeriodEnd;
        if (status == "Cancelled")
        {
            CancelledAt = utcNow;
        }

        UpdatedAt = utcNow;
    }

    public void LinkTenant(Guid tenantId, DateTime utcNow)
    {
        TenantId = tenantId;
        UpdatedAt = utcNow;
    }

    public void NotePayment(string paymentId, string status, DateTime utcNow)
    {
        LastPaymentId = paymentId;
        LastPaymentStatus = status;
        UpdatedAt = utcNow;
    }
}

