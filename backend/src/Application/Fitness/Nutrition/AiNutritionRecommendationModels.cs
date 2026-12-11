using LifeFitAI.Domain.Fitness;

namespace LifeFitAI.Application.Fitness.Nutrition;

public sealed record AiNutritionRecommendationRequest(
    Guid UserId,
    Guid TenantId,
    NutritionAssessmentSummary Assessment,
    NutritionGoalKind Goal,
    NutritionGoalPace Pace,
    decimal? CalorieOverride,
    string? HealthJson,
    int? LifestyleWaterMl,
    DateTime UtcNow);

public sealed record AiNutritionMealShare(int MealIndex, string Label, decimal CalorieSharePercent);

public sealed record AiNutritionRecommendationPayload(
    decimal BmrKcal,
    decimal TdeeKcal,
    decimal RecommendedCaloriesKcal,
    decimal CalorieAdjustmentKcal,
    decimal ProteinGrams,
    decimal CarbohydrateGrams,
    decimal FatGrams,
    int WaterTargetMl,
    decimal? MinCaloriesKcal,
    decimal? MaxCaloriesKcal,
    IReadOnlyList<AiNutritionMealShare>? MealDistribution,
    AiNutritionExplanationPayload? Explanation,
    IReadOnlyList<string>? Assumptions,
    IReadOnlyList<string>? Warnings,
    string? Confidence,
    string? SuitabilityStatus,
    bool RequiresProfessionalReview,
    string? RejectionCode,
    string? RejectionMessage);

public sealed record AiNutritionExplanationPayload(
    string? Summary,
    string? BmrBasis,
    string? TdeeBasis,
    string? AdjustmentBasis,
    string? ProteinBasis,
    string? FatBasis,
    string? CarbohydrateBasis,
    string? WaterBasis);

public sealed record AiNutritionRecommendationResult(
    bool Succeeded,
    bool CanUseAutomatic,
    bool BlocksAggressiveGoals,
    IReadOnlyList<string> MissingFields,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Assumptions,
    string AlgorithmVersion,
    string PromptVersion,
    string? Provider,
    string? Model,
    decimal? Bmr,
    decimal? Tdee,
    decimal CalorieAdjustment,
    decimal? RecommendedCalories,
    decimal? MinCalories,
    decimal? MaxCalories,
    decimal? DailyCalorieTarget,
    decimal? ProteinGrams,
    decimal? CarbohydrateGrams,
    decimal? FatGrams,
    int? WaterTargetMl,
    IReadOnlyList<AiNutritionMealShare> MealDistribution,
    NutritionCalculationExplanation? Explanation,
    string? Confidence,
    string? SuitabilityStatus,
    bool RequiresProfessionalReview,
    string? AssessmentSnapshotJson,
    string? RawRecommendationJson,
    string? ValidatedRecommendationJson,
    string? ValidationStatus,
    DateTime? GeneratedAt,
    string? FailureCode,
    string? FailureMessage);
