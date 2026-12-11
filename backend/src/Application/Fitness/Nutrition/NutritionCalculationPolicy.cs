using LifeFitAI.Domain.Fitness;

namespace LifeFitAI.Application.Fitness.Nutrition;

/// <summary>
/// Safety and validation policy for AI nutrition recommendations (ai-nutrition-goals-v1).
/// Deterministic Mifflin formulas are not used as a source of user-facing targets.
/// Validation ranges: age 18–65 for automatic AI goals; water 1500–4500 ml; macro energy ±15 kcal;
/// calorie floor/ceiling ratios relative to AI TDEE for override bounds.
/// </summary>
public static class NutritionCalculationPolicy
{
    public const string AlgorithmVersion = "ai-nutrition-goals-v1";
    public const string PromptVersion = "nutrition-goals-ai-v1";
    public const int MinSupportedAge = 18;
    public const int MaxSupportedAge = 65;
    public const int MinWaterMl = 1500;
    public const int MaxWaterMl = 4500;
    public const int AbsoluteMinWaterMl = 500;
    public const int AbsoluteMaxWaterMl = 8000;
    public const decimal MacroEnergyToleranceKcal = 15m;
    public const decimal MinCalorieAbsolute = 800m;
    public const decimal MaxCalorieAbsolute = 6000m;
    public const decimal MinCalorieFloorRatio = 0.70m;
    public const decimal MaxCalorieCeilingRatio = 1.20m;
    public const decimal MaxAggressiveDeficitFraction = 0.20m;
    public const decimal MaxAggressiveSurplusFraction = 0.15m;

    public static NutritionGoalPace DefaultPace(NutritionGoalKind goal) => goal switch
    {
        NutritionGoalKind.LoseFat => NutritionGoalPace.Gentle,
        NutritionGoalKind.BuildMuscle => NutritionGoalPace.Gradual,
        _ => NutritionGoalPace.Maintain,
    };

    public static IReadOnlyList<NutritionGoalPace> AllowedPaces(NutritionGoalKind goal) => goal switch
    {
        NutritionGoalKind.LoseFat => [NutritionGoalPace.Gentle, NutritionGoalPace.Moderate],
        NutritionGoalKind.BuildMuscle => [NutritionGoalPace.Gradual, NutritionGoalPace.Moderate],
        _ => [NutritionGoalPace.Maintain],
    };

    public static NutritionGoalKind MapAssessmentGoal(string? primaryGoal) =>
        primaryGoal?.Trim() switch
        {
            "WeightLoss" or "FatLoss" => NutritionGoalKind.LoseFat,
            "MuscleGain" or "MuscleDevelopment" => NutritionGoalKind.BuildMuscle,
            "WeightMaintenance" => NutritionGoalKind.MaintainWeight,
            _ => NutritionGoalKind.MaintainWeight,
        };

    public static bool HasRecognizedMetabolicSex(string? gender)
    {
        var value = gender?.Trim().ToLowerInvariant();
        return value is "male" or "female";
    }
}
