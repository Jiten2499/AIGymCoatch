using FluentAssertions;
using LifeFitAI.Application.Licensing;
using LifeFitAI.Domain.Identity;

namespace LifeFitAI.Application.Tests.Licensing;

public sealed class PlanDiscountTests
{
    [Fact]
    public void ActualPrice_IsKeptOnlyWhenItIsAboveThePricePaid()
    {
        var plan = Business();

        plan.ConfigureBusinessOffer(true, 149, 1490, "INR", false, 199, 1490);

        plan.MonthlyListPrice.Should().Be(199);
        plan.YearlyListPrice.Should().BeNull();
        plan.MonthlyPrice.Should().Be(149);
    }

    [Theory]
    [InlineData(199d, 149d, 25)]
    [InlineData(999d, 832.5d, 17)]
    [InlineData(149d, 149d, null)]
    [InlineData(null, 149d, null)]
    public void DiscountPercent_IsRoundedFromBothPrices(double? list, double price, int? expected) =>
        PlanDefinition.DiscountPercent(list is double value ? (decimal)value : null, (decimal)price).Should().Be(expected);

    [Fact]
    public void PersonalPlan_ClearsActualPrices()
    {
        var plan = PlanDefinition.Create(Guid.NewGuid(), "PERSONAL", "Personal", null, "Personal", 1, 0);

        plan.ConfigureBusinessOffer(true, 149, 1490, "INR", false, 199, 1990);

        plan.MonthlyListPrice.Should().BeNull();
        plan.YearlyListPrice.Should().BeNull();
    }

    [Theory]
    [InlineData(99, 149, "license.list_price_invalid")]
    [InlineData(199, 0, "license.list_price_invalid")]
    [InlineData(-1, 149, "license.price_invalid")]
    public void OfferError_RejectsAnInvalidActualPrice(double list, double price, string code) =>
        BusinessPlanLabels.OfferError("Business", (decimal)price, null, "INR", (decimal)list, null)!.Code.Should().Be(code);

    [Fact]
    public void OfferError_AcceptsAnActualPriceAboveThePricePaid() =>
        BusinessPlanLabels.OfferError("Business", 149, 1490, "INR", 199, 1990).Should().BeNull();

    private static PlanDefinition Business()
    {
        var plan = PlanDefinition.Create(Guid.NewGuid(), "GROW", "Grow", null, "Business", 1, 10);
        plan.Activate();
        return plan;
    }
}
