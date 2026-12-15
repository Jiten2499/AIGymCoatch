using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.SharedKernel.Results;

namespace LifeFitAI.Application.Fitness;

public static class FitnessErrors
{
    public static readonly Error NotFound = new("fitness.not_found", "The requested fitness record was not found.");
    public static readonly Error InvalidState = new("fitness.invalid_state", "The fitness record cannot change to that state.");
    public static readonly Error InvalidReference = new("fitness.invalid_state", "Store an object-storage key, not a web address.");
    public static readonly Error MediaInvalid = new("fitness.media_invalid", "The exercise media file is not valid.");
    public static readonly Error MediaNotPublished = new("fitness.media_not_published", "The exercise media is not published.");
    public static readonly Error MediaTooLarge = new("fitness.media_too_large", "The exercise media file exceeds the allowed size.");
}

public static class NutritionErrors
{
    public static readonly Error AssessmentIncomplete = new("nutrition.assessment_incomplete", "Assessment details required for automatic calculation are missing.");
    public static readonly Error ManualRequired = new("nutrition.manual_required", "Automatic fat-loss or muscle-gain targets are not available for this assessment. Use maintain or manual targets with professional guidance.");
    public static readonly Error InvalidPace = new("nutrition.invalid_pace", "The selected goal pace is not allowed for this goal.");
    public static readonly Error CalorieOutOfRange = new("nutrition.calorie_out_of_range", "Calorie override is outside the permitted policy range.");
    public static readonly Error MacrosInfeasible = new("nutrition.macros_infeasible", "Protein and fat targets do not fit inside the calorie target.");
    public static readonly Error MacrosInconsistent = new("nutrition.macros_inconsistent", "Macro energy does not reconcile with the calorie target.");
    public static readonly Error CalculationFailed = new("nutrition.calculation_failed", "Nutrition targets could not be calculated from the assessment.");
}

public static class AiErrors
{
    public static readonly Error Unavailable = new("ai.unavailable", "The AI service is not available.");
    public static readonly Error Quota = new("ai.quota", "The AI usage limit for this workspace has been reached.");
    public static readonly Error WorkoutPlanMonthlyLimit = new("ai.workout_plan_monthly_limit", "In a business workspace you can generate one AI workout plan per calendar month.");
    public static readonly Error Safety = new("ai.safety", AiSafetyPolicy.Refusal);
    public static readonly Error InvalidOutput = new("ai.invalid_output", "The AI response could not be applied.");
    public static readonly Error PlanLength = new("ai.plan_length", "Choose a workout plan of 7, 10, 15, or 30 days.");
    public static readonly Error AssessmentRequired = new("ai.assessment_required", "Complete your workout assessment before generating a workout plan.");
    public static readonly Error MedicalClearance = new("ai.medical_clearance", "A clinician should clear exercise before a plan is generated from these restrictions.");
    public static readonly Error NoMatchingExercises = new("ai.no_matching_exercises", "No catalog exercises match the equipment in the assessment.");
    public static readonly Error NoMuscleExercises = new("ai.no_muscle_exercises", "No suitable exercises were found for the selected muscles and equipment.");
    public static readonly Error MuscleSelection = new("ai.muscle_selection", "Select at least one muscle group to continue.");
    public static readonly Error FrequencyMismatch = new("ai.invalid_output", "The workout plan did not match the weekly training frequency from the assessment.");
    public static readonly Error RestrictedExercise = new("ai.invalid_output", "The workout plan included an exercise the assessment says to avoid.");
    public static readonly Error NoProgression = new("ai.invalid_output", "The workout plan repeated the same sessions without weekly progression.");
    public static readonly Error VisionUnsupported = new("ai.vision_unsupported", "The configured AI model does not support food image analysis. Set Ai:VisionModel to a vision-capable model such as qwen/qwen3.8-27b.");
    public static readonly Error InvalidImage = new("ai.invalid_image", "The food image could not be processed. Use a clear JPEG or PNG photo under the size limit.");
}

public interface IAiLimits
{
    string Provider { get; }

    string Model { get; }

    string VisionModel { get; }

    int MaxTokens { get; }

    int MaxPromptCharacters { get; }

    int DailyRequestLimit { get; }

    int MonthlyRequestLimit { get; }

    int TenantDailyRequestLimit { get; }

    int TenantMonthlyRequestLimit { get; }

    decimal CostPerThousandTokens { get; }
}

public interface IAiProvider
{
    Task<AiCompletionResult> CompleteAsync(AiCompletionRequest request, CancellationToken cancellationToken);
}

public sealed record AiCompletionRequest(string Model, IReadOnlyList<AiPromptMessage> Messages, int MaxTokens, bool JsonObjectResponse = false);

public sealed record AiContentPart(string Type, string? Text = null, string? ImageUrl = null);

public sealed record AiPromptMessage(string Role, string Content, IReadOnlyList<AiContentPart>? Parts = null)
{
    public bool HasImages => Parts?.Any(part => string.Equals(part.Type, "image_url", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(part.ImageUrl)) == true;

    public static AiPromptMessage Text(string role, string content) => new(role, content);

    public static AiPromptMessage WithImage(string role, string text, string imageDataUrl) =>
        new(role, text, [new AiContentPart("text", Text: text), new AiContentPart("image_url", ImageUrl: imageDataUrl)]);
}

public sealed record AiCompletionResult(bool Succeeded, string? Content, int InputTokens, int OutputTokens, string FailureCode, string? Provider = null, string? Model = null);

public interface IAiSafetyService
{
    Result Screen(string? text);
}

public interface IAiQuotaService
{
    Task<Result> AllowAsync(Guid userId, Guid tenantId, CancellationToken cancellationToken);
}

public interface IAiContextBuilder
{
    Task<AiUserContext> BuildAsync(Guid userId, Guid tenantId, CancellationToken cancellationToken);
}

public sealed record AiUserContext(string Goal, string FitnessLevel, string ActivityLevel, string UnitSystem, int PreferredDays, int PreferredMinutes, IReadOnlyList<string> RecentWorkoutDates, decimal Calories, decimal CalorieTarget, decimal Protein, decimal ProteinTarget, string? ActiveChallenge, string? DietaryPreference = null, int? MealFrequency = null, decimal? ProteinRemaining = null, string? ActiveMealPlan = null);

public interface IFitnessRepository
{
    Task<FitnessProfile?> GetProfileAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken);

    Task AddProfileAsync(FitnessProfile profile, CancellationToken cancellationToken);

    Task<IReadOnlyList<FitnessGoal>> ListGoalsAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<FitnessGoal>> ListActiveGoalsAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken);

    Task<FitnessGoal?> GetGoalAsync(Guid tenantId, Guid userId, Guid id, CancellationToken cancellationToken);

    Task AddGoalAsync(FitnessGoal goal, CancellationToken cancellationToken);

    Task<PageResult<Exercise>> ListExercisesAsync(Guid tenantId, string? search, PageQuery page, CancellationToken cancellationToken);

    Task<Exercise?> GetExerciseAsync(Guid tenantId, Guid id, CancellationToken cancellationToken);

    Task AddExerciseAsync(Exercise exercise, CancellationToken cancellationToken);

    Task<IReadOnlyList<ExerciseOption>> ListExerciseOptionsAsync(Guid tenantId, CancellationToken cancellationToken);

    Task<IReadOnlyList<GenerationExercise>> ListGenerationExercisesAsync(Guid tenantId, CancellationToken cancellationToken);

    Task<IReadOnlyList<CatalogMuscleExercise>> ListCatalogMuscleExercisesAsync(Guid tenantId, CancellationToken cancellationToken);

    Task<PageResult<BodyMeasurement>> ListMeasurementsAsync(Guid tenantId, Guid userId, PageQuery page, CancellationToken cancellationToken);

    Task AddMeasurementAsync(BodyMeasurement measurement, CancellationToken cancellationToken);

    Task AddScanAsync(BodyScanRecord scan, CancellationToken cancellationToken);

    Task<FitnessAssessment?> GetAssessmentAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken);

    Task AddAssessmentAsync(FitnessAssessment assessment, CancellationToken cancellationToken);
}

public interface IWorkoutRepository
{
    Task<PageResult<ProgramResponse>> ListProgramsAsync(Guid tenantId, Guid userId, PageQuery page, CancellationToken cancellationToken);

    Task<ProgramResponse?> GetProgramAsync(Guid tenantId, Guid userId, Guid id, CancellationToken cancellationToken);

    Task<bool> ProgramVisibleAsync(Guid tenantId, Guid userId, Guid id, CancellationToken cancellationToken);

    Task AddProgramAsync(WorkoutProgram program, CancellationToken cancellationToken);

    Task<WorkoutProgram?> GetProgramEntityAsync(Guid tenantId, Guid userId, Guid id, CancellationToken cancellationToken);

    Task ReplaceProgramDaysAsync(Guid programId, DateTime utcNow, CancellationToken cancellationToken);

    Task SoftDeleteProgramAsync(Guid programId, DateTime utcNow, CancellationToken cancellationToken);

    Task AddDayAsync(WorkoutProgramDay day, CancellationToken cancellationToken);

    Task AddProgramExerciseAsync(WorkoutProgramExercise exercise, CancellationToken cancellationToken);

    Task<PageResult<SessionResponse>> ListSessionsAsync(Guid tenantId, Guid userId, SessionStatus? status, PageQuery page, CancellationToken cancellationToken);

    Task<SessionResponse?> GetSessionAsync(Guid tenantId, Guid userId, Guid id, CancellationToken cancellationToken);

    Task<WorkoutSession?> GetSessionEntityAsync(Guid tenantId, Guid userId, Guid id, CancellationToken cancellationToken);

    Task AddSessionAsync(WorkoutSession session, CancellationToken cancellationToken);

    Task<int> NextSessionSequenceAsync(Guid sessionId, CancellationToken cancellationToken);

    Task AddSessionExerciseAsync(WorkoutSessionExercise exercise, CancellationToken cancellationToken);

    Task<WorkoutSessionExercise?> GetOwnedSessionExerciseAsync(Guid tenantId, Guid userId, Guid sessionExerciseId, CancellationToken cancellationToken);

    Task<int> NextSetNumberAsync(Guid sessionExerciseId, CancellationToken cancellationToken);

    Task AddSetAsync(WorkoutSet set, CancellationToken cancellationToken);

    Task<IReadOnlyList<PersonalRecordResponse>> ListRecordsAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> RecentWorkoutLabelsAsync(Guid tenantId, Guid userId, int take, CancellationToken cancellationToken);

    Task<int> CompletedCountAsync(Guid tenantId, Guid userId, DateTime fromUtc, CancellationToken cancellationToken);

    Task<IReadOnlyList<DateOnly>> RecentCompletedDatesAsync(Guid tenantId, Guid userId, DateOnly from, CancellationToken cancellationToken);
}

public interface INutritionRepository
{
    Task<NutritionProfile?> GetProfileAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken);

    Task AddProfileAsync(NutritionProfile profile, CancellationToken cancellationToken);

    Task<NutritionGoalHistory?> GetGoalHistoryForDateAsync(Guid tenantId, Guid userId, DateOnly date, CancellationToken cancellationToken);

    Task<NutritionGoalHistory?> GetGoalHistoryExactAsync(Guid tenantId, Guid userId, DateOnly effectiveFrom, CancellationToken cancellationToken);

    Task AddGoalHistoryAsync(NutritionGoalHistory history, CancellationToken cancellationToken);

    Task<PageResult<NutritionLog>> ListLogsAsync(Guid tenantId, Guid userId, DateOnly? date, PageQuery page, CancellationToken cancellationToken);

    Task<NutritionLog?> GetLogAsync(Guid tenantId, Guid userId, Guid id, CancellationToken cancellationToken);

    Task<NutritionLog?> FindLogByClientRequestAsync(Guid tenantId, Guid userId, string clientRequestId, CancellationToken cancellationToken);

    Task AddLogAsync(NutritionLog log, CancellationToken cancellationToken);

    Task<NutritionSummaryResponse> SummarizeDayAsync(Guid tenantId, Guid userId, DateOnly date, CancellationToken cancellationToken);

    Task<IReadOnlyList<NutritionLog>> ListLogsForDateAsync(Guid tenantId, Guid userId, DateOnly date, CancellationToken cancellationToken);

    Task<MealPlan?> GetActiveMealPlanAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken);

    Task<MealPlan?> GetMealPlanAsync(Guid tenantId, Guid userId, Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<MealPlanTemplate>> ListTemplatesAsync(CancellationToken cancellationToken);

    Task<MealPlanTemplate?> GetTemplateAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<MealPlanTemplateMeal>> ListTemplateMealsAsync(Guid templateId, CancellationToken cancellationToken);

    Task<IReadOnlyList<MealPlanTemplateItem>> ListTemplateItemsAsync(IReadOnlyList<Guid> mealIds, CancellationToken cancellationToken);

    Task AddMealPlanAsync(MealPlan plan, CancellationToken cancellationToken);

    Task AddPlannedMealAsync(PlannedMeal meal, CancellationToken cancellationToken);

    Task AddPlannedMealItemAsync(PlannedMealItem item, CancellationToken cancellationToken);

    Task AddShoppingItemAsync(MealPlanShoppingItem item, CancellationToken cancellationToken);

    Task<IReadOnlyList<PlannedMeal>> ListPlannedMealsAsync(Guid planId, CancellationToken cancellationToken);

    Task<IReadOnlyList<PlannedMealItem>> ListPlannedItemsAsync(IReadOnlyList<Guid> mealIds, CancellationToken cancellationToken);

    Task<PlannedMealItem?> GetPlannedItemAsync(Guid tenantId, Guid userId, Guid itemId, CancellationToken cancellationToken);

    Task<IReadOnlyList<MealPlanShoppingItem>> ListShoppingItemsAsync(Guid planId, CancellationToken cancellationToken);

    Task<MealPlanShoppingItem?> GetShoppingItemAsync(Guid tenantId, Guid userId, Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<WaterLog>> ListWaterLogsAsync(Guid tenantId, Guid userId, DateOnly date, CancellationToken cancellationToken);

    Task AddWaterLogAsync(WaterLog log, CancellationToken cancellationToken);

    Task<WaterLog?> GetWaterLogAsync(Guid tenantId, Guid userId, Guid id, CancellationToken cancellationToken);

    Task<int> SumWaterAsync(Guid tenantId, Guid userId, DateOnly date, CancellationToken cancellationToken);

    Task<IReadOnlyList<NutritionHabit>> ListHabitsAsync(CancellationToken cancellationToken);

    Task<NutritionHabitLog?> GetHabitLogAsync(Guid tenantId, Guid userId, Guid habitId, DateOnly date, CancellationToken cancellationToken);

    Task AddHabitLogAsync(NutritionHabitLog log, CancellationToken cancellationToken);

    Task<IReadOnlyList<NutritionHabitLog>> ListHabitLogsAsync(Guid tenantId, Guid userId, DateOnly date, CancellationToken cancellationToken);

    Task<PageResult<Recipe>> ListRecipesAsync(string? search, string? tag, PageQuery page, CancellationToken cancellationToken);

    Task<Recipe?> GetRecipeAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<RecipeIngredient>> ListRecipeIngredientsAsync(Guid recipeId, CancellationToken cancellationToken);

    Task<bool> IsRecipeFavoriteAsync(Guid tenantId, Guid userId, Guid recipeId, CancellationToken cancellationToken);

    Task AddRecipeFavoriteAsync(RecipeFavorite favorite, CancellationToken cancellationToken);

    Task RemoveRecipeFavoriteAsync(Guid tenantId, Guid userId, Guid recipeId, CancellationToken cancellationToken);

    Task<IReadOnlyList<(DateOnly Date, decimal Calories, decimal Protein, decimal Carbs, decimal Fat, int MealCount)>> SummarizeRangeAsync(Guid tenantId, Guid userId, DateOnly from, DateOnly to, CancellationToken cancellationToken);

    Task<IReadOnlyList<(DateOnly Date, int Ml)>> WaterRangeAsync(Guid tenantId, Guid userId, DateOnly from, DateOnly to, CancellationToken cancellationToken);

    Task<PageResult<FoodCatalogueItem>> SearchFoodsAsync(string? term, PageQuery page, CancellationToken cancellationToken);

    Task<FoodCatalogueItem?> GetFoodAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<FoodCatalogueItem>> ListFoodsByNormalizedNamesAsync(IReadOnlyList<string> normalizedNames, CancellationToken cancellationToken);

    Task<IReadOnlyList<FoodAlias>> ListAliasesForNamesAsync(IReadOnlyList<string> normalizedAliases, CancellationToken cancellationToken);
}

public interface IAiRepository
{
    Task<AiConversation?> GetConversationAsync(Guid tenantId, Guid userId, Guid id, CancellationToken cancellationToken);

    Task<PageResult<AiConversation>> ListConversationsAsync(Guid tenantId, Guid userId, PageQuery page, CancellationToken cancellationToken);

    Task AddConversationAsync(AiConversation conversation, CancellationToken cancellationToken);

    Task<IReadOnlyList<AiMessage>> ListRecentMessagesAsync(Guid conversationId, int take, CancellationToken cancellationToken);

    Task<PageResult<AiMessage>> ListMessagesAsync(Guid conversationId, PageQuery page, CancellationToken cancellationToken);

    Task AddMessageAsync(AiMessage message, CancellationToken cancellationToken);

    Task AddUsageAsync(AiUsageRecord usage, CancellationToken cancellationToken);

    Task<int> CountUsageAsync(Guid tenantId, Guid userId, DateTime fromUtc, CancellationToken cancellationToken);

    Task<int> CountUsageAsync(Guid tenantId, Guid userId, AiRequestType type, DateTime fromUtc, CancellationToken cancellationToken);

    Task<int> CountTenantUsageAsync(Guid tenantId, DateTime fromUtc, CancellationToken cancellationToken);
}

public interface IChallengeRepository
{
    Task<PageResult<ChallengeResponse>> ListAsync(Guid tenantId, Guid userId, PageQuery page, CancellationToken cancellationToken);

    Task<Challenge?> GetVisibleAsync(Guid tenantId, Guid id, CancellationToken cancellationToken);

    Task AddAsync(Challenge challenge, CancellationToken cancellationToken);

    Task<ChallengeParticipant?> GetParticipantAsync(Guid challengeId, Guid userId, CancellationToken cancellationToken);

    Task AddParticipantAsync(ChallengeParticipant participant, CancellationToken cancellationToken);

    Task AddNotificationAsync(Notification notification, CancellationToken cancellationToken);

    Task<PageResult<Notification>> ListNotificationsAsync(Guid tenantId, Guid userId, PageQuery page, CancellationToken cancellationToken);

    Task<int> CountUnreadNotificationsAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken);

    Task<DateTime?> LatestNotificationActivityAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Notification>> SyncNotificationsAsync(Guid tenantId, Guid userId, DateTime sinceUtc, int take, CancellationToken cancellationToken);

    Task<Notification?> GetNotificationAsync(Guid tenantId, Guid userId, Guid id, CancellationToken cancellationToken);

    Task RecordWorkoutProgressAsync(Guid tenantId, Guid userId, bool firstWorkoutToday, DateTime utcNow, CancellationToken cancellationToken);

    Task<ChallengeResponse?> ActiveChallengeAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken);
}

public interface IMemberDashboardQuery
{
    Task<DashboardResponse> GetAsync(Guid tenantId, Guid userId, DateOnly today, CancellationToken cancellationToken);
}

internal static class Scope
{
    public static async Task<Result<(Guid UserId, Guid TenantId)>> Open(IOperationGuard guard, ICurrentActor actor, string permission, string feature, CancellationToken cancellationToken)
    {
        var gate = await guard.AllowAsync(permission, feature, cancellationToken).ConfigureAwait(false);
        if (gate.IsFailure || actor.UserId is not Guid userId || actor.TenantId is not Guid tenantId)
        {
            return Result.Failure<(Guid, Guid)>(gate.IsFailure ? gate.Error : IdentityErrors.InvalidCredentials);
        }

        return Result.Success((userId, tenantId));
    }
}
