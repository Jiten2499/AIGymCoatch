using FluentAssertions;
using LifeFitAI.Application.Licensing;
using LifeFitAI.Domain.Identity;

namespace LifeFitAI.Application.Tests.Licensing;

public sealed class PersonalPlanRulesTests
{
    [Fact]
    public void Catalogue_IncludesOnlyActivePublishedPersonalPlans()
    {
        PersonalPlanRules.VisibleInGrowFit("Personal", "Active", true).Should().BeTrue();
        PersonalPlanRules.VisibleInGrowFit("Personal", "Active", false).Should().BeFalse();
        PersonalPlanRules.VisibleInGrowFit("Personal", "Inactive", true).Should().BeFalse();
        PersonalPlanRules.VisibleInGrowFit("Personal", "Retired", true).Should().BeFalse();
        PersonalPlanRules.VisibleInGrowFit("Business", "Active", true).Should().BeFalse();
        PersonalPlanRules.VisibleInGrowFit("Any", "Active", true).Should().BeFalse();
    }

    [Fact]
    public void Catalogue_ClearsMobileFieldsWhenAudienceIsNotPersonal()
    {
        var plan = PlanDefinition.Create(Guid.NewGuid(), "BASIC", "Basic", null, "Business", 1, 10);
        plan.ConfigureCatalogue(true, "Shown", "Short", "Best", true, "Subscription", "sku", "monthly", 30);

        plan.ShowInGrowFit.Should().BeFalse();
        plan.PurchaseType.Should().Be("Free");
        plan.GooglePlayProductId.Should().BeNull();
    }

    [Fact]
    public void RetiredPlan_CannotActivate()
    {
        var plan = PlanDefinition.Create(Guid.NewGuid(), "PERSONAL_PRO", "Pro", null, "Personal", 2, 0);
        plan.Activate().Should().BeTrue();
        plan.Retire();
        plan.Activate().Should().BeFalse();
        plan.Status.Should().Be(PlanStatus.Retired);
    }
}
