using System.Security.Cryptography;

namespace LifeFitAI.Domain.Identity;

public enum TenantSignupStatus
{
    Draft = 1,
    EmailVerificationPending = 2,
    EmailVerified = 3,
    AwaitingPayment = 4,
    PaymentProcessing = 5,
    Provisioning = 6,
    Provisioned = 7,
    Completed = 8,
    Expired = 9,
    Cancelled = 10,
    Rejected = 11,
    ProvisioningFailed = 12,
}

public enum SignupPaymentStatus
{
    NotRequired = 1,
    NotStarted = 2,
    Pending = 3,
    Paid = 4,
    Failed = 5,
    Refunded = 6,
}

public enum SignupBillingPeriod
{
    Free = 1,
    Monthly = 2,
    Yearly = 3,
}

public sealed class TenantSignup : SharedKernel.Primitives.BaseEntity
{
    public const int VerificationMinutes = 30;

    public const int SignupLifetimeDays = 7;

    private TenantSignup()
    {
    }

    public string SignupReference { get; private set; } = string.Empty;

    public string BusinessName { get; private set; } = string.Empty;

    public string BusinessType { get; private set; } = string.Empty;

    public string BusinessEmail { get; private set; } = string.Empty;

    public string BusinessPhone { get; private set; } = string.Empty;

    public string Country { get; private set; } = string.Empty;

    public string State { get; private set; } = string.Empty;

    public string City { get; private set; } = string.Empty;

    public string Address { get; private set; } = string.Empty;

    public string PostalCode { get; private set; } = string.Empty;

    public string? Website { get; private set; }

    public string OwnerName { get; private set; } = string.Empty;

    public string OwnerEmail { get; private set; } = string.Empty;

    public string OwnerPhone { get; private set; } = string.Empty;

    public string Designation { get; private set; } = string.Empty;

    public Guid SelectedPlanId { get; private set; }

    public string PlanNameSnapshot { get; private set; } = string.Empty;

    public SignupBillingPeriod BillingPeriod { get; private set; }

    public decimal? PriceSnapshot { get; private set; }

    public string? CurrencySnapshot { get; private set; }

    public string? RazorpayPlanId { get; private set; }

    public string? RazorpaySubscriptionId { get; private set; }

    public TenantSignupStatus Status { get; private set; }

    public SignupPaymentStatus PaymentStatus { get; private set; }

    public DateTime? EmailVerifiedAt { get; private set; }

    public DateTime? LastVerificationSentAt { get; private set; }

    public Guid? CreatedTenantId { get; private set; }

    public Guid? CreatedAdministratorId { get; private set; }

    public string? FailureReason { get; private set; }

    public DateTime ExpiresAt { get; private set; }

    public DateTime? CompletedAt { get; private set; }

    public static string NewReference() => Convert.ToHexString(RandomNumberGenerator.GetBytes(9));

    public static TenantSignup CreatePending(
        Guid id,
        string reference,
        string businessName,
        string businessType,
        string businessEmail,
        string businessPhone,
        string country,
        string state,
        string city,
        string address,
        string postalCode,
        string? website,
        string ownerName,
        string ownerEmail,
        string ownerPhone,
        string designation,
        Guid planId,
        string planName,
        SignupBillingPeriod period,
        decimal? price,
        string? currency,
        bool free,
        DateTime utcNow)
    {
        return new TenantSignup
        {
            Id = id,
            SignupReference = reference,
            BusinessName = businessName.Trim(),
            BusinessType = businessType.Trim(),
            BusinessEmail = businessEmail.Trim().ToLowerInvariant(),
            BusinessPhone = businessPhone.Trim(),
            Country = country.Trim(),
            State = state.Trim(),
            City = city.Trim(),
            Address = address.Trim(),
            PostalCode = postalCode.Trim(),
            Website = string.IsNullOrWhiteSpace(website) ? null : website.Trim(),
            OwnerName = ownerName.Trim(),
            OwnerEmail = ownerEmail.Trim().ToLowerInvariant(),
            OwnerPhone = ownerPhone.Trim(),
            Designation = designation.Trim(),
            SelectedPlanId = planId,
            PlanNameSnapshot = planName.Trim(),
            BillingPeriod = period,
            PriceSnapshot = price,
            CurrencySnapshot = currency,
            Status = TenantSignupStatus.EmailVerificationPending,
            PaymentStatus = free ? SignupPaymentStatus.NotRequired : SignupPaymentStatus.NotStarted,
            ExpiresAt = utcNow.AddDays(SignupLifetimeDays),
            LastVerificationSentAt = utcNow,
        };
    }

    public bool IsOpen => Status is TenantSignupStatus.EmailVerificationPending
        or TenantSignupStatus.EmailVerified
        or TenantSignupStatus.AwaitingPayment
        or TenantSignupStatus.PaymentProcessing
        or TenantSignupStatus.Provisioning
        or TenantSignupStatus.ProvisioningFailed;

    public void MarkVerificationSent(DateTime utcNow) => LastVerificationSentAt = utcNow;

    public bool RevisePending(string businessName, string businessType, string businessEmail, string businessPhone, string country, string state, string city, string address, string postalCode, string? website, string ownerName, string ownerPhone, string designation, Guid planId, string planName, SignupBillingPeriod period, decimal? price, string? currency, bool free)
    {
        var unpaidCheckout = Status == TenantSignupStatus.AwaitingPayment
            && CreatedTenantId is null
            && PaymentStatus is SignupPaymentStatus.NotStarted or SignupPaymentStatus.Pending;
        if (Status != TenantSignupStatus.EmailVerificationPending && !unpaidCheckout)
        {
            return false;
        }

        BusinessName = businessName.Trim();
        BusinessType = businessType.Trim();
        BusinessEmail = businessEmail.Trim().ToLowerInvariant();
        BusinessPhone = businessPhone.Trim();
        Country = country.Trim();
        State = state.Trim();
        City = city.Trim();
        Address = address.Trim();
        PostalCode = postalCode.Trim();
        Website = string.IsNullOrWhiteSpace(website) ? null : website.Trim();
        OwnerName = ownerName.Trim();
        OwnerPhone = ownerPhone.Trim();
        Designation = designation.Trim();
        SelectedPlanId = planId;
        PlanNameSnapshot = planName.Trim();
        BillingPeriod = period;
        PriceSnapshot = price;
        CurrencySnapshot = currency;
        PaymentStatus = free ? SignupPaymentStatus.NotRequired : SignupPaymentStatus.NotStarted;
        if (unpaidCheckout)
        {
            Status = TenantSignupStatus.AwaitingPayment;
            RazorpayPlanId = null;
            RazorpaySubscriptionId = null;
        }

        return true;
    }

    public bool MarkEmailVerified(DateTime utcNow)
    {
        if (Status != TenantSignupStatus.EmailVerificationPending)
        {
            return false;
        }

        Status = TenantSignupStatus.EmailVerified;
        EmailVerifiedAt = utcNow;
        return true;
    }

    public void MarkAwaitingPayment()
    {
        Status = TenantSignupStatus.AwaitingPayment;
        PaymentStatus = SignupPaymentStatus.NotStarted;
    }

    public bool BeginProvisioning()
    {
        if (CreatedTenantId is not null || Status is TenantSignupStatus.Completed or TenantSignupStatus.Provisioned)
        {
            return false;
        }

        if (Status is not (TenantSignupStatus.EmailVerified or TenantSignupStatus.AwaitingPayment or TenantSignupStatus.ProvisioningFailed))
        {
            return false;
        }

        Status = TenantSignupStatus.Provisioning;
        FailureReason = null;
        return true;
    }

    public void Complete(Guid tenantId, Guid administratorId, DateTime utcNow, SignupPaymentStatus paymentStatus)
    {
        CreatedTenantId = tenantId;
        CreatedAdministratorId = administratorId;
        Status = TenantSignupStatus.Completed;
        PaymentStatus = paymentStatus;
        CompletedAt = utcNow;
        FailureReason = null;
    }

    public void Fail(string reason)
    {
        Status = TenantSignupStatus.ProvisioningFailed;
        FailureReason = reason.Length <= 500 ? reason : reason[..500];
    }

    public bool Cancel()
    {
        if (Status is TenantSignupStatus.Completed or TenantSignupStatus.Provisioned or TenantSignupStatus.Provisioning)
        {
            return false;
        }

        Status = TenantSignupStatus.Cancelled;
        return true;
    }

    public bool Expire()
    {
        if (Status is TenantSignupStatus.Completed or TenantSignupStatus.Provisioned or TenantSignupStatus.Provisioning)
        {
            return false;
        }

        Status = TenantSignupStatus.Expired;
        return true;
    }

    public void MarkPaymentCaptured(decimal amount, string currency)
    {
        PriceSnapshot = amount;
        CurrencySnapshot = currency;
        PaymentStatus = SignupPaymentStatus.Paid;
    }

    public void RememberRazorpay(string planId, string subscriptionId)
    {
        RazorpayPlanId = planId;
        RazorpaySubscriptionId = subscriptionId;
        if (PaymentStatus is SignupPaymentStatus.NotStarted or SignupPaymentStatus.Failed)
        {
            PaymentStatus = SignupPaymentStatus.Pending;
        }
    }

    public void MarkSubscriptionAuthorized() => PaymentStatus = SignupPaymentStatus.Paid;

    public void MarkPaymentFailed()
    {
        if (Status == TenantSignupStatus.AwaitingPayment && PaymentStatus is SignupPaymentStatus.NotStarted or SignupPaymentStatus.Pending)
        {
            PaymentStatus = SignupPaymentStatus.Failed;
        }
    }
}

public sealed class SignupVerificationToken
{
    private SignupVerificationToken()
    {
    }

    public Guid Id { get; private set; }

    public Guid TenantSignupId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTime ExpiresAt { get; private set; }

    public DateTime? ConsumedAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public bool IsActive(DateTime utcNow) => ConsumedAt is null && ExpiresAt > utcNow;

    public static SignupVerificationToken Create(Guid id, Guid signupId, string tokenHash, DateTime createdAt, DateTime expiresAt) =>
        new()
        {
            Id = id,
            TenantSignupId = signupId,
            TokenHash = tokenHash,
            CreatedAt = createdAt,
            ExpiresAt = expiresAt,
        };

    public void Consume(DateTime utcNow) => ConsumedAt = utcNow;
}
