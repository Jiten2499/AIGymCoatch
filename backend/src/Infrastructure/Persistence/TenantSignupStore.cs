using LifeFitAI.Application.Platform;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Results;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Infrastructure.Persistence;

public sealed class TenantSignupStore : ITenantSignupStore
{
    private static readonly TenantSignupStatus[] OpenStatuses =
    [
        TenantSignupStatus.EmailVerificationPending,
        TenantSignupStatus.EmailVerified,
        TenantSignupStatus.AwaitingPayment,
        TenantSignupStatus.PaymentProcessing,
        TenantSignupStatus.Provisioning,
        TenantSignupStatus.ProvisioningFailed,
    ];

    private readonly ApplicationDbContext _db;

    public TenantSignupStore(ApplicationDbContext db) => _db = db;

    public Task AddAsync(TenantSignup signup, CancellationToken cancellationToken) =>
        _db.TenantSignups.AddAsync(signup, cancellationToken).AsTask();

    public Task AddTokenAsync(SignupVerificationToken token, CancellationToken cancellationToken) =>
        _db.SignupVerificationTokens.AddAsync(token, cancellationToken).AsTask();

    public Task<TenantSignup?> FindByReferenceAsync(string reference, CancellationToken cancellationToken) =>
        _db.TenantSignups.FirstOrDefaultAsync(signup => signup.SignupReference == reference, cancellationToken);

    public Task<TenantSignup?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        _db.TenantSignups.FirstOrDefaultAsync(signup => signup.Id == id, cancellationToken);

    public async Task<IReadOnlyList<TenantSignup>> ListUnsettledCheckoutsAsync(int take, CancellationToken cancellationToken) =>
        await _db.TenantSignups
            .Where(signup => signup.RazorpaySubscriptionId != null
                && signup.CreatedTenantId == null
                && (signup.Status == TenantSignupStatus.AwaitingPayment || signup.Status == TenantSignupStatus.ProvisioningFailed))
            .OrderBy(signup => signup.CreatedAt)
            .Take(take)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public Task<TenantSignup?> FindOpenByOwnerEmailAsync(string email, CancellationToken cancellationToken) =>
        _db.TenantSignups.FirstOrDefaultAsync(signup => signup.OwnerEmail == email && OpenStatuses.Contains(signup.Status), cancellationToken);

    public async Task<Error?> OwnerSignupBlockAsync(string email, CancellationToken cancellationToken)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(item => item.Email == email, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return null;
        }

        if (user.Status == UserStatus.Disabled)
        {
            return SignupErrors.OwnerDisabled;
        }

        return await _db.Tenants.AnyAsync(tenant => tenant.OwnerUserId == user.Id && tenant.TenantType != TenantType.Platform, cancellationToken).ConfigureAwait(false)
            ? SignupErrors.EmailRegistered
            : null;
    }

    public Task<bool> PhoneTakenAsync(string phone, string ownerEmail, CancellationToken cancellationToken) =>
        _db.Users.AnyAsync(user => user.Phone == phone && user.Email != ownerEmail, cancellationToken);

    public Task<SignupVerificationToken?> TokenByHashAsync(string hash, CancellationToken cancellationToken) =>
        _db.SignupVerificationTokens.FirstOrDefaultAsync(token => token.TokenHash == hash, cancellationToken);

    public async Task RevokeActiveTokensAsync(Guid signupId, DateTime utcNow, CancellationToken cancellationToken)
    {
        var tokens = await _db.SignupVerificationTokens
            .Where(token => token.TenantSignupId == signupId && token.ConsumedAt == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        foreach (var token in tokens)
        {
            token.Consume(utcNow);
        }
    }

    public async Task<int> ExpireStaleAsync(DateTime utcNow, CancellationToken cancellationToken)
    {
        var stale = await _db.TenantSignups
            .Where(signup => signup.ExpiresAt <= utcNow && (signup.Status == TenantSignupStatus.EmailVerificationPending || signup.Status == TenantSignupStatus.EmailVerified || signup.Status == TenantSignupStatus.AwaitingPayment || signup.Status == TenantSignupStatus.PaymentProcessing))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        foreach (var signup in stale)
        {
            signup.Expire();
            await RevokeActiveTokensAsync(signup.Id, utcNow, cancellationToken).ConfigureAwait(false);
        }

        return stale.Count;
    }

    public async Task<(IReadOnlyList<TenantSignup> Items, int Total)> SearchAsync(string? status, string? term, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = _db.TenantSignups.AsQueryable();
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<TenantSignupStatus>(status, out var parsed))
        {
            query = query.Where(signup => signup.Status == parsed);
        }

        if (!string.IsNullOrWhiteSpace(term))
        {
            var needle = term.Trim().ToLowerInvariant();
            query = query.Where(signup => signup.BusinessName.ToLower().Contains(needle) || signup.OwnerEmail.ToLower().Contains(needle) || signup.OwnerName.ToLower().Contains(needle) || signup.SignupReference.ToLower().Contains(needle));
        }

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query.OrderByDescending(signup => signup.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken).ConfigureAwait(false);
        return (items, total);
    }

    public async Task<IReadOnlyList<AuditLog>> HistoryAsync(Guid signupId, CancellationToken cancellationToken) =>
        await _db.AuditLogs
            .Where(entry => entry.Entity == "TenantSignup" && entry.EntityId == signupId)
            .OrderByDescending(entry => entry.CreatedAt)
            .Take(30)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
}
