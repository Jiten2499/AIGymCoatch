using FluentAssertions;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Licensing;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Abstractions;
using NSubstitute;

namespace LifeFitAI.Application.Tests.Licensing;

public sealed class FeatureFlagPersonalPlanTests
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly DateTime _now = new(2026, 11, 24, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task PlatformMember_UsesPersonalEnterprisePlanForAiWorkoutGeneration()
    {
        var platform = Tenant.Create(PlatformConstants.PlatformTenantId, PlatformConstants.PlatformTenantName, TenantType.Platform);
        var freePlanId = Guid.NewGuid();
        var enterprisePlanId = Guid.NewGuid();
        var tenantSubscription = Subscription.ForTenant(Guid.NewGuid(), platform.Id, freePlanId, _now, 0);
        var personalSubscription = Subscription.ForUser(Guid.NewGuid(), _userId, enterprisePlanId, _now, 1000);

        var tenants = Substitute.For<ITenantRepository>();
        tenants.GetAsync(platform.Id, Arg.Any<CancellationToken>()).Returns(platform);

        var subscriptions = Substitute.For<ISubscriptionService>();
        subscriptions.GetActiveAsync(platform.Id, Arg.Any<CancellationToken>()).Returns(tenantSubscription);
        subscriptions.GetActiveForUserAsync(_userId, Arg.Any<CancellationToken>()).Returns(personalSubscription);
        subscriptions.IsUsableAsync(platform.Id, Arg.Any<CancellationToken>()).Returns(true);

        var entitlements = Substitute.For<IEntitlementStore>();
        entitlements.PlanFeatureAsync(freePlanId, FeatureCodes.AiWorkoutGeneration, Arg.Any<CancellationToken>()).Returns(true);
        entitlements.PlanFeatureAsync(enterprisePlanId, FeatureCodes.AiWorkoutGeneration, Arg.Any<CancellationToken>()).Returns(true);
        entitlements.PlanFeatureAsync(freePlanId, FeatureCodes.Nutrition, Arg.Any<CancellationToken>()).Returns(false);
        entitlements.PlanFeatureAsync(enterprisePlanId, FeatureCodes.Nutrition, Arg.Any<CancellationToken>()).Returns(true);
        entitlements.RequiresSeatAsync(FeatureCodes.AiWorkoutGeneration, Arg.Any<CancellationToken>()).Returns(true);
        entitlements.RequiresSeatAsync(FeatureCodes.Nutrition, Arg.Any<CancellationToken>()).Returns(false);
        entitlements.HasSeatAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(false);

        var service = new FeatureFlagService(subscriptions, tenants, Actor(_userId, platform.Id), Clock(), entitlements);

        (await service.IsEnabledAsync(platform.Id, FeatureCodes.AiWorkoutGeneration, CancellationToken.None)).Should().BeTrue();
        (await service.IsEnabledAsync(platform.Id, FeatureCodes.Nutrition, CancellationToken.None)).Should().BeTrue();
        await entitlements.Received(1).PlanFeatureAsync(enterprisePlanId, FeatureCodes.AiWorkoutGeneration, Arg.Any<CancellationToken>());
        await entitlements.DidNotReceive().HasSeatAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PlatformMember_WithoutPersonalPlanOrSeat_DoesNotGetSeatRequiredAi()
    {
        var platform = Tenant.Create(PlatformConstants.PlatformTenantId, PlatformConstants.PlatformTenantName, TenantType.Platform);
        var freePlanId = Guid.NewGuid();
        var tenantSubscription = Subscription.ForTenant(Guid.NewGuid(), platform.Id, freePlanId, _now, 0);

        var tenants = Substitute.For<ITenantRepository>();
        tenants.GetAsync(platform.Id, Arg.Any<CancellationToken>()).Returns(platform);

        var subscriptions = Substitute.For<ISubscriptionService>();
        subscriptions.GetActiveAsync(platform.Id, Arg.Any<CancellationToken>()).Returns(tenantSubscription);
        subscriptions.GetActiveForUserAsync(_userId, Arg.Any<CancellationToken>()).Returns((Subscription?)null);

        var entitlements = Substitute.For<IEntitlementStore>();
        entitlements.PlanFeatureAsync(freePlanId, FeatureCodes.AiWorkoutGeneration, Arg.Any<CancellationToken>()).Returns(true);
        entitlements.RequiresSeatAsync(FeatureCodes.AiWorkoutGeneration, Arg.Any<CancellationToken>()).Returns(true);
        entitlements.HasSeatAsync(tenantSubscription.Id, _userId, _now, Arg.Any<CancellationToken>()).Returns(false);

        var service = new FeatureFlagService(subscriptions, tenants, Actor(_userId, platform.Id), Clock(), entitlements);

        (await service.IsEnabledAsync(platform.Id, FeatureCodes.AiWorkoutGeneration, CancellationToken.None)).Should().BeFalse();
        await entitlements.Received(1).HasSeatAsync(tenantSubscription.Id, _userId, _now, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BusinessMember_WithActiveSeat_GetsSeatRequiredAi()
    {
        var gym = Tenant.Create(Guid.NewGuid(), "Gym", TenantType.Gym);
        var planId = Guid.NewGuid();
        var subscription = Subscription.ForTenant(Guid.NewGuid(), gym.Id, planId, _now, 10);

        var tenants = Substitute.For<ITenantRepository>();
        tenants.GetAsync(gym.Id, Arg.Any<CancellationToken>()).Returns(gym);

        var subscriptions = Substitute.For<ISubscriptionService>();
        subscriptions.GetActiveAsync(gym.Id, Arg.Any<CancellationToken>()).Returns(subscription);

        var entitlements = Substitute.For<IEntitlementStore>();
        entitlements.PlanFeatureAsync(planId, FeatureCodes.AiWorkoutGeneration, Arg.Any<CancellationToken>()).Returns(true);
        entitlements.RequiresSeatAsync(FeatureCodes.AiWorkoutGeneration, Arg.Any<CancellationToken>()).Returns(true);
        entitlements.HasSeatAsync(subscription.Id, _userId, _now, Arg.Any<CancellationToken>()).Returns(true);

        var service = new FeatureFlagService(subscriptions, tenants, Actor(_userId, gym.Id), Clock(), entitlements);

        (await service.IsEnabledAsync(gym.Id, FeatureCodes.AiWorkoutGeneration, CancellationToken.None)).Should().BeTrue();
    }

    private ICurrentActor Actor(Guid userId, Guid tenantId)
    {
        var actor = Substitute.For<ICurrentActor>();
        actor.UserId.Returns(userId);
        actor.TenantId.Returns(tenantId);
        return actor;
    }

    private IDateTimeProvider Clock()
    {
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(_now);
        return clock;
    }
}
