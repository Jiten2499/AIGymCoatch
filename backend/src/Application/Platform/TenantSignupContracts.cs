using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Results;

namespace LifeFitAI.Application.Platform;

public sealed record TenantSignupCreated(string Reference, string Status, string MaskedEmail, DateTime ExpiresAt);

public sealed record TenantSignupStatusResponse(
    string Reference,
    string Status,
    string PaymentStatus,
    string MaskedEmail,
    string PlanName,
    string BillingPeriod,
    decimal? Price,
    string? Currency,
    bool EmailVerified,
    DateTime ExpiresAt,
    string? SetupPath = null);

public sealed record TenantSignupAdminItem(
    Guid Id,
    string Reference,
    string BusinessName,
    string OwnerName,
    string Email,
    string PlanName,
    string BillingPeriod,
    string Status,
    string EmailStatus,
    string PaymentStatus,
    DateTime CreatedAt);

public sealed record TenantSignupAdminDetail(
    Guid Id,
    string Reference,
    string BusinessName,
    string BusinessType,
    string BusinessEmail,
    string BusinessPhone,
    string Country,
    string State,
    string City,
    string Address,
    string PostalCode,
    string? Website,
    string OwnerName,
    string OwnerEmail,
    string OwnerPhone,
    string Designation,
    Guid SelectedPlanId,
    string PlanName,
    string BillingPeriod,
    decimal? Price,
    string? Currency,
    string Status,
    string PaymentStatus,
    DateTime? EmailVerifiedAt,
    DateTime? LastVerificationSentAt,
    Guid? CreatedTenantId,
    Guid? CreatedAdministratorId,
    string? FailureReason,
    DateTime ExpiresAt,
    DateTime? CompletedAt,
    DateTime CreatedAt,
    IReadOnlyList<TenantSignupHistoryItem> History);

public sealed record TenantSignupHistoryItem(string Action, string? Detail, DateTime CreatedAt);

public sealed record VerifiedPaymentContext(string Provider, string ProviderReference, decimal Amount, string Currency, bool Captured, bool SubscriptionAuthorized = false);

public interface ITenantSignupStore
{
    Task AddAsync(TenantSignup signup, CancellationToken cancellationToken);

    Task AddTokenAsync(SignupVerificationToken token, CancellationToken cancellationToken);

    Task<TenantSignup?> FindByReferenceAsync(string reference, CancellationToken cancellationToken);

    Task<TenantSignup?> FindAsync(Guid id, CancellationToken cancellationToken);

    Task<TenantSignup?> FindOpenByOwnerEmailAsync(string email, CancellationToken cancellationToken);

    Task<Error?> OwnerSignupBlockAsync(string email, CancellationToken cancellationToken);

    Task<bool> PhoneTakenAsync(string phone, string ownerEmail, CancellationToken cancellationToken);

    Task<SignupVerificationToken?> TokenByHashAsync(string hash, CancellationToken cancellationToken);

    Task RevokeActiveTokensAsync(Guid signupId, DateTime utcNow, CancellationToken cancellationToken);

    Task<int> ExpireStaleAsync(DateTime utcNow, CancellationToken cancellationToken);

    Task<(IReadOnlyList<TenantSignup> Items, int Total)> SearchAsync(string? status, string? term, int page, int pageSize, CancellationToken cancellationToken);

    Task<IReadOnlyList<AuditLog>> HistoryAsync(Guid signupId, CancellationToken cancellationToken);

    Task<IReadOnlyList<TenantSignup>> ListUnsettledCheckoutsAsync(int take, CancellationToken cancellationToken);
}

public interface ISignupMailer
{
    Task SendVerificationAsync(TenantSignup signup, string token, DateTime expiresAt, CancellationToken cancellationToken);

    Task SendReceivedAsync(TenantSignup signup, CancellationToken cancellationToken);
}

public static class SignupDisplay
{
    public static string MaskEmail(string email)
    {
        var at = email.IndexOf('@');
        if (at <= 0)
        {
            return "***";
        }

        var name = email[..at];
        var visible = name.Length == 1 ? "*" : name[..1];
        return visible + "***" + email[at..];
    }

    public static (string First, string Last) SplitName(string fullName)
    {
        var parts = fullName.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        return parts.Length < 2 ? (parts[0], parts[0]) : (parts[0], parts[1].Trim());
    }

    public static TenantSignupStatusResponse From(TenantSignup signup) =>
        new(
            signup.SignupReference,
            signup.Status.ToString(),
            signup.PaymentStatus.ToString(),
            MaskEmail(signup.OwnerEmail),
            signup.PlanNameSnapshot,
            signup.BillingPeriod.ToString(),
            signup.PriceSnapshot,
            signup.CurrencySnapshot,
            signup.EmailVerifiedAt is not null,
            signup.ExpiresAt);
}
