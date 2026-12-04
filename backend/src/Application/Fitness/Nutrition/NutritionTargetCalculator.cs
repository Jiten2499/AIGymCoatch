using LifeFitAI.Application.Fitness.Ai;
using LifeFitAI.Domain.Fitness;

namespace LifeFitAI.Application.Fitness.Nutrition;

public sealed record SuggestedNutritionTargets(decimal DailyCalories, decimal ProteinGrams, decimal CarbGrams, decimal FatGrams, int WaterTargetMl, string Methodology);

public static class NutritionTargetCalculator
{
    /// <summary>
    /// Mifflin-St Jeor BMR × activity factor, then goal-adjusted calories and a balanced macro split.
    /// Assumptions are explicit: protein 1.6–2.0 g/kg by goal, fat 25% of calories, carbs fill the remainder.
    /// </summary>
    public static SuggestedNutritionTargets Suggest(
        decimal? weightKg,
        decimal? heightCm,
        int? ageYears,
        string? gender,
        ActivityLevel activity,
        FitnessGoalType? goal,
        decimal? lifestyleWaterLitres)
    {
        var bmr = AssessmentWorkoutBrief.EstimateBmr(weightKg, heightCm, ageYears, gender) ?? 1600m;
        var tdee = Math.Round(bmr * AssessmentWorkoutBrief.ActivityFactor(activity), 0, MidpointRounding.AwayFromZero);
        var calories = goal switch
        {
            FitnessGoalType.FatLoss => ClampCalories(tdee - 400),
            FitnessGoalType.MuscleGain => ClampCalories(tdee + 250),
            _ => ClampCalories(tdee),
        };

        var weight = weightKg is > 0 ? weightKg.Value : 70m;
        var proteinPerKg = goal switch
        {
            FitnessGoalType.MuscleGain => 2.0m,
            FitnessGoalType.FatLoss => 1.8m,
            _ => 1.6m,
        };
        var protein = NutritionMath.Round(weight * proteinPerKg);
        var fat = NutritionMath.Round(calories * 0.25m / 9m);
        var carbCalories = Math.Max(0, calories - (protein * 4m) - (fat * 9m));
        var carbs = NutritionMath.Round(carbCalories / 4m);
        var waterMl = lifestyleWaterLitres is > 0 and <= 8
            ? (int)Math.Round(lifestyleWaterLitres.Value * 1000m, MidpointRounding.AwayFromZero)
            : 3000;

        return new SuggestedNutritionTargets(calories, protein, carbs, fat, waterMl, "mifflin-st-jeor-v1");
    }

    private static decimal ClampCalories(decimal value) => Math.Clamp(Math.Round(value, 0, MidpointRounding.AwayFromZero), 1200m, 4500m);
}
