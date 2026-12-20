using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Platform;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Infrastructure.Persistence;

public sealed partial class LicenseAdminStore
{
    private static readonly TenantSignupStatus[] ClosedSignupStatuses =
    [
        TenantSignupStatus.Completed,
        TenantSignupStatus.Expired,
        TenantSignupStatus.Cancelled,
        TenantSignupStatus.Rejected,
    ];

    public async Task<bool> PlanInUseAsync(Guid planId, CancellationToken cancellationToken) =>
        await _db.Subscriptions.AnyAsync(item => item.PlanId == planId, cancellationToken).ConfigureAwait(false)
        || await _db.GooglePlayPurchases.AnyAsync(item => item.PlanId == planId, cancellationToken).ConfigureAwait(false)
        || await _db.GooglePlayPurchaseIntents.AnyAsync(item => item.PlanId == planId, cancellationToken).ConfigureAwait(false)
        || await _db.Set<SaasSubscription>().AnyAsync(item => item.PlanId == planId, cancellationToken).ConfigureAwait(false)
        || await _db.TenantSignups.AnyAsync(item => item.SelectedPlanId == planId && !ClosedSignupStatuses.Contains(item.Status), cancellationToken).ConfigureAwait(false);
}
