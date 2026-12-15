using LifeFitAI.Application.Fitness.ExerciseMedia;
using LifeFitAI.Application.Gym;
using LifeFitAI.Domain.Fitness;

namespace LifeFitAI.Application.Fitness;

public sealed record FitnessProfileResponse(Guid Id, UnitSystem UnitSystem, decimal? Height, decimal? Weight, FitnessLevel FitnessLevel, FitnessGoalType PrimaryGoal, ActivityLevel ActivityLevel, string? TrainingExperience, int PreferredWorkoutDays, int PreferredWorkoutDuration, string? PreferredTrainingLocation);

public sealed record GoalResponse(Guid Id, FitnessGoalType GoalType, decimal? TargetValue, decimal? CurrentValue, DateOnly StartDate, DateOnly? TargetDate, GoalStatus Status);

public sealed record ExerciseResponse(Guid Id, string Name, string? Description, string? Instructions, MuscleGroup MuscleGroup, string? Equipment, ExerciseType ExerciseType, WorkoutDifficulty Difficulty, bool IsSystem, ExerciseMediaSummary? Media = null);

public sealed record ExerciseOption(Guid Id, string Name, string ExerciseType);

public sealed record GenerationExercise(Guid Id, string Name, string ExerciseType, string MuscleGroup, string? Equipment, string Difficulty);

public sealed record CatalogMuscleTarget(string Role, string MuscleName);

public sealed record CatalogMuscleExercise(Guid Id, string Name, string MuscleGroup, string? Equipment, string Difficulty, string ExerciseType, IReadOnlyList<CatalogMuscleTarget> Targets);

public sealed record ProgramExerciseResponse(Guid Id, Guid ExerciseId, int Sequence, int? Sets, int? TargetReps, int? TargetDurationSeconds, decimal? TargetDistance, decimal? TargetWeight, int? RestSeconds, string? Notes, ExerciseMediaSummary? Media = null);

public sealed record ProgramDayResponse(Guid Id, int DayNumber, string Name, string? Description, bool RestDay, IReadOnlyList<ProgramExerciseResponse> Exercises);

public sealed record ProgramResponse(Guid Id, string Name, string? Description, FitnessGoalType GoalType, WorkoutDifficulty Difficulty, int DurationWeeks, int FrequencyPerWeek, ProgramStatus Status, bool IsOwnedByUser, IReadOnlyList<ProgramDayResponse> Days);

public sealed record SetResponse(Guid Id, int SetNumber, int? Reps, decimal? Weight, int? DurationSeconds, decimal? Distance, decimal? Rpe, bool Completed, decimal? EstimatedOneRepMax);

public sealed record SessionExerciseResponse(Guid Id, Guid ExerciseId, int Sequence, string? Notes, IReadOnlyList<SetResponse> Sets);

public sealed record SessionResponse(Guid Id, Guid? WorkoutProgramId, Guid? WorkoutProgramDayId, DateTime? StartedAt, DateTime? CompletedAt, SessionStatus Status, int? DurationSeconds, string? Notes, IReadOnlyList<SessionExerciseResponse> Exercises);

public sealed record MeasurementResponse(Guid Id, UnitSystem UnitSystem, DateOnly MeasurementDate, decimal? Weight, decimal? BodyFatPercentage, decimal? Chest, decimal? Waist, decimal? Hip, decimal? Arm, decimal? Thigh, string? Notes);

public sealed record PersonalRecordResponse(Guid ExerciseId, string ExerciseName, decimal? MaxWeight, int? MaxReps, int? MaxDurationSeconds, decimal? MaxDistance, decimal? EstimatedOneRepMax);

public sealed record NutritionProfileResponse(Guid Id, decimal DailyCalorieTarget, decimal ProteinTarget, decimal CarbTarget, decimal FatTarget, DietaryPreference DietaryPreference, int MealFrequency, int WaterTargetMl);

public sealed record NutritionLogResponse(Guid Id, DateOnly LogDate, MealType MealType, string FoodName, decimal Quantity, string Unit, decimal Calories, decimal Protein, decimal Carbohydrates, decimal Fat, NutritionLogSource Source, string? Notes);

public sealed record NutritionSummaryResponse(DateOnly Date, decimal Calories, decimal Protein, decimal Carbohydrates, decimal Fat, decimal CalorieTarget, decimal ProteinTarget, decimal CarbTarget, decimal FatTarget, decimal CaloriesRemaining, decimal CaloriesExceeded, decimal ProteinRemaining, decimal CarbRemaining, decimal FatRemaining, decimal ProgressPercent);

public sealed record NutritionInsightResponse(string Code, string Message);

public sealed record NutritionMealGroupResponse(MealType MealType, decimal LoggedCalories, decimal? PlannedCalories, int LoggedItemCount, bool HasPlan, IReadOnlyList<NutritionLogResponse> Logs);

public sealed record NutritionWaterSummaryResponse(int ConsumedMl, int TargetMl, int RemainingMl, IReadOnlyList<WaterLogResponse> Entries);

public sealed record WaterLogResponse(Guid Id, DateOnly LogDate, int AmountMillilitres, DateTime LoggedAt);

public sealed record NutritionHabitStatusResponse(Guid HabitId, string Code, string Name, string? Description, bool IsCompleted);

public sealed record NutritionDashboardResponse(
    DateOnly Date,
    NutritionSummaryResponse Summary,
    NutritionWaterSummaryResponse Water,
    IReadOnlyList<NutritionMealGroupResponse> Meals,
    IReadOnlyList<NutritionHabitStatusResponse> Habits,
    IReadOnlyList<NutritionInsightResponse> Insights,
    MealPlanSummaryResponse? ActivePlan);

public sealed record MealPlanSummaryResponse(Guid Id, string Name, decimal CalorieTarget, decimal ProteinTarget, decimal CarbTarget, decimal FatTarget, DateOnly StartDate, IReadOnlyList<PlannedMealResponse> Meals);

public sealed record PlannedMealResponse(Guid Id, MealType MealType, string MealName, string? ScheduledTime, int DisplayOrder, decimal Calories, decimal Protein, decimal Carbohydrates, decimal Fat, IReadOnlyList<PlannedMealItemResponse> Items);

public sealed record PlannedMealItemResponse(Guid Id, string FoodName, decimal Quantity, string Unit, decimal Calories, decimal Protein, decimal Carbohydrates, decimal Fat, string? SubstitutionGroup, int DisplayOrder);

public sealed record MealPlanShoppingItemResponse(Guid Id, string Name, string QuantityLabel, string? Category, bool IsPurchased, bool IsManual, int DisplayOrder);

public sealed record RecipeListItemResponse(Guid Id, string Name, string? Description, string? Category, string? Tags, int PreparationTimeMinutes, int CookingTimeMinutes, int Servings, decimal CaloriesPerServing, decimal ProteinPerServing, decimal CarbPerServing, decimal FatPerServing, bool IsFavorite);

public sealed record RecipeDetailResponse(Guid Id, string Name, string? Description, string? Category, string? Tags, int PreparationTimeMinutes, int CookingTimeMinutes, int Servings, decimal CaloriesPerServing, decimal ProteinPerServing, decimal CarbPerServing, decimal FatPerServing, string Instructions, bool IsFavorite, IReadOnlyList<RecipeIngredientResponse> Ingredients);

public sealed record RecipeIngredientResponse(Guid Id, string Name, decimal Quantity, string Unit, int DisplayOrder);

public sealed record NutritionProgressDayResponse(DateOnly Date, decimal Calories, decimal Protein, decimal Carbohydrates, decimal Fat, decimal CalorieTarget, int WaterMl, int WaterTargetMl, int LoggedMealCount, int PlannedMealCount);

public sealed record NutritionProgressResponse(DateOnly From, DateOnly To, IReadOnlyList<NutritionProgressDayResponse> Days, decimal AverageCalories, decimal AverageProtein, decimal AverageCarbs, decimal AverageFat);

public sealed record FoodCatalogueItemResponse(
    Guid Id,
    string Name,
    string Category,
    string? Preparation,
    string DefaultUnit,
    decimal DefaultServingGrams,
    decimal CaloriesPer100g,
    decimal ProteinPer100g,
    decimal CarbohydratesPer100g,
    decimal FatPer100g);

public sealed record FoodSearchPageResponse(bool Available, string Reason, IReadOnlyList<FoodCatalogueItemResponse> Items, int Page, int PageSize, int TotalCount);

public sealed record FoodScanClarificationResponse(string Question, int? RelatedFoodIndex);

public sealed record FoodScanCandidateResponse(
    string DetectedName,
    string? Preparation,
    string? FoodCategory,
    decimal EstimatedQuantity,
    string Unit,
    decimal? EstimatedWeightGrams,
    string ConfidenceLevel,
    bool RequiresConfirmation,
    string? Notes,
    string MatchStatus,
    Guid? MatchedFoodId,
    string? MatchedFoodName,
    IReadOnlyList<FoodCatalogueItemResponse> Candidates,
    decimal? Calories,
    decimal? Protein,
    decimal? Carbohydrates,
    decimal? Fat,
    bool NutritionFromCatalogue);

public sealed record FoodScanAnalyzeResponse(
    string AnalysisStatus,
    IReadOnlyList<FoodScanCandidateResponse> DetectedFoods,
    bool ClarificationRequired,
    IReadOnlyList<FoodScanClarificationResponse> ClarificationQuestions,
    IReadOnlyList<string> GeneralNotes,
    decimal? TotalCalories,
    decimal? TotalProtein,
    decimal? TotalCarbohydrates,
    decimal? TotalFat);

public sealed record FoodScanConfirmItemRequest(
    string FoodName,
    Guid? FoodId,
    decimal Quantity,
    string Unit,
    decimal? WeightGrams,
    decimal Calories,
    decimal Protein,
    decimal Carbohydrates,
    decimal Fat,
    string? Notes);

public sealed record FoodScanConfirmRequest(DateOnly LogDate, MealType MealType, string? ClientRequestId, IReadOnlyList<FoodScanConfirmItemRequest> Items);

public sealed record SuggestedTargetsResponse(decimal DailyCalories, decimal ProteinGrams, decimal CarbGrams, decimal FatGrams, int WaterTargetMl, string Methodology);

public sealed record NutritionGoalsAssessmentResponse(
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
    IReadOnlyList<string> SafetyFlags);

public sealed record NutritionGoalsExplanationResponse(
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

public sealed record NutritionGoalsMealShareResponse(int MealIndex, string Label, decimal CalorieSharePercent);

public sealed record NutritionGoalsCalculationResponse(
    bool Succeeded,
    bool CanUseAutomatic,
    bool BlocksAggressiveGoals,
    IReadOnlyList<string> MissingFields,
    IReadOnlyList<string> Warnings,
    string AlgorithmVersion,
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
    NutritionGoalsExplanationResponse? Explanation,
    string? FailureCode,
    string? FailureMessage,
    IReadOnlyList<string>? Assumptions = null,
    IReadOnlyList<NutritionGoalsMealShareResponse>? MealDistribution = null,
    string? Confidence = null,
    string? SuitabilityStatus = null,
    bool RequiresProfessionalReview = false,
    string? PromptVersion = null,
    string? AiProvider = null,
    string? AiModel = null,
    string? AssessmentSnapshotJson = null,
    string? RawRecommendationJson = null,
    string? ValidatedRecommendationJson = null,
    string? ValidationStatus = null,
    DateTime? GeneratedAt = null);

public sealed record NutritionGoalsResponse(
    NutritionGoalsAssessmentResponse Assessment,
    NutritionProfileResponse Profile,
    NutritionCalculationMode CalculationMode,
    NutritionGoalKind? NutritionGoal,
    NutritionGoalPace? GoalPace,
    decimal? Bmr,
    decimal? Tdee,
    decimal? CalorieAdjustment,
    decimal? RecommendedCalories,
    decimal? RecommendedProteinGrams,
    decimal? RecommendedCarbGrams,
    decimal? RecommendedFatGrams,
    int? RecommendedWaterMl,
    string? CalculationAlgorithmVersion,
    NutritionGoalsExplanationResponse? Explanation,
    IReadOnlyList<string> ManualOverrideFields,
    DateTime? CalculatedAt,
    bool NeedsRecalculation,
    IReadOnlyList<NutritionGoalPace> AllowedPaces);

public sealed record ChallengeResponse(Guid Id, string Name, string? Description, ChallengeType ChallengeType, DateOnly StartDate, DateOnly EndDate, decimal TargetValue, ChallengeStatus Status, bool IsSystem, decimal? CurrentValue, DateTime? CompletedAt);

public sealed record NotificationResponse(Guid Id, NotificationType Type, string Title, string Message, bool IsRead, DateTime CreatedAt, string? ReferenceType = null, Guid? ReferenceId = null);

public sealed record NotificationSummaryResponse(int UnreadCount, DateTime? LatestActivityAt, DateTime ServerTimeUtc);

public sealed record NotificationSyncResponse(IReadOnlyList<NotificationResponse> Items, int UnreadCount, DateTime ServerTimeUtc);

public sealed record DashboardResponse(GoalResponse? CurrentGoal, MeasurementResponse? LatestMeasurement, int WeeklyWorkouts, int MonthlyWorkouts, int StreakDays, IReadOnlyList<SessionResponse> RecentWorkouts, NutritionSummaryResponse NutritionToday, ChallengeResponse? ActiveChallenge, string? MembershipStatus);

public sealed record AiChatResponse(Guid ConversationId, string Message, int InputTokens, int OutputTokens);

public sealed record ConversationSummary(Guid Id, string Title, DateTime UpdatedAt);

public sealed record ConversationMessageResponse(string Role, string Content, DateTime CreatedAt);

public sealed record ConversationDetailResponse(Guid Id, string Title, IReadOnlyList<ConversationMessageResponse> Messages);

public static class FitnessMaps
{
    public static FitnessProfileResponse ToResponse(FitnessProfile profile) =>
        new(profile.Id, profile.UnitSystem, profile.Height, profile.Weight, profile.FitnessLevel, profile.PrimaryGoal, profile.ActivityLevel, profile.TrainingExperience, profile.PreferredWorkoutDays, profile.PreferredWorkoutDuration, profile.PreferredTrainingLocation);

    public static GoalResponse ToResponse(FitnessGoal goal) =>
        new(goal.Id, goal.GoalType, goal.TargetValue, goal.CurrentValue, goal.StartDate, goal.TargetDate, goal.Status);

    public static ExerciseResponse ToResponse(Exercise exercise, ExerciseMediaSummary? media = null) =>
        new(exercise.Id, exercise.Name, exercise.Description, exercise.Instructions, exercise.MuscleGroup, exercise.Equipment, exercise.ExerciseType, exercise.Difficulty, exercise.IsSystem, media);

    public static MeasurementResponse ToResponse(BodyMeasurement row) =>
        new(row.Id, row.UnitSystem, row.MeasurementDate, row.Weight, row.BodyFatPercentage, row.Chest, row.Waist, row.Hip, row.Arm, row.Thigh, row.Notes);

    public static SetResponse ToResponse(WorkoutSet set) =>
        new(set.Id, set.SetNumber, set.Reps, set.Weight, set.DurationSeconds, set.Distance, set.Rpe, set.Completed, PersonalRecords.EpleyOneRepMax(set.Weight, set.Reps));
}
