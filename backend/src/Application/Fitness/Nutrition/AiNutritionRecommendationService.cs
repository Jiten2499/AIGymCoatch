using System.Text.Json;
using System.Text.Json.Serialization;
using LifeFitAI.Application.Fitness.Ai;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.SharedKernel.Abstractions;

namespace LifeFitAI.Application.Fitness.Nutrition;

public interface IAINutritionRecommendationService
{
    Task<AiNutritionRecommendationResult> RecommendAsync(AiNutritionRecommendationRequest request, CancellationToken cancellationToken);
}

public sealed class AiNutritionRecommendationService : IAINutritionRecommendationService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly IAiProvider _provider;
    private readonly IAiLimits _limits;
    private readonly IAiQuotaService _quota;
    private readonly IAiRepository _ai;
    private readonly IUnitOfWork _unitOfWork;

    public AiNutritionRecommendationService(
        IAiProvider provider,
        IAiLimits limits,
        IAiQuotaService quota,
        IAiRepository ai,
        IUnitOfWork unitOfWork)
    {
        _provider = provider;
        _limits = limits;
        _quota = quota;
        _ai = ai;
        _unitOfWork = unitOfWork;
    }

    public async Task<AiNutritionRecommendationResult> RecommendAsync(AiNutritionRecommendationRequest request, CancellationToken cancellationToken)
    {
        var assessment = request.Assessment;
        var warnings = assessment.SafetyFlags.ToList();
        var blocksAggressive = assessment.BlocksAggressiveGoals;

        if (!NutritionCalculationPolicy.AllowedPaces(request.Goal).Contains(request.Pace))
        {
            return Fail("nutrition.invalid_pace", "The selected goal pace is not allowed for this goal.", assessment.MissingFields, warnings, blocksAggressive);
        }

        if (assessment.MissingFields.Count > 0 || !assessment.CanCalculateAutomatic)
        {
            return Fail(
                "nutrition.assessment_incomplete",
                "Assessment details required for automatic calculation are missing.",
                assessment.MissingFields,
                warnings,
                blocksAggressive);
        }

        if (blocksAggressive && request.Goal is NutritionGoalKind.LoseFat or NutritionGoalKind.BuildMuscle)
        {
            warnings.Add("aggressiveGoalBlocked");
            return Fail(
                "nutrition.manual_required",
                "Automatic fat-loss or muscle-gain targets are not available for this assessment. Use maintain or manual targets with professional guidance.",
                assessment.MissingFields,
                warnings,
                blocksAggressive);
        }

        var allow = await _quota.AllowAsync(request.UserId, request.TenantId, cancellationToken).ConfigureAwait(false);
        if (allow.IsFailure)
        {
            return Fail(allow.Error.Code, allow.Error.Description, assessment.MissingFields, warnings, blocksAggressive);
        }

        var snapshot = BuildSnapshot(request);
        var snapshotJson = JsonSerializer.Serialize(snapshot, JsonOptions);
        var completion = await _provider.CompleteAsync(
            new AiCompletionRequest(
                _limits.Model,
                [
                    AiPromptMessage.Text("system", FitnessPrompts.NutritionGoals()),
                    AiPromptMessage.Text("user", $"Assessment and goal payload (JSON). Use only these facts; never invent missing fields:\n{snapshotJson}"),
                ],
                Math.Min(1200, _limits.MaxTokens),
                JsonObjectResponse: true),
            cancellationToken).ConfigureAwait(false);

        await _ai.AddUsageAsync(
            AiUsageRecord.Create(
                Guid.NewGuid(),
                request.UserId,
                request.TenantId,
                completion.Provider ?? _limits.Provider,
                completion.Model ?? _limits.Model,
                AiRequestType.NutritionGoals,
                completion.InputTokens,
                completion.OutputTokens,
                _limits.CostPerThousandTokens,
                request.UtcNow),
            cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var provider = completion.Provider ?? _limits.Provider;
        var model = completion.Model ?? _limits.Model;
        if (!completion.Succeeded)
        {
            var code = completion.FailureCode == "quota" ? "ai.quota" : "ai.unavailable";
            return Fail(
                code,
                code == "ai.quota" ? "The AI usage limit for this workspace has been reached." : "The AI service is not available.",
                assessment.MissingFields,
                warnings,
                blocksAggressive,
                provider: provider,
                model: model,
                snapshotJson: snapshotJson,
                validationStatus: "ProviderFailure");
        }

        var rawJson = ExtractJsonObject(completion.Content);
        if (rawJson is null)
        {
            return Fail(
                "ai.invalid_output",
                "The AI response could not be applied.",
                assessment.MissingFields,
                warnings,
                blocksAggressive,
                provider: provider,
                model: model,
                snapshotJson: snapshotJson,
                rawJson: completion.Content,
                validationStatus: "Invalid");
        }

        AiNutritionRecommendationPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<AiNutritionRecommendationPayload>(rawJson, JsonOptions);
        }
        catch (JsonException)
        {
            return Fail(
                "ai.invalid_output",
                "The AI response could not be applied.",
                assessment.MissingFields,
                warnings,
                blocksAggressive,
                provider: provider,
                model: model,
                snapshotJson: snapshotJson,
                rawJson: rawJson,
                validationStatus: "Invalid");
        }

        if (payload is null)
        {
            return Fail(
                "ai.invalid_output",
                "The AI response could not be applied.",
                assessment.MissingFields,
                warnings,
                blocksAggressive,
                provider: provider,
                model: model,
                snapshotJson: snapshotJson,
                rawJson: rawJson,
                validationStatus: "Invalid");
        }

        if (!string.IsNullOrWhiteSpace(payload.RejectionCode)
            || string.Equals(payload.SuitabilityStatus, "InsufficientData", StringComparison.OrdinalIgnoreCase)
            || string.Equals(payload.SuitabilityStatus, "UnsupportedPopulation", StringComparison.OrdinalIgnoreCase))
        {
            var rejectionCode = string.Equals(payload.SuitabilityStatus, "UnsupportedPopulation", StringComparison.OrdinalIgnoreCase)
                || string.Equals(payload.RejectionCode, "unsupported_population", StringComparison.OrdinalIgnoreCase)
                ? "nutrition.manual_required"
                : "nutrition.assessment_incomplete";
            return Fail(
                rejectionCode,
                string.IsNullOrWhiteSpace(payload.RejectionMessage)
                    ? "The AI recommendation could not be completed for this assessment."
                    : payload.RejectionMessage!,
                assessment.MissingFields,
                Merge(warnings, payload.Warnings),
                blocksAggressive,
                provider: provider,
                model: model,
                snapshotJson: snapshotJson,
                rawJson: rawJson,
                validationStatus: "Rejected");
        }

        var validation = AiNutritionRecommendationValidator.Validate(payload, request, assessment);
        if (!validation.Succeeded)
        {
            return Fail(
                validation.FailureCode!,
                validation.FailureMessage!,
                assessment.MissingFields,
                Merge(warnings, payload.Warnings, validation.Warnings),
                blocksAggressive,
                provider: provider,
                model: model,
                snapshotJson: snapshotJson,
                rawJson: rawJson,
                validationStatus: "Invalid");
        }

        var validated = validation.Payload!;
        var validatedJson = JsonSerializer.Serialize(validated, JsonOptions);
        return new AiNutritionRecommendationResult(
            true,
            true,
            blocksAggressive,
            assessment.MissingFields,
            Merge(warnings, validated.Warnings).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            validated.Assumptions ?? Array.Empty<string>(),
            NutritionCalculationPolicy.AlgorithmVersion,
            NutritionCalculationPolicy.PromptVersion,
            provider,
            model,
            validated.BmrKcal,
            validated.TdeeKcal,
            validated.CalorieAdjustmentKcal,
            validated.RecommendedCaloriesKcal,
            validated.MinCaloriesKcal,
            validated.MaxCaloriesKcal,
            validated.RecommendedCaloriesKcal,
            validated.ProteinGrams,
            validated.CarbohydrateGrams,
            validated.FatGrams,
            validated.WaterTargetMl,
            validated.MealDistribution ?? Array.Empty<AiNutritionMealShare>(),
            BuildExplanation(validated),
            validated.Confidence,
            validated.SuitabilityStatus,
            validated.RequiresProfessionalReview,
            snapshotJson,
            rawJson,
            validatedJson,
            "Valid",
            request.UtcNow,
            null,
            null);
    }

    private static object BuildSnapshot(AiNutritionRecommendationRequest request) =>
        new
        {
            promptVersion = NutritionCalculationPolicy.PromptVersion,
            algorithmVersion = NutritionCalculationPolicy.AlgorithmVersion,
            units = new { energy = "kcal", mass = "kg", length = "cm", water = "ml", macros = "g" },
            assessment = new
            {
                ageYears = request.Assessment.AgeYears,
                gender = request.Assessment.Gender,
                heightCm = request.Assessment.HeightCm,
                currentWeightKg = request.Assessment.WeightKg,
                goalWeightKg = request.Assessment.TargetWeightKg,
                activityLevel = request.Assessment.ActivityLevel?.ToString(),
                primaryGoal = request.Assessment.PrimaryGoal,
                dietaryPreference = request.Assessment.DietaryPreference?.ToString(),
                mealsPerDay = request.Assessment.MealsPerDay,
                safetyFlags = request.Assessment.SafetyFlags,
                lifestyleWaterMl = request.LifestyleWaterMl,
                healthConsiderationsPresent = !string.IsNullOrWhiteSpace(request.HealthJson),
            },
            selection = new
            {
                fitnessGoal = request.Goal.ToString(),
                goalPace = request.Pace.ToString(),
                calorieOverrideKcal = request.CalorieOverride,
            },
            constraints = new
            {
                minSupportedAge = NutritionCalculationPolicy.MinSupportedAge,
                maxSupportedAge = NutritionCalculationPolicy.MaxSupportedAge,
                minCaloriesKcal = NutritionCalculationPolicy.MinCalorieAbsolute,
                maxCaloriesKcal = NutritionCalculationPolicy.MaxCalorieAbsolute,
                maxDeficitFraction = NutritionCalculationPolicy.MaxAggressiveDeficitFraction,
                maxSurplusFraction = NutritionCalculationPolicy.MaxAggressiveSurplusFraction,
                doNotInventMissingFields = true,
                hydrationIsEstimateNotPrescription = true,
            },
        };

    private static NutritionCalculationExplanation BuildExplanation(AiNutritionRecommendationPayload payload) =>
        new(
            payload.BmrKcal,
            payload.TdeeKcal,
            0m,
            payload.CalorieAdjustmentKcal,
            payload.RecommendedCaloriesKcal,
            payload.ProteinGrams,
            payload.CarbohydrateGrams,
            payload.FatGrams,
            payload.WaterTargetMl,
            payload.ProteinGrams * 4m,
            payload.CarbohydrateGrams * 4m,
            payload.FatGrams * 9m,
            payload.Explanation?.ProteinBasis ?? "AI personalized protein allocation",
            payload.Explanation?.FatBasis ?? "AI personalized fat allocation",
            payload.Explanation?.CarbohydrateBasis ?? "AI personalized carbohydrate remainder",
            payload.Explanation?.WaterBasis ?? "AI estimated hydration (not a clinical fluid prescription)");

    private static string? ExtractJsonObject(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        var json = content.Trim();
        var start = json.IndexOf('{');
        var end = json.LastIndexOf('}');
        return start < 0 || end <= start ? null : json[start..(end + 1)];
    }

    private static IReadOnlyList<string> Merge(params IEnumerable<string>?[] lists) =>
        lists.Where(list => list is not null).SelectMany(list => list!).Where(item => !string.IsNullOrWhiteSpace(item)).ToArray();

    private static AiNutritionRecommendationResult Fail(
        string code,
        string message,
        IReadOnlyList<string> missing,
        IReadOnlyList<string> warnings,
        bool blocksAggressive,
        string? provider = null,
        string? model = null,
        string? snapshotJson = null,
        string? rawJson = null,
        string? validationStatus = null) =>
        new(
            false,
            false,
            blocksAggressive,
            missing,
            warnings,
            Array.Empty<string>(),
            NutritionCalculationPolicy.AlgorithmVersion,
            NutritionCalculationPolicy.PromptVersion,
            provider,
            model,
            null,
            null,
            0,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            Array.Empty<AiNutritionMealShare>(),
            null,
            null,
            null,
            false,
            snapshotJson,
            rawJson,
            null,
            validationStatus,
            null,
            code,
            message);
}
