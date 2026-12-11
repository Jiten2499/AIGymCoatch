using LifeFitAI.Domain.Fitness;

namespace LifeFitAI.Application.Fitness.Nutrition;

public sealed record SuggestedNutritionTargets(decimal DailyCalories, decimal ProteinGrams, decimal CarbGrams, decimal FatGrams, int WaterTargetMl, string Methodology);

/// <summary>
/// Legacy suggest facade. Deterministic Mifflin formulas are no longer a source of user-facing targets.
/// Callers must use <see cref="IAINutritionRecommendationService"/> through the nutrition goals/suggest APIs.
/// </summary>
public static class NutritionTargetCalculator
{
    public static SuggestedNutritionTargets Suggest(
        decimal? weightKg,
        decimal? heightCm,
        int? ageYears,
        string? gender,
        ActivityLevel activity,
        FitnessGoalType? goal,
        decimal? lifestyleWaterLitres)
    {
        _ = (weightKg, heightCm, ageYears, gender, activity, goal);
        var waterMl = lifestyleWaterLitres is > 0 and <= 8
            ? (int)Math.Round(lifestyleWaterLitres.Value * 1000m, MidpointRounding.AwayFromZero)
            : 3000;
        return new SuggestedNutritionTargets(0, 0, 0, 0, waterMl, NutritionCalculationPolicy.AlgorithmVersion);
    }
}
