using LifeFitAI.Application.Platform;
using LifeFitAI.Domain.Platform;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Infrastructure.Persistence;

public sealed class RazorpayStore : IRazorpayStore
{
    private readonly ApplicationDbContext _db;

    public RazorpayStore(ApplicationDbContext db) => _db = db;

    public async Task<IReadOnlyList<RazorpayEnvironmentSetting>> ListSettingsAsync(CancellationToken cancellationToken) =>
        await _db.Set<RazorpayEnvironmentSetting>().OrderBy(item => item.Environment).ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task<RazorpayEnvironmentSetting?> SettingAsync(string environment, CancellationToken cancellationToken) =>
        _db.Set<RazorpayEnvironmentSetting>().SingleOrDefaultAsync(item => item.Environment == environment, cancellationToken);

    public Task<RazorpayEnvironmentSetting?> CheckoutSettingAsync(CancellationToken cancellationToken) =>
        _db.Set<RazorpayEnvironmentSetting>().FirstOrDefaultAsync(item => item.IsCheckoutEnvironment && item.Enabled, cancellationToken);

    public async Task AddSettingAsync(RazorpayEnvironmentSetting setting, CancellationToken cancellationToken) =>
        await _db.Set<RazorpayEnvironmentSetting>().AddAsync(setting, cancellationToken).ConfigureAwait(false);

    public Task<RazorpayPlanMapping?> ActiveMappingAsync(Guid planId, string period, string environment, CancellationToken cancellationToken) =>
        _db.Set<RazorpayPlanMapping>().SingleOrDefaultAsync(item => item.PlanId == planId && item.BillingPeriod == period && item.Environment == environment && item.Status == "Active", cancellationToken);

    public Task<RazorpayPlanMapping?> MappingForAmountAsync(Guid planId, string period, string environment, int amountMinor, string currency, CancellationToken cancellationToken) =>
        _db.Set<RazorpayPlanMapping>()
            .Where(item => item.PlanId == planId && item.BillingPeriod == period && item.Environment == environment && item.AmountMinorUnits == amountMinor && item.Currency == currency && item.RazorpayPlanId != null && (item.Status == "Active" || item.Status == "Superseded"))
            .OrderByDescending(item => item.Status == "Active")
            .ThenByDescending(item => item.MappingVersion)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<RazorpayPlanMapping>> MappingsAsync(CancellationToken cancellationToken) =>
        await _db.Set<RazorpayPlanMapping>().OrderByDescending(item => item.CreatedAt).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<int> NextMappingVersionAsync(Guid planId, string period, string environment, CancellationToken cancellationToken) =>
        (await _db.Set<RazorpayPlanMapping>().Where(item => item.PlanId == planId && item.BillingPeriod == period && item.Environment == environment).Select(item => (int?)item.MappingVersion).MaxAsync(cancellationToken).ConfigureAwait(false) ?? 0) + 1;

    public async Task AddMappingAsync(RazorpayPlanMapping mapping, CancellationToken cancellationToken) =>
        await _db.Set<RazorpayPlanMapping>().AddAsync(mapping, cancellationToken).ConfigureAwait(false);

    public Task<SaasSubscription?> SubscriptionForSignupAsync(Guid signupId, CancellationToken cancellationToken) =>
        _db.Set<SaasSubscription>().SingleOrDefaultAsync(item => item.SignupId == signupId, cancellationToken);

    public Task<SaasSubscription?> SubscriptionByRemoteAsync(string environment, string subscriptionId, CancellationToken cancellationToken) =>
        _db.Set<SaasSubscription>().SingleOrDefaultAsync(item => item.Environment == environment && item.RazorpaySubscriptionId == subscriptionId, cancellationToken);

    public async Task AddSubscriptionAsync(SaasSubscription subscription, CancellationToken cancellationToken) =>
        await _db.Set<SaasSubscription>().AddAsync(subscription, cancellationToken).ConfigureAwait(false);

    public Task<bool> PaymentExistsAsync(string environment, string paymentId, CancellationToken cancellationToken) =>
        _db.Set<SaasPayment>().AnyAsync(item => item.Environment == environment && item.RazorpayPaymentId == paymentId, cancellationToken);

    public async Task AddPaymentAsync(SaasPayment payment, CancellationToken cancellationToken) =>
        await _db.Set<SaasPayment>().AddAsync(payment, cancellationToken).ConfigureAwait(false);

    public Task<bool> EventExistsAsync(string environment, string eventId, CancellationToken cancellationToken) =>
        _db.Set<RazorpayWebhookEvent>().AnyAsync(item => item.Environment == environment && item.EventId == eventId, cancellationToken);

    public async Task AddEventAsync(RazorpayWebhookEvent webhook, CancellationToken cancellationToken) =>
        await _db.Set<RazorpayWebhookEvent>().AddAsync(webhook, cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<RazorpayWebhookEvent>> PendingEventsAsync(int take, CancellationToken cancellationToken) =>
        await _db.Set<RazorpayWebhookEvent>().Where(item => item.ProcessingState == "Received" || (item.ProcessingState == "Failed" && item.Attempts < 5)).OrderBy(item => item.ReceivedAt).Take(take).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<SaasSubscriptionView>> ListForAdminAsync(CancellationToken cancellationToken) =>
        await Project(_db.Set<SaasSubscription>()).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<SaasSubscriptionView>> ListForTenantAsync(Guid tenantId, CancellationToken cancellationToken) =>
        await Project(_db.Set<SaasSubscription>().Where(item => item.TenantId == tenantId)).ToListAsync(cancellationToken).ConfigureAwait(false);

    private IQueryable<SaasSubscriptionView> Project(IQueryable<SaasSubscription> source) =>
        from subscription in source
        join signup in _db.TenantSignups on subscription.SignupId equals signup.Id
        orderby subscription.CreatedAt descending
        select new SaasSubscriptionView(subscription.Id, signup.BusinessName, signup.PlanNameSnapshot, subscription.BillingPeriod, subscription.Status, subscription.Environment, subscription.PriceSnapshot, subscription.Currency, subscription.CreatedAt, subscription.NextBillingAt, subscription.LastPaymentStatus, subscription.TenantId);
}
