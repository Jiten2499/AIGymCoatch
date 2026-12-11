using LifeFitAI.SharedKernel.Primitives;

namespace LifeFitAI.Domain.Sms;

public static class PhoneVerificationPurposes
{
    public const string PhoneVerification = "PhoneVerification";
    public const string PasswordReset = "PasswordReset";
}

public sealed class PhoneVerificationChallenge : BaseEntity
{
    private PhoneVerificationChallenge()
    {
    }

    public Guid UserId { get; private set; }

    public Guid? TenantId { get; private set; }

    public string PhoneE164Hash { get; private set; } = string.Empty;

    public string PhoneMasked { get; private set; } = string.Empty;

    public string CodeHash { get; private set; } = string.Empty;

    public string Purpose { get; private set; } = PhoneVerificationPurposes.PhoneVerification;

    public int AttemptCount { get; private set; }

    public int MaxAttempts { get; private set; }

    public DateTime ExpiresAt { get; private set; }

    public DateTime? ConsumedAt { get; private set; }

    public static PhoneVerificationChallenge Create(
        Guid id,
        Guid userId,
        Guid? tenantId,
        string phoneE164Hash,
        string phoneMasked,
        string codeHash,
        string purpose,
        int maxAttempts,
        DateTime expiresAt,
        DateTime utcNow) =>
        new()
        {
            Id = id,
            UserId = userId,
            TenantId = tenantId,
            PhoneE164Hash = phoneE164Hash,
            PhoneMasked = phoneMasked,
            CodeHash = codeHash,
            Purpose = purpose,
            MaxAttempts = maxAttempts is < 1 or > 10 ? 5 : maxAttempts,
            ExpiresAt = expiresAt,
        };

    public bool IsExpired(DateTime utcNow) => utcNow >= ExpiresAt;

    public bool IsConsumed => ConsumedAt is not null;

    public bool CanAttempt(DateTime utcNow) =>
        !IsConsumed && !IsExpired(utcNow) && AttemptCount < MaxAttempts;

    public void RegisterFailedAttempt(DateTime utcNow)
    {
        _ = utcNow;
        AttemptCount += 1;
    }

    public void Consume(DateTime utcNow) => ConsumedAt = utcNow;

}
