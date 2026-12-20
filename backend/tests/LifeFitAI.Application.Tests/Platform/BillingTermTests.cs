using FluentAssertions;
using LifeFitAI.Application.Licensing;
using LifeFitAI.Application.Platform;
using LifeFitAI.Domain.Identity;
using LifeFitAI.Domain.Platform;

namespace LifeFitAI.Application.Tests.Platform;

public sealed class BillingTermTests
{
    [Theory]
    [InlineData(null, 1)]
    [InlineData(30, 1)]
    [InlineData(90, 3)]
    [InlineData(180, 6)]
    [InlineData(365, 12)]
    [InlineData(730, 24)]
    [InlineData(45, 1)]
    public void TermMonths_FollowsThePlanDuration(int? days, int months) =>
        BusinessPlanLabels.TermMonths(days).Should().Be(months);

    [Fact]
    public void MonthlyOffer_ChargesTheWholeDuration()
    {
        var plan = Paid(90);

        SignupPlanRules.TryOffer(plan, "Monthly", out var period, out var price, out var currency).Should().BeTrue();

        period.Should().Be(SignupBillingPeriod.Monthly);
        price.Should().Be(597m);
        currency.Should().Be("INR");
    }

    [Fact]
    public void YearlyOffer_KeepsTheYearlyPrice()
    {
        SignupPlanRules.TryOffer(Paid(90), "Yearly", out _, out var price, out _).Should().BeTrue();
        price.Should().Be(1990m);
    }

    [Fact]
    public void SyncKey_RecordsTheBillingInterval()
    {
        var planId = Guid.NewGuid();
        var quarterly = RazorpayPlanMapping.Start(Guid.NewGuid(), planId, "Monthly", RazorpayEnvironmentSetting.Test, 59700, "INR", 2, RazorpayPlanTerm.SyncKey(planId, "Monthly", 3, RazorpayEnvironmentSetting.Test, 2), null, DateTime.UtcNow);
        var legacy = RazorpayPlanMapping.Start(Guid.NewGuid(), planId, "Monthly", RazorpayEnvironmentSetting.Test, 19900, "INR", 1, $"gv-{planId:N}-Monthly-Test-v1", null, DateTime.UtcNow);
        var yearly = RazorpayPlanMapping.Start(Guid.NewGuid(), planId, "Yearly", RazorpayEnvironmentSetting.Live, 199000, "INR", 1, RazorpayPlanTerm.SyncKey(planId, "Yearly", 12, RazorpayEnvironmentSetting.Live, 1), null, DateTime.UtcNow);

        RazorpayPlanTerm.Months(quarterly).Should().Be(3);
        RazorpayPlanTerm.Months(legacy).Should().Be(1);
        RazorpayPlanTerm.Months(yearly).Should().Be(12);
        quarterly.SyncKey.Length.Should().BeLessThanOrEqualTo(80);
        BusinessPlanLabels.TermLabel(3).Should().Be("3 months");
        BusinessPlanLabels.TermLabel(12).Should().Be("1 year");
    }

    private static PlanDefinition Paid(int validityDays)
    {
        var plan = PlanDefinition.Create(Guid.NewGuid(), "QUARTER", "Quarter", null, "Business", 1, 10);
        plan.Activate();
        plan.ConfigureCatalogue(false, null, null, null, false, "Subscription", null, null, validityDays);
        plan.ConfigureBusinessOffer(true, 199, 1990, "INR", false);
        return plan;
    }
}
