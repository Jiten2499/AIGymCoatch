using LifeFitAI.Application.Billing;
using LifeFitAI.Domain.Billing;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Infrastructure.Billing;

public sealed class GooglePlayPurchaseStore : IGooglePlayPurchaseStore
{
    private readonly ApplicationDbContext _db;

    public GooglePlayPurchaseStore(ApplicationDbContext db) => _db = db;

    public Task<GooglePlayPurchase?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        _db.GooglePlayPurchases.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

    public Task<GooglePlayPurchase?> GetByTokenHashAsync(string purchaseTokenHash, CancellationToken cancellationToken) =>
        _db.GooglePlayPurchases.FirstOrDefaultAsync(item => item.PurchaseTokenHash == purchaseTokenHash, cancellationToken);

    public async Task<GooglePlayPurchase?> GetByAnyTokenHashAsync(IEnumerable<string> purchaseTokenHashes, CancellationToken cancellationToken)
    {
        var hashes = purchaseTokenHashes.Where(item => !string.IsNullOrWhiteSpace(item)).Distinct(StringComparer.Ordinal).ToArray();
        if (hashes.Length == 0)
        {
            return null;
        }

        return await _db.GooglePlayPurchases
            .FirstOrDefaultAsync(item => hashes.Contains(item.PurchaseTokenHash), cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task AddPurchaseAsync(GooglePlayPurchase purchase, CancellationToken cancellationToken) =>
        await _db.GooglePlayPurchases.AddAsync(purchase, cancellationToken).ConfigureAwait(false);

    public async Task<GooglePlayPurchase> EnsurePurchaseRowAsync(GooglePlayPurchase purchase, CancellationToken cancellationToken)
    {
        var existing = await GetByTokenHashAsync(purchase.PurchaseTokenHash, cancellationToken).ConfigureAwait(false);
        if (existing is not null)
        {
            return existing;
        }

        await _db.GooglePlayPurchases.AddAsync(purchase, cancellationToken).ConfigureAwait(false);
        try
        {
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return purchase;
        }
        catch (DbUpdateException exception) when (IsUniqueConflict(exception))
        {
            _db.Entry(purchase).State = EntityState.Detached;
            existing = await GetByTokenHashAsync(purchase.PurchaseTokenHash, cancellationToken).ConfigureAwait(false);
            if (existing is not null)
            {
                return existing;
            }

            throw;
        }
    }

    public async Task AddTransactionAsync(GooglePlayTransaction transaction, CancellationToken cancellationToken) =>
        await _db.GooglePlayTransactions.AddAsync(transaction, cancellationToken).ConfigureAwait(false);

    private static bool IsUniqueConflict(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            var message = current.Message;
            if (message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase)
                || message.Contains("duplicate key", StringComparison.OrdinalIgnoreCase)
                || message.Contains("2627", StringComparison.Ordinal)
                || message.Contains("2601", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    public Task<bool> TransactionExistsAsync(Guid purchaseId, string? googleOrderId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(googleOrderId))
        {
            return Task.FromResult(false);
        }

        return _db.GooglePlayTransactions.AnyAsync(
            item => item.PurchaseId == purchaseId && item.GoogleOrderId == googleOrderId,
            cancellationToken);
    }

    public Task<PlanDefinition?> GetPlanByProductIdForFulfillmentAsync(string productId, CancellationToken cancellationToken) =>
        _db.Plans
            .Where(plan => plan.GooglePlayProductId == productId
                && plan.AppliesTo == "Personal"
                && plan.Status != PlanStatus.Draft
                && plan.Status != PlanStatus.Retired
                && plan.PurchaseType != "Free")
            .OrderBy(plan => plan.Status == PlanStatus.Active ? 0 : 1)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<PlanDefinition?> GetPlanAsync(Guid planId, CancellationToken cancellationToken) =>
        _db.Plans.FirstOrDefaultAsync(plan => plan.Id == planId, cancellationToken);

    public async Task AddIntentAsync(GooglePlayPurchaseIntent intent, CancellationToken cancellationToken) =>
        await _db.GooglePlayPurchaseIntents.AddAsync(intent, cancellationToken).ConfigureAwait(false);

    public Task<GooglePlayPurchaseIntent?> GetIntentAsync(Guid intentId, CancellationToken cancellationToken) =>
        _db.GooglePlayPurchaseIntents.FirstOrDefaultAsync(item => item.Id == intentId, cancellationToken);

    public async Task<IReadOnlyList<GooglePlayPurchase>> ListAcknowledgementPendingAsync(int take, CancellationToken cancellationToken) =>
        await _db.GooglePlayPurchases
            .Where(item => item.VerificationState == GooglePlayVerificationState.AcknowledgementPending
                && item.AcknowledgementState == GooglePlayAcknowledgementState.Pending)
            .OrderBy(item => item.CreatedAt)
            .Take(take)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
}
