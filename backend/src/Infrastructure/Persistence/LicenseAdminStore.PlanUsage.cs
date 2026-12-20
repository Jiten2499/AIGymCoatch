using System.Linq.Expressions;
using LifeFitAI.Application.Licensing;
using LifeFitAI.Domain.Billing;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Platform;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Infrastructure.Persistence;

public sealed partial class LicenseAdminStore
{
    private const int UsageRowLimit = 50;

    private static readonly TenantSignupStatus[] ClosedSignupStatuses =
    [
        TenantSignupStatus.Completed,
        TenantSignupStatus.Expired,
        TenantSignupStatus.Cancelled,
        TenantSignupStatus.Rejected,
    ];

    private static readonly string[] EndedRazorpayStatuses = ["Cancelled", "Completed", "Failed", "Expired"];

    private static readonly Expression<Func<Subscription, bool>> LiveSubscription =
        item => item.Status == SubscriptionStatus.Active || item.Status == SubscriptionStatus.Suspended;

    private static readonly Expression<Func<SaasSubscription, bool>> LiveRazorpay =
        item => !EndedRazorpayStatuses.Contains(item.Status);

    private static readonly Expression<Func<GooglePlayPurchaseIntent, bool>> LiveIntent =
        item => item.Status == GooglePlayPurchaseIntentStatus.Created || item.Status == GooglePlayPurchaseIntentStatus.PendingPayment;

    private static readonly Expression<Func<TenantSignup, bool>> OpenSignup =
        item => !ClosedSignupStatuses.Contains(item.Status);

    public async Task<bool> PlanInUseAsync(Guid planId, CancellationToken cancellationToken) =>
        await _db.Subscriptions.Where(item => item.PlanId == planId).AnyAsync(LiveSubscription, cancellationToken).ConfigureAwait(false)
        || await _db.Set<SaasSubscription>().Where(item => item.PlanId == planId).AnyAsync(LiveRazorpay, cancellationToken).ConfigureAwait(false)
        || await _db.GooglePlayPurchaseIntents.Where(item => item.PlanId == planId).AnyAsync(LiveIntent, cancellationToken).ConfigureAwait(false)
        || await _db.TenantSignups.Where(item => item.SelectedPlanId == planId).AnyAsync(OpenSignup, cancellationToken).ConfigureAwait(false);

    public async Task<PlanUsageResponse> PlanUsageAsync(Guid planId, CancellationToken cancellationToken)
    {
        var subscriptions = await (
            from subscription in _db.Subscriptions.AsNoTracking()
            where subscription.PlanId == planId
            join tenant in _db.Tenants.AsNoTracking() on subscription.TenantId equals tenant.Id into tenants
            from tenant in tenants.DefaultIfEmpty()
            join user in _db.Users.AsNoTracking() on subscription.UserId equals user.Id into users
            from user in users.DefaultIfEmpty()
            orderby subscription.StartsAt descending
            select new PlanUsageItem(subscription.Id, "Subscription", tenant != null ? tenant.Name : user != null ? user.Email : "Unknown", subscription.Status.ToString(), subscription.StartsAt, subscription.Status == SubscriptionStatus.Active || subscription.Status == SubscriptionStatus.Suspended, null))
            .Take(UsageRowLimit).ToListAsync(cancellationToken).ConfigureAwait(false);

        var saas = await (
            from subscription in _db.Set<SaasSubscription>().AsNoTracking()
            where subscription.PlanId == planId
            join signup in _db.TenantSignups.AsNoTracking() on subscription.SignupId equals signup.Id into signups
            from signup in signups.DefaultIfEmpty()
            orderby subscription.CreatedAt descending
            select new PlanUsageItem(subscription.Id, "Razorpay subscription", signup != null ? signup.BusinessName : "Unknown", subscription.Status, subscription.CreatedAt, !EndedRazorpayStatuses.Contains(subscription.Status), subscription.RazorpaySubscriptionId))
            .Take(UsageRowLimit).ToListAsync(cancellationToken).ConfigureAwait(false);

        var intents = await (
            from intent in _db.GooglePlayPurchaseIntents.AsNoTracking()
            where intent.PlanId == planId
            join user in _db.Users.AsNoTracking() on intent.UserId equals user.Id into users
            from user in users.DefaultIfEmpty()
            orderby intent.CreatedAt descending
            select new PlanUsageItem(intent.Id, "Google Play checkout", user != null ? user.Email : "Unknown", intent.Status.ToString(), intent.CreatedAt, intent.Status == GooglePlayPurchaseIntentStatus.Created || intent.Status == GooglePlayPurchaseIntentStatus.PendingPayment, null))
            .Take(UsageRowLimit).ToListAsync(cancellationToken).ConfigureAwait(false);

        var purchases = await (
            from purchase in _db.GooglePlayPurchases.AsNoTracking()
            where purchase.PlanId == planId
            join user in _db.Users.AsNoTracking() on purchase.UserId equals user.Id into users
            from user in users.DefaultIfEmpty()
            orderby purchase.CreatedAt descending
            select new PlanUsageItem(purchase.Id, "Google Play purchase", user != null ? user.Email : "Unknown", purchase.GooglePurchaseState, purchase.CreatedAt, false, null))
            .Take(UsageRowLimit).ToListAsync(cancellationToken).ConfigureAwait(false);

        var signupsOpen = await _db.TenantSignups.AsNoTracking()
            .Where(signup => signup.SelectedPlanId == planId)
            .Where(OpenSignup)
            .OrderByDescending(signup => signup.CreatedAt)
            .Select(signup => new PlanUsageItem(signup.Id, "Open signup", signup.BusinessName, signup.Status.ToString(), signup.CreatedAt, true, null))
            .Take(UsageRowLimit).ToListAsync(cancellationToken).ConfigureAwait(false);

        var items = subscriptions.Concat(saas).Concat(intents).Concat(purchases).Concat(signupsOpen)
            .OrderByDescending(item => item.Blocking)
            .ThenByDescending(item => item.CreatedAt)
            .ToList();
        return new PlanUsageResponse(
            await _db.Subscriptions.Where(item => item.PlanId == planId).CountAsync(LiveSubscription, cancellationToken).ConfigureAwait(false),
            await _db.Set<SaasSubscription>().Where(item => item.PlanId == planId).CountAsync(LiveRazorpay, cancellationToken).ConfigureAwait(false),
            await _db.GooglePlayPurchaseIntents.Where(item => item.PlanId == planId).CountAsync(LiveIntent, cancellationToken).ConfigureAwait(false),
            await _db.TenantSignups.Where(item => item.SelectedPlanId == planId).CountAsync(OpenSignup, cancellationToken).ConfigureAwait(false),
            items);
    }
}
