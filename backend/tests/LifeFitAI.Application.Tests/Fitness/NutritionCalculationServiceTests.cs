using FluentAssertions;
using LifeFitAI.Application.Fitness.Nutrition;
using LifeFitAI.Domain.Fitness;

namespace LifeFitAI.Application.Tests.Fitness;

public sealed class NutritionCalculationServiceTests
{
    private readonly NutritionCalculationService _sut = new();
    private readonly DateOnly _today = new(2026, 12, 9);

    [Fact]
    public void Summarize_MissingGender_DoesNotInventMetabolicSex()
    {
        var assessment = EligibleAssessment(gender: "PreferNotToSay");
        var summary = _sut.SummarizeAssessment(assessment, _today);

        summary.CanCalculateAutomatic.Should().BeFalse();
        summary.MissingFields.Should().Contain("metabolicSex");
    }

    [Fact]
    public void Summarize_UnsupportedAge_BlocksAggressiveGoals()
    {
        var assessment = EligibleAssessment(dateOfBirth: new DateOnly(2010, 1, 1));
        var summary = _sut.SummarizeAssessment(assessment, _today);

        summary.BlocksAggressiveGoals.Should().BeTrue();
        summary.SafetyFlags.Should().Contain("unsupportedAge");
        summary.CanCalculateAutomatic.Should().BeFalse();
    }

    [Fact]
    public void Summarize_StructuredPregnancyFlag_BlocksAggressiveGoals()
    {
        var assessment = EligibleAssessment(healthJson: """{"isPregnant":true}""");
        var summary = _sut.SummarizeAssessment(assessment, _today);

        summary.BlocksAggressiveGoals.Should().BeTrue();
        summary.SafetyFlags.Should().Contain("pregnancy");
    }

    [Fact]
    public void Summarize_PregnancyNote_BlocksAggressiveGoals()
    {
        var assessment = EligibleAssessment(healthJson: """{"doctorRestrictions":"Currently pregnant"}""");
        var summary = _sut.SummarizeAssessment(assessment, _today);

        summary.SafetyFlags.Should().Contain("pregnancy");
    }

    [Fact]
    public void Macros_ReconcileWithinTolerance()
    {
        NutritionCalculationService.MacrosReconcile(1865, 120, 200, 65).Should().BeTrue();
        NutritionCalculationService.MacrosReconcile(2000, 200, 200, 100).Should().BeFalse();
    }

    [Fact]
    public void CarbohydrateRemainder_RejectsInfeasibleMacros()
    {
        NutritionMath.CarbohydrateFromRemainder(1000, 200, 80).Should().BeNull();
        NutritionMath.CarbohydrateFromRemainder(2000, 120, 65).Should().Be(233.75m);
    }

    [Fact]
    public void AlgorithmVersion_IsAiNutritionGoals()
    {
        NutritionCalculationPolicy.AlgorithmVersion.Should().Be("ai-nutrition-goals-v1");
        NutritionCalculationPolicy.AlgorithmVersion.Should().NotContain("mifflin");
    }

    private static FitnessAssessment EligibleAssessment(
        string gender = "Male",
        DateOnly? dateOfBirth = null,
        string? healthJson = null)
    {
        var assessment = FitnessAssessment.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        assessment.ApplyDraft(
            dateOfBirth ?? new DateOnly(1998, 1, 1),
            gender,
            165,
            70,
            65,
            null,
            null,
            null,
            UnitSystem.Metric,
            "WeightLoss",
            null,
            null,
            null,
            FitnessLevel.Intermediate,
            null,
            null,
            healthJson,
            null,
            null,
            """{"activityLevel":"Moderate"}""",
            null,
            8,
            100,
            true,
            true);
        return assessment;
    }
}
