using LifeFitAI.SharedKernel.Primitives;

namespace LifeFitAI.Domain.Fitness;

public sealed class NutritionProfile : BaseEntity
{
    private NutritionProfile()
    {
    }

    public Guid UserId { get; private set; }

    public Guid TenantId { get; private set; }

    public decimal DailyCalorieTarget { get; private set; }

    public decimal ProteinTarget { get; private set; }

    public decimal CarbTarget { get; private set; }

    public decimal FatTarget { get; private set; }

    public DietaryPreference DietaryPreference { get; private set; }

    public int MealFrequency { get; private set; }

    public int WaterTargetMl { get; private set; }

    public NutritionCalculationMode CalculationMode { get; private set; }

    public NutritionGoalKind? NutritionGoal { get; private set; }

    public NutritionGoalPace? GoalPace { get; private set; }

    public decimal? Bmr { get; private set; }

    public decimal? Tdee { get; private set; }

    public decimal? CalorieAdjustment { get; private set; }

    public decimal? RecommendedCalories { get; private set; }

    public decimal? RecommendedProteinGrams { get; private set; }

    public decimal? RecommendedCarbGrams { get; private set; }

    public decimal? RecommendedFatGrams { get; private set; }

    public int? RecommendedWaterMl { get; private set; }

    public string? CalculationAlgorithmVersion { get; private set; }

    public string? CalculationDetailsJson { get; private set; }

    public string? ManualOverrideFields { get; private set; }

    public DateTime? CalculatedAt { get; private set; }

    public string? AssessmentFingerprint { get; private set; }

    public string? AiProvider { get; private set; }

    public string? AiModel { get; private set; }

    public string? AiPromptVersion { get; private set; }

    public string? AiAssessmentSnapshotJson { get; private set; }

    public string? AiRawRecommendationJson { get; private set; }

    public string? AiValidatedRecommendationJson { get; private set; }

    public string? AiValidationStatus { get; private set; }

    public DateTime? AiGeneratedAt { get; private set; }

    public DateTime? AiSavedAt { get; private set; }

    public static NutritionProfile Create(Guid id, Guid userId, Guid tenantId) =>
        new()
        {
            Id = id,
            UserId = userId,
            TenantId = tenantId,
            DailyCalorieTarget = 2000,
            ProteinTarget = 120,
            CarbTarget = 200,
            FatTarget = 65,
            DietaryPreference = DietaryPreference.NonVegetarian,
            MealFrequency = 3,
            WaterTargetMl = 3000,
            CalculationMode = NutritionCalculationMode.Manual,
        };

    public void Update(decimal calories, decimal protein, decimal carbs, decimal fat, DietaryPreference preference, int meals, int? waterTargetMl = null)
    {
        DailyCalorieTarget = calories;
        ProteinTarget = protein;
        CarbTarget = carbs;
        FatTarget = fat;
        DietaryPreference = preference;
        MealFrequency = meals;
        if (waterTargetMl is int water)
        {
            WaterTargetMl = water;
        }
    }

    public void ApplyGoals(
        decimal calories,
        decimal protein,
        decimal carbs,
        decimal fat,
        DietaryPreference preference,
        int meals,
        int waterTargetMl,
        NutritionCalculationMode mode,
        NutritionGoalKind? goal,
        NutritionGoalPace? pace,
        decimal? bmr,
        decimal? tdee,
        decimal? calorieAdjustment,
        decimal? recommendedCalories,
        string? algorithmVersion,
        string? detailsJson,
        string? manualOverrideFields,
        DateTime? calculatedAt,
        string? assessmentFingerprint,
        decimal? recommendedProteinGrams = null,
        decimal? recommendedCarbGrams = null,
        decimal? recommendedFatGrams = null,
        int? recommendedWaterMl = null,
        string? aiProvider = null,
        string? aiModel = null,
        string? aiPromptVersion = null,
        string? aiAssessmentSnapshotJson = null,
        string? aiRawRecommendationJson = null,
        string? aiValidatedRecommendationJson = null,
        string? aiValidationStatus = null,
        DateTime? aiGeneratedAt = null,
        DateTime? aiSavedAt = null)
    {
        Update(calories, protein, carbs, fat, preference, meals, waterTargetMl);
        CalculationMode = mode;
        NutritionGoal = goal;
        GoalPace = pace;
        Bmr = bmr;
        Tdee = tdee;
        CalorieAdjustment = calorieAdjustment;
        RecommendedCalories = recommendedCalories;
        RecommendedProteinGrams = recommendedProteinGrams;
        RecommendedCarbGrams = recommendedCarbGrams;
        RecommendedFatGrams = recommendedFatGrams;
        RecommendedWaterMl = recommendedWaterMl;
        CalculationAlgorithmVersion = string.IsNullOrWhiteSpace(algorithmVersion) ? null : algorithmVersion.Trim();
        CalculationDetailsJson = string.IsNullOrWhiteSpace(detailsJson) ? null : detailsJson;
        ManualOverrideFields = string.IsNullOrWhiteSpace(manualOverrideFields) ? null : manualOverrideFields.Trim();
        CalculatedAt = calculatedAt;
        AssessmentFingerprint = string.IsNullOrWhiteSpace(assessmentFingerprint) ? null : assessmentFingerprint.Trim();
        if (aiProvider is not null || aiModel is not null || aiPromptVersion is not null || aiAssessmentSnapshotJson is not null
            || aiRawRecommendationJson is not null || aiValidatedRecommendationJson is not null || aiValidationStatus is not null
            || aiGeneratedAt is not null || aiSavedAt is not null)
        {
            AiProvider = string.IsNullOrWhiteSpace(aiProvider) ? AiProvider : aiProvider.Trim();
            AiModel = string.IsNullOrWhiteSpace(aiModel) ? AiModel : aiModel.Trim();
            AiPromptVersion = string.IsNullOrWhiteSpace(aiPromptVersion) ? AiPromptVersion : aiPromptVersion.Trim();
            AiAssessmentSnapshotJson = string.IsNullOrWhiteSpace(aiAssessmentSnapshotJson) ? AiAssessmentSnapshotJson : aiAssessmentSnapshotJson;
            AiRawRecommendationJson = string.IsNullOrWhiteSpace(aiRawRecommendationJson) ? AiRawRecommendationJson : aiRawRecommendationJson;
            AiValidatedRecommendationJson = string.IsNullOrWhiteSpace(aiValidatedRecommendationJson) ? AiValidatedRecommendationJson : aiValidatedRecommendationJson;
            AiValidationStatus = string.IsNullOrWhiteSpace(aiValidationStatus) ? AiValidationStatus : aiValidationStatus.Trim();
            AiGeneratedAt = aiGeneratedAt ?? AiGeneratedAt;
            AiSavedAt = aiSavedAt ?? AiSavedAt;
        }
    }

    public void SetWaterTarget(int millilitres) => WaterTargetMl = millilitres;
}

public sealed class NutritionGoalHistory
{
    private NutritionGoalHistory()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public Guid TenantId { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    public decimal DailyCalorieTarget { get; private set; }

    public decimal ProteinTarget { get; private set; }

    public decimal CarbTarget { get; private set; }

    public decimal FatTarget { get; private set; }

    public int WaterTargetMl { get; private set; }

    public NutritionCalculationMode CalculationMode { get; private set; }

    public NutritionGoalKind? NutritionGoal { get; private set; }

    public NutritionGoalPace? GoalPace { get; private set; }

    public string? AlgorithmVersion { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public static NutritionGoalHistory Create(
        Guid id,
        Guid userId,
        Guid tenantId,
        DateOnly effectiveFrom,
        decimal calories,
        decimal protein,
        decimal carbs,
        decimal fat,
        int waterTargetMl,
        NutritionCalculationMode mode,
        NutritionGoalKind? goal,
        NutritionGoalPace? pace,
        string? algorithmVersion,
        DateTime createdAt) =>
        new()
        {
            Id = id,
            UserId = userId,
            TenantId = tenantId,
            EffectiveFrom = effectiveFrom,
            DailyCalorieTarget = calories,
            ProteinTarget = protein,
            CarbTarget = carbs,
            FatTarget = fat,
            WaterTargetMl = waterTargetMl,
            CalculationMode = mode,
            NutritionGoal = goal,
            GoalPace = pace,
            AlgorithmVersion = string.IsNullOrWhiteSpace(algorithmVersion) ? null : algorithmVersion.Trim(),
            CreatedAt = createdAt,
        };

    public void ReplaceTargets(
        decimal calories,
        decimal protein,
        decimal carbs,
        decimal fat,
        int waterTargetMl,
        NutritionCalculationMode mode,
        NutritionGoalKind? goal,
        NutritionGoalPace? pace,
        string? algorithmVersion,
        DateTime createdAt)
    {
        DailyCalorieTarget = calories;
        ProteinTarget = protein;
        CarbTarget = carbs;
        FatTarget = fat;
        WaterTargetMl = waterTargetMl;
        CalculationMode = mode;
        NutritionGoal = goal;
        GoalPace = pace;
        AlgorithmVersion = string.IsNullOrWhiteSpace(algorithmVersion) ? null : algorithmVersion.Trim();
        CreatedAt = createdAt;
    }
}

public sealed class NutritionLog
{
    private NutritionLog()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public Guid TenantId { get; private set; }

    public DateOnly LogDate { get; private set; }

    public MealType MealType { get; private set; }

    public string FoodName { get; private set; } = string.Empty;

    public decimal Quantity { get; private set; }

    public string Unit { get; private set; } = string.Empty;

    public decimal Calories { get; private set; }

    public decimal Protein { get; private set; }

    public decimal Carbohydrates { get; private set; }

    public decimal Fat { get; private set; }

    public NutritionLogSource Source { get; private set; }

    public string? Notes { get; private set; }

    public string? ClientRequestId { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public DateTime? DeletedAt { get; private set; }

    public static NutritionLog Create(Guid id, Guid userId, Guid tenantId, DateOnly date, MealType meal, string food, decimal quantity, string unit, decimal calories, decimal protein, decimal carbs, decimal fat, DateTime utcNow, NutritionLogSource source = NutritionLogSource.QuickAdd, string? notes = null, string? clientRequestId = null) =>
        new()
        {
            Id = id,
            UserId = userId,
            TenantId = tenantId,
            LogDate = date,
            MealType = meal,
            FoodName = food.Trim(),
            Quantity = quantity,
            Unit = unit.Trim(),
            Calories = calories,
            Protein = protein,
            Carbohydrates = carbs,
            Fat = fat,
            Source = source,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            ClientRequestId = string.IsNullOrWhiteSpace(clientRequestId) ? null : clientRequestId.Trim(),
            CreatedAt = utcNow,
            UpdatedAt = utcNow,
        };

    public void Update(MealType meal, string food, decimal quantity, string unit, decimal calories, decimal protein, decimal carbs, decimal fat, string? notes, DateTime utcNow)
    {
        MealType = meal;
        FoodName = food.Trim();
        Quantity = quantity;
        Unit = unit.Trim();
        Calories = calories;
        Protein = protein;
        Carbohydrates = carbs;
        Fat = fat;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        UpdatedAt = utcNow;
    }

    public void SoftDelete(DateTime utcNow) => DeletedAt ??= utcNow;
}

public sealed class AiConversation : BaseEntity
{
    private AiConversation()
    {
    }

    public Guid UserId { get; private set; }

    public Guid TenantId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public static AiConversation Open(Guid id, Guid userId, Guid tenantId, string title) =>
        new()
        {
            Id = id,
            UserId = userId,
            TenantId = tenantId,
            Title = title.Trim(),
        };

    public void TouchTitle(string title)
    {
        if (string.IsNullOrWhiteSpace(Title) || Title == "New conversation")
        {
            Title = title.Length <= 80 ? title : title[..80];
        }
    }
}

public sealed class AiMessage
{
    private AiMessage()
    {
    }

    public Guid Id { get; private set; }

    public Guid ConversationId { get; private set; }

    public AiMessageRole Role { get; private set; }

    public string Content { get; private set; } = string.Empty;

    public int? TokenUsage { get; private set; }

    public string? Provider { get; private set; }

    public string? Model { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public static AiMessage Create(Guid id, Guid conversationId, AiMessageRole role, string content, int? tokens, string? provider, string? model, DateTime utcNow) =>
        new()
        {
            Id = id,
            ConversationId = conversationId,
            Role = role,
            Content = content.Length <= 4000 ? content : content[..4000],
            TokenUsage = tokens,
            Provider = provider,
            Model = model,
            CreatedAt = utcNow,
        };
}

public sealed class AiUsageRecord
{
    private AiUsageRecord()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public Guid TenantId { get; private set; }

    public string Provider { get; private set; } = string.Empty;

    public string Model { get; private set; } = string.Empty;

    public AiRequestType RequestType { get; private set; }

    public int InputTokens { get; private set; }

    public int OutputTokens { get; private set; }

    public int TotalTokens { get; private set; }

    public decimal EstimatedCost { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public static AiUsageRecord Create(Guid id, Guid userId, Guid tenantId, string provider, string model, AiRequestType type, int inputTokens, int outputTokens, decimal costPerThousand, DateTime utcNow)
    {
        var total = inputTokens + outputTokens;
        return new AiUsageRecord
        {
            Id = id,
            UserId = userId,
            TenantId = tenantId,
            Provider = provider,
            Model = model,
            RequestType = type,
            InputTokens = inputTokens,
            OutputTokens = outputTokens,
            TotalTokens = total,
            EstimatedCost = Math.Round(total / 1000m * costPerThousand, 6, MidpointRounding.AwayFromZero),
            CreatedAt = utcNow,
        };
    }
}
