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
    public async Task PlatformMember_WithoutPersonalPlan_FallsBackToTenantPlan()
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

        var service = new FeatureFlagService(subscriptions, tenants, Actor(_userId, platform.Id), Clock(), entitlements);

        (await service.IsEnabledAsync(platform.Id, FeatureCodes.AiWorkoutGeneration, CancellationToken.None)).Should().BeTrue();
        await entitlements.Received(1).PlanFeatureAsync(freePlanId, FeatureCodes.AiWorkoutGeneration, Arg.Any<CancellationToken>());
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
