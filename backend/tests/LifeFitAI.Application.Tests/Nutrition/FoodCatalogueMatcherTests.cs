using FluentAssertions;
using LifeFitAI.Application.Fitness;
using LifeFitAI.Application.Fitness.Nutrition;
using LifeFitAI.Domain.Fitness;
using NSubstitute;
using Xunit;

namespace LifeFitAI.Application.Tests.Nutrition;

public sealed class FoodCatalogueMatcherTests
{
    [Fact]
    public async Task MatchAsync_uses_normalized_name_exact_hit()
    {
        var roti = FoodCatalogueItem.Create(Guid.Parse("A1000001-0000-4000-8000-000000000001"), "Roti", "Grain", "Whole Wheat", "piece", 40, 297, 11, 51, 4.5m);
        var nutrition = Substitute.For<INutritionRepository>();
        nutrition.ListFoodsByNormalizedNamesAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns([roti]);
        nutrition.ListAliasesForNamesAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>()).Returns([]);

        var (exact, candidates) = await FoodCatalogueMatcher.MatchAsync(nutrition, "Roti", null, CancellationToken.None);

        exact.Should().Be(roti);
        candidates.Should().ContainSingle().Which.Name.Should().Be("Roti");
        await nutrition.Received().ListFoodsByNormalizedNamesAsync(Arg.Is<IReadOnlyList<string>>(names => names.Single() == "roti"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MatchAsync_resolves_alias_to_canonical_food()
    {
        var foodId = Guid.Parse("A1000001-0000-4000-8000-000000000001");
        var roti = FoodCatalogueItem.Create(foodId, "Roti", "Grain", "Whole Wheat", "piece", 40, 297, 11, 51, 4.5m);
        var alias = FoodAlias.Create(Guid.NewGuid(), foodId, "Chapati");
        var nutrition = Substitute.For<INutritionRepository>();
        nutrition.ListFoodsByNormalizedNamesAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>()).Returns([]);
        nutrition.ListAliasesForNamesAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>()).Returns([alias]);
        nutrition.GetFoodAsync(foodId, Arg.Any<CancellationToken>()).Returns(roti);

        var (exact, candidates) = await FoodCatalogueMatcher.MatchAsync(nutrition, "Chapati", null, CancellationToken.None);

        exact.Should().Be(roti);
        candidates.Should().ContainSingle().Which.Name.Should().Be("Roti");
    }

    [Fact]
    public void ScaleMacros_from_per_100g()
    {
        var macros = NutritionMath.ScaleMacros(297, 11, 51, 4.5m, 80, 100);
        macros.Calories.Should().Be(237.6m);
        macros.Protein.Should().Be(8.8m);
    }
}
