using LifeFitAI.Domain.Fitness;

namespace LifeFitAI.Application.Fitness.Nutrition;

public sealed record NutritionCalculationExplanation(
    decimal? Bmr,
    decimal? Tdee,
    decimal ActivityMultiplier,
    decimal CalorieAdjustment,
    decimal DailyCalorieTarget,
    decimal ProteinGrams,
    decimal CarbohydrateGrams,
    decimal FatGrams,
    int WaterTargetMl,
    decimal ProteinCalories,
    decimal CarbohydrateCalories,
    decimal FatCalories,
    string ProteinBasis,
    string FatBasis,
    string CarbohydrateBasis,
    string WaterBasis,
    string BmrLabel = "Estimated resting energy expenditure",
    string TdeeLabel = "Activity-adjusted maintenance calories",
    string AdjustmentLabel = "Goal-based calorie adjustment",
    string CalorieLabel = "Recommended calorie intake",
    string ProteinLabel = "Protein calculation",
    string FatLabel = "Fat allocation",
    string CarbohydrateLabel = "Carbohydrate remainder",
    string WaterLabel = "Hydration estimate");

public sealed record NutritionAssessmentSummary(
    bool AssessmentExists,
    bool IsCompleted,
    int? AgeYears,
    string? Gender,
    decimal? HeightCm,
    decimal? WeightKg,
    decimal? TargetWeightKg,
    ActivityLevel? ActivityLevel,
    string? PrimaryGoal,
    DietaryPreference? DietaryPreference,
    int? MealsPerDay,
    IReadOnlyList<string> MissingFields,
    bool CanCalculateAutomatic,
    bool BlocksAggressiveGoals,
    string AssessmentFingerprint,
    IReadOnlyList<string> SafetyFlags);
