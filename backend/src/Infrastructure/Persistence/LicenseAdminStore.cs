using LifeFitAI.Application.Licensing;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Results;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Infrastructure.Persistence;

public sealed partial class LicenseAdminStore : ILicenseAdminStore, IPlanDefinitionRepository
{
    private readonly ApplicationDbContext _db;

    public LicenseAdminStore(ApplicationDbContext db) => _db = db;

    public Task<PlanDefinition?> GetByCodeAsync(string code, CancellationToken cancellationToken) =>
        _db.Plans.FirstOrDefaultAsync(plan => plan.Code == code, cancellationToken);

    public async Task<IReadOnlyList<PlanFeature>> GetFeaturesAsync(Guid planId, CancellationToken cancellationToken) =>
        await _db.PlanFeatures.Where(feature => feature.PlanId == planId).ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task<bool> PlanCodeExistsAsync(string code, CancellationToken cancellationToken) =>
        _db.Plans.AnyAsync(plan => plan.Code == code, cancellationToken);

    public async Task AddPlanAsync(PlanDefinition plan, CancellationToken cancellationToken) =>
        await _db.Plans.AddAsync(plan, cancellationToken).ConfigureAwait(false);

    public Task<PlanDefinition?> GetPlanAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Plans.FirstOrDefaultAsync(plan => plan.Id == id, cancellationToken);

    public Task<PlanDefinition?> GetPlanIncludingDeletedAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Plans.IgnoreQueryFilters().FirstOrDefaultAsync(plan => plan.Id == id, cancellationToken);

    public async Task SetFeatureAsync(Guid planId, string featureCode, bool enabled, DateTime utcNow, CancellationToken cancellationToken)
    {
        var row = await _db.PlanFeatures.FirstOrDefaultAsync(feature => feature.PlanId == planId && feature.FeatureCode == featureCode, cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            await _db.PlanFeatures.AddAsync(PlanFeature.Create(Guid.NewGuid(), planId, featureCode, enabled, utcNow), cancellationToken).ConfigureAwait(false);
            return;
        }

        row.SetEnabled(enabled, utcNow);
    }

    public async Task<IReadOnlyList<Guid>> TenantsForPlanAsync(Guid planId, CancellationToken cancellationToken) =>
        await _db.Subscriptions
            .Where(subscription => subscription.PlanId == planId && subscription.TenantId != null)
            .Select(subscription => subscription.TenantId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<PlanResponse>> ListPlansAsync(CancellationToken cancellationToken)
    {
        var plans = await _db.Plans.OrderBy(plan => plan.SortOrder).ThenBy(plan => plan.Code).ToListAsync(cancellationToken).ConfigureAwait(false);
        var counts = await _db.PlanFeatures.Where(feature => feature.Enabled)
            .GroupBy(feature => feature.PlanId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var enabled = counts.ToDictionary(item => item.Key, item => item.Count);
        return plans.Select(plan => MapPlan(plan, enabled.GetValueOrDefault(plan.Id))).ToArray();
    }

    private static PlanResponse MapPlan(PlanDefinition plan, int enabledFeatures) =>
        new(
            plan.Id,
            plan.Code,
            plan.Name,
            plan.Status.ToString(),
            plan.AppliesTo,
            plan.BaseCapacity,
            plan.Description,
            plan.SortOrder,
            plan.ShowInGrowFit,
            enabledFeatures,
            plan.PurchaseType,
            plan.HighlightRecommended,
            plan.BadgeText,
            plan.DisplayName,
            plan.ShortDescription,
            plan.GooglePlayProductId,
            plan.GooglePlayBasePlanId,
            plan.ValidityDays,
            plan.Price,
            plan.Currency,
            plan.IsConsumable,
            plan.ShowOnWebsite,
            plan.MonthlyPrice,
            plan.YearlyPrice,
            plan.PublicCurrency,
            plan.FreeSelfService,
            plan.MonthlyListPrice,
            plan.YearlyListPrice);

    public async Task<IReadOnlyList<GrowFitPlanSource>> ListGrowFitSourcesAsync(CancellationToken cancellationToken)
    {
        var plans = await _db.Plans
            .Where(plan => plan.AppliesTo == "Personal" && plan.Status == PlanStatus.Active && plan.ShowInGrowFit)
            .OrderBy(plan => plan.SortOrder)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var planIds = plans.Select(plan => plan.Id).ToArray();
        var links = await _db.PlanFeatures.Where(feature => planIds.Contains(feature.PlanId) && feature.Enabled).ToListAsync(cancellationToken).ConfigureAwait(false);
        var codes = links.Select(feature => feature.FeatureCode).Distinct().ToArray();
        var names = await _db.FeatureDefinitions.Where(feature => codes.Contains(feature.Code))
            .ToDictionaryAsync(feature => feature.Code, feature => feature, cancellationToken).ConfigureAwait(false);
        return plans.Select(plan => new GrowFitPlanSource(
            plan.Id,
            plan.Code,
            plan.Name,
            plan.Description,
            plan.AppliesTo,
            plan.Status.ToString(),
            plan.SortOrder,
            plan.ShowInGrowFit,
            plan.DisplayName,
            plan.ShortDescription,
            plan.BadgeText,
            plan.HighlightRecommended,
            plan.PurchaseType,
            plan.GooglePlayProductId,
            plan.GooglePlayBasePlanId,
            plan.ValidityDays,
            plan.Price,
            plan.Currency,
            links.Where(feature => feature.PlanId == plan.Id).Select(feature =>
            {
                names.TryGetValue(feature.FeatureCode, out var definition);
                return new GrowFitPlanFeature(feature.FeatureCode, definition?.Name ?? feature.FeatureCode, definition?.Description);
            }).ToArray())).ToArray();
    }

    public Task<Subscription?> GetSubscriptionAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Subscriptions.FirstOrDefaultAsync(subscription => subscription.Id == id, cancellationToken);

    public Task<Subscription?> GetActiveSubscriptionAsync(Guid tenantId, CancellationToken cancellationToken) =>
        _db.Subscriptions.FirstOrDefaultAsync(
            subscription => subscription.SubscriberType == SubscriberType.Tenant
                && subscription.TenantId == tenantId
                && subscription.Status == SubscriptionStatus.Active,
            cancellationToken);

    public async Task<Guid?> SubscriptionTenantAsync(Guid subscriptionId, CancellationToken cancellationToken) =>
        await _db.Subscriptions.Where(subscription => subscription.Id == subscriptionId)
            .Select(subscription => subscription.TenantId)
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);

    public Task<int> ActiveSeatCountAsync(Guid subscriptionId, CancellationToken cancellationToken) =>
        _db.SubscriptionSeats.CountAsync(seat => seat.SubscriptionId == subscriptionId && seat.Status == SeatStatus.Active, cancellationToken);

    public Task<SubscriptionSeat?> ActiveSeatForUserAsync(Guid subscriptionId, Guid userId, CancellationToken cancellationToken) =>
        _db.SubscriptionSeats.FirstOrDefaultAsync(seat => seat.SubscriptionId == subscriptionId && seat.UserId == userId && seat.Status == SeatStatus.Active, cancellationToken);

    public async Task AddSeatAsync(SubscriptionSeat seat, CancellationToken cancellationToken) =>
        await _db.SubscriptionSeats.AddAsync(seat, cancellationToken).ConfigureAwait(false);

    public Task<SubscriptionSeat?> GetSeatAsync(Guid id, CancellationToken cancellationToken) =>
        _db.SubscriptionSeats.FirstOrDefaultAsync(seat => seat.Id == id, cancellationToken);

    public async Task<IReadOnlyList<LicenseAssignmentResponse>> ListAssignmentsAsync(Guid tenantId, CancellationToken cancellationToken) =>
        await (from seat in _db.SubscriptionSeats
               join subscription in _db.Subscriptions on seat.SubscriptionId equals subscription.Id
               where subscription.TenantId == tenantId
               orderby seat.AssignedAt descending
               select new LicenseAssignmentResponse(seat.Id, seat.UserId, seat.Status.ToString(), seat.AssignedAt, seat.ReleasedAt))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<ExpiringLicenseResponse>> ExpiringAsync(DateTime until, CancellationToken cancellationToken)
    {
        var rows = await _db.Subscriptions
            .Where(subscription => subscription.SubscriberType == SubscriberType.Tenant
                && subscription.Status == SubscriptionStatus.Active
                && subscription.ExpiresAt != null
                && subscription.ExpiresAt <= until)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var result = new List<ExpiringLicenseResponse>();
        foreach (var subscription in rows)
        {
            result.Add(new ExpiringLicenseResponse(
                subscription.Id,
                subscription.TenantId ?? Guid.Empty,
                await PlanCodeAsync(subscription.PlanId, cancellationToken).ConfigureAwait(false) ?? string.Empty,
                subscription.ExpiresAt));
        }

        return result;
    }

    public async Task<string?> PlanCodeAsync(Guid planId, CancellationToken cancellationToken) =>
        await _db.Plans.IgnoreQueryFilters().Where(plan => plan.Id == planId).Select(plan => plan.Code).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);

    public Task LockSubscriptionAsync(Guid subscriptionId, CancellationToken cancellationToken) =>
        _db.Database.ExecuteSqlInterpolatedAsync(
            $@"DECLARE @LockedId uniqueidentifier;
SELECT @LockedId = Id FROM app.Subscriptions WITH (UPDLOCK, HOLDLOCK) WHERE Id = {subscriptionId} AND DeletedAt IS NULL;",
            cancellationToken);

    public async Task<SeatReservation> ReserveSeatAsync(Guid tenantId, Guid subscriptionId, Guid userId, Guid? assignedBy, DateTime utcNow, CancellationToken cancellationToken)
    {
        await SeatAssignmentLock.AcquireAsync(_db, tenantId, userId, cancellationToken).ConfigureAwait(false);
        await LockSubscriptionAsync(subscriptionId, cancellationToken).ConfigureAwait(false);
        var subscription = await _db.Subscriptions.FirstOrDefaultAsync(item => item.Id == subscriptionId && item.TenantId == tenantId, cancellationToken).ConfigureAwait(false);
        if (subscription is null)
        {
            return SeatReservation.Fail(new Error("license.not_found", "This workspace does not have a usable subscription."));
        }

        await _db.Entry(subscription).ReloadAsync(cancellationToken).ConfigureAwait(false);
        if (!subscription.IsUsable(utcNow))
        {
            return SeatReservation.Fail(new Error("license.not_found", "This workspace does not have a usable subscription."));
        }

        if (await ActiveSeatForUserAsync(subscriptionId, userId, cancellationToken).ConfigureAwait(false) is not null)
        {
            return SeatReservation.Fail(new Error("license.assignment_conflict", "That person already has an active seat."));
        }

        var assigned = await ActiveSeatCountAsync(subscriptionId, cancellationToken).ConfigureAwait(false);
        if (!SeatAllocator.HasCapacity(subscription.Seats, assigned))
        {
            return SeatReservation.Fail(new Error("license.capacity_conflict", "No seats are available."));
        }

        var seat = SubscriptionSeat.Create(Guid.NewGuid(), subscriptionId, userId, assignedBy, utcNow);
        await AddSeatAsync(seat, cancellationToken).ConfigureAwait(false);
        return SeatReservation.Ok(seat);
    }

    public async Task AddSubscriptionAsync(Subscription subscription, CancellationToken cancellationToken) =>
        await _db.Subscriptions.AddAsync(subscription, cancellationToken).ConfigureAwait(false);

    public Task<Subscription?> GetActiveUserSubscriptionAsync(Guid userId, CancellationToken cancellationToken) =>
        _db.Subscriptions.FirstOrDefaultAsync(
            subscription => subscription.SubscriberType == SubscriberType.User
                && subscription.UserId == userId
                && subscription.Status == SubscriptionStatus.Active,
            cancellationToken);
}

public sealed class EfEntitlementStore : IEntitlementStore
{
    private readonly ApplicationDbContext _db;

    public EfEntitlementStore(ApplicationDbContext db) => _db = db;

    public async Task<bool?> PlanFeatureAsync(Guid planId, string featureCode, CancellationToken cancellationToken)
    {
        var plan = await _db.Plans.FirstOrDefaultAsync(item => item.Id == planId, cancellationToken).ConfigureAwait(false);
        if (plan is null || plan.Status != PlanStatus.Active)
        {
            return false;
        }

        var feature = await _db.PlanFeatures.FirstOrDefaultAsync(item => item.PlanId == planId && item.FeatureCode == featureCode, cancellationToken).ConfigureAwait(false);
        return feature?.Enabled ?? false;
    }

    public async Task<bool> RequiresSeatAsync(string featureCode, CancellationToken cancellationToken)
    {
        var feature = await _db.FeatureDefinitions.FirstOrDefaultAsync(item => item.Code == featureCode && item.IsActive, cancellationToken).ConfigureAwait(false);
        return feature is { Scope: FeatureScope.User };
    }

    public Task<bool> HasSeatAsync(Guid subscriptionId, Guid userId, DateTime utcNow, CancellationToken cancellationToken) =>
        _db.SubscriptionSeats.AnyAsync(seat => seat.SubscriptionId == subscriptionId && seat.UserId == userId && seat.Status == SeatStatus.Active, cancellationToken);
}
