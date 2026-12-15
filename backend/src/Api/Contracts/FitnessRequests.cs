using LifeFitAI.Application.Fitness;
using LifeFitAI.Domain.Fitness;

namespace LifeFitAI.Api.Contracts;

public sealed record SaveFitnessProfileRequest(UnitSystem UnitSystem, decimal? Height, decimal? Weight, FitnessLevel FitnessLevel, FitnessGoalType PrimaryGoal, ActivityLevel ActivityLevel, string? TrainingExperience, int PreferredWorkoutDays, int PreferredWorkoutDuration, string? PreferredTrainingLocation);

public sealed record CreateGoalRequest(FitnessGoalType GoalType, decimal? TargetValue, decimal? CurrentValue, DateOnly StartDate, DateOnly? TargetDate);

public sealed record UpdateGoalRequest(decimal? TargetValue, decimal? CurrentValue, DateOnly? TargetDate);

public sealed record CreateExerciseRequest(string Name, string? Description, string? Instructions, MuscleGroup MuscleGroup, string? Equipment, ExerciseType ExerciseType, WorkoutDifficulty Difficulty);

public sealed record UpdateExerciseRequest(string Name, string? Description, string? Instructions, MuscleGroup MuscleGroup, string? Equipment, ExerciseType ExerciseType, WorkoutDifficulty Difficulty);

public sealed record CreateProgramRequest(string Name, string? Description, FitnessGoalType GoalType, WorkoutDifficulty Difficulty, int DurationWeeks, int FrequencyPerWeek, IReadOnlyList<ProgramDayRequest> Days);

public sealed record ProgramDayRequest(int DayNumber, string Name, string? Description, bool RestDay, IReadOnlyList<ProgramExerciseRequest> Exercises);

public sealed record ProgramExerciseRequest(Guid ExerciseId, int? Sets, int? TargetReps, int? TargetDurationSeconds, decimal? TargetDistance, decimal? TargetWeight, int? RestSeconds, string? Notes);

public sealed record CreateSessionRequest(Guid? ProgramId, Guid? DayId, string? Notes);

public sealed record AddSessionExerciseRequest(Guid ExerciseId, string? Notes);

public sealed record AddSetRequest(int? Reps, decimal? Weight, int? DurationSeconds, decimal? Distance, decimal? Rpe, bool Completed);

public sealed record RecordMeasurementRequest(UnitSystem UnitSystem, DateOnly MeasurementDate, decimal? Weight, decimal? BodyFatPercentage, decimal? Chest, decimal? Waist, decimal? Hip, decimal? Arm, decimal? Thigh, string? Notes);

public sealed record RecordBodyScanRequest(DateOnly ScanDate, BodyScanSource Source, string StorageReference);

public sealed record SaveNutritionProfileRequest(decimal DailyCalorieTarget, decimal ProteinTarget, decimal CarbTarget, decimal FatTarget, DietaryPreference DietaryPreference, int MealFrequency, int? WaterTargetMl = null);

public sealed record CalculateNutritionGoalsRequest(NutritionGoalKind Goal, NutritionGoalPace Pace, decimal? CalorieOverride = null);

public sealed record SaveNutritionGoalsRequest(
    NutritionCalculationMode CalculationMode,
    NutritionGoalKind? NutritionGoal,
    NutritionGoalPace? GoalPace,
    decimal DailyCalorieTarget,
    decimal ProteinTarget,
    decimal CarbTarget,
    decimal FatTarget,
    int WaterTargetMl,
    int MealFrequency,
    DietaryPreference DietaryPreference,
    IReadOnlyList<string>? ManualOverrideFields = null,
    decimal? Bmr = null,
    decimal? Tdee = null,
    decimal? CalorieAdjustment = null,
    decimal? RecommendedCalories = null,
    string? CalculationAlgorithmVersion = null,
    NutritionGoalsExplanationResponse? Explanation = null,
    string? AssessmentFingerprint = null,
    decimal? RecommendedProteinGrams = null,
    decimal? RecommendedCarbGrams = null,
    decimal? RecommendedFatGrams = null,
    int? RecommendedWaterMl = null,
    string? AiProvider = null,
    string? AiModel = null,
    string? AiPromptVersion = null,
    string? AiAssessmentSnapshotJson = null,
    string? AiRawRecommendationJson = null,
    string? AiValidatedRecommendationJson = null,
    string? AiValidationStatus = null,
    DateTime? AiGeneratedAt = null);

public sealed record CreateNutritionLogRequest(DateOnly LogDate, MealType MealType, string FoodName, decimal Quantity, string Unit, decimal Calories, decimal Protein, decimal Carbohydrates, decimal Fat, NutritionLogSource? Source = null, string? Notes = null, string? ClientRequestId = null);

public sealed record UpdateNutritionLogRequest(MealType MealType, string FoodName, decimal Quantity, string Unit, decimal Calories, decimal Protein, decimal Carbohydrates, decimal Fat, string? Notes = null);

public sealed record ReplacePlannedMealItemRequest(string FoodName, decimal Quantity, string Unit, decimal Calories, decimal Protein, decimal Carbohydrates, decimal Fat);

public sealed record LogPlannedMealRequest(DateOnly LogDate, string? ClientRequestId = null);

public sealed record AddShoppingItemRequest(string Name, string QuantityLabel, string? Category = null);

public sealed record SetShoppingPurchasedRequest(bool IsPurchased);

public sealed record CreateWaterLogRequest(DateOnly LogDate, int AmountMillilitres);

public sealed record SetHabitRequest(DateOnly LogDate, bool IsCompleted);

public sealed record ToggleFavoriteRequest(bool IsFavorite);

public sealed record LogRecipeRequest(DateOnly LogDate, MealType MealType, decimal Servings = 1, string? ClientRequestId = null);

public sealed record CreateChallengeRequest(string Name, string? Description, ChallengeType ChallengeType, DateOnly StartDate, DateOnly EndDate, decimal TargetValue);

public sealed record RecordChallengeProgressRequest(decimal Value);

public sealed record CoachChatRequest(string Message, Guid? ConversationId);

public sealed record GenerateWorkoutRequest(string? Notes, int? PlanDays);

public sealed record MuscleWorkoutRequest(IReadOnlyList<string>? TargetMuscleGroupIds, string? FitnessGoal, string? ExperienceLevel, int? DurationMinutes, IReadOnlyList<string>? Equipment);

public sealed record NutritionAdviceRequest(string? Question);

public sealed record GenerateWorkoutReviewRequest(bool? Regenerate);
