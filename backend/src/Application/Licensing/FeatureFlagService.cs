using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Abstractions;

namespace LifeFitAI.Application.Licensing;

public interface IFeatureFlagService
{
    Task<bool> IsEnabledAsync(Guid tenantId, string featureCode, CancellationToken cancellationToken);
}

/// <summary>
/// Computes entitlements from the active subscription and its plan features.
/// Personal members on the platform tenant use their user subscription when one exists;
/// business workspaces continue to use the tenant subscription. User-scoped features
/// require a seat on multi-seat business plans, while personal plan owners and
/// capacity-less plans are entitled without a seat row.
/// </summary>
public sealed class FeatureFlagService : IFeatureFlagService
{
    private readonly ISubscriptionService _subscriptions;
    private readonly ITenantRepository _tenants;
    private readonly ICurrentActor _actor;
    private readonly IDateTimeProvider _clock;
    private readonly IEntitlementStore _entitlements;

    public FeatureFlagService(
        ISubscriptionService subscriptions,
        ITenantRepository tenants,
        ICurrentActor actor,
        IDateTimeProvider clock,
        IEntitlementStore entitlements)
    {
        _subscriptions = subscriptions;
        _tenants = tenants;
        _actor = actor;
        _clock = clock;
        _entitlements = entitlements;
    }

    public async Task<bool> IsEnabledAsync(Guid tenantId, string featureCode, CancellationToken cancellationToken)
    {
        var tenant = await _tenants.GetAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (tenant is null || tenant.Status != TenantStatus.Active)
        {
            return false;
        }

        var now = _clock.UtcNow;
        var subscription = await ResolveSubscriptionAsync(tenant, now, cancellationToken).ConfigureAwait(false);
        if (subscription is null || !subscription.IsUsable(now))
        {
            return false;
        }

        var enabled = await _entitlements.PlanFeatureAsync(subscription.PlanId, featureCode, cancellationToken).ConfigureAwait(false);
        if (enabled != true)
        {
            return false;
        }

        if (!await _entitlements.RequiresSeatAsync(featureCode, cancellationToken).ConfigureAwait(false))
        {
            return true;
        }

        if (_actor.UserId is not Guid userId)
        {
            return false;
        }

        if (subscription.SubscriberType == SubscriberType.User && subscription.UserId == userId)
        {
            return true;
        }

        if (subscription.Seats <= 0)
        {
            return true;
        }

        return await _entitlements.HasSeatAsync(subscription.Id, userId, now, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Subscription?> ResolveSubscriptionAsync(Tenant tenant, DateTime utcNow, CancellationToken cancellationToken)
    {
        if (tenant.TenantType == TenantType.Platform && _actor.UserId is Guid userId)
        {
            var personal = await _subscriptions.GetActiveForUserAsync(userId, cancellationToken).ConfigureAwait(false);
            if (personal is not null && personal.IsUsable(utcNow))
            {
                return personal;
            }
        }

        return await _subscriptions.GetActiveAsync(tenant.Id, cancellationToken).ConfigureAwait(false);
    }
}
