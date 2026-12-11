using FluentAssertions;
using LifeFitAI.Application.Fitness.Nutrition;
using LifeFitAI.Domain.Fitness;

namespace LifeFitAI.Application.Tests.Fitness;

public sealed class NutritionMathTests
{
    [Fact]
    public void Scale_UsesPerBasisRatio()
    {
        NutritionMath.Scale(20, 60, 100).Should().Be(12m);
        var macros = NutritionMath.ScaleMacros(100, 20, 50, 10, 60, 100);
        macros.Calories.Should().Be(60m);
        macros.Protein.Should().Be(12m);
    }

    [Fact]
    public void Remaining_DoesNotGoNegative()
    {
        NutritionMath.RemainingOrZero(2000, 2200).Should().Be(0);
        NutritionMath.ExcessOrZero(2000, 2200).Should().Be(200);
        NutritionMath.ProgressPercent(2000, 1000).Should().Be(50);
    }

    [Fact]
    public void TargetCalculator_NoLongerUsesDeterministicMifflinTargets()
    {
        var suggested = NutritionTargetCalculator.Suggest(80, 175, 30, "male", ActivityLevel.Moderate, FitnessGoalType.MuscleGain, 3m);
        suggested.DailyCalories.Should().Be(0);
        suggested.ProteinGrams.Should().Be(0);
        suggested.WaterTargetMl.Should().Be(3000);
        suggested.Methodology.Should().Be("ai-nutrition-goals-v1");
        suggested.Methodology.Should().NotContain("mifflin");
    }
}
