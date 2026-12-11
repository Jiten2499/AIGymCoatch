using System.Text.Json;
using FluentValidation;
using LifeFitAI.Application.Fitness.Ai;
using LifeFitAI.Application.Fitness.Assessment;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Fitness.Nutrition;

public sealed record GetNutritionGoalsQuery : IRequest<Result<NutritionGoalsResponse>>;

public sealed record CalculateNutritionGoalsCommand(
    NutritionGoalKind Goal,
    NutritionGoalPace Pace,
    decimal? CalorieOverride) : IRequest<Result<NutritionGoalsCalculationResponse>>;

public sealed class CalculateNutritionGoalsCommandValidator : AbstractValidator<CalculateNutritionGoalsCommand>
{
    public CalculateNutritionGoalsCommandValidator()
    {
        RuleFor(command => command.CalorieOverride)
            .InclusiveBetween(800, 6000)
            .When(command => command.CalorieOverride.HasValue);
    }
}

public sealed record SaveNutritionGoalsCommand(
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
    IReadOnlyList<string>? ManualOverrideFields,
    decimal? Bmr,
    decimal? Tdee,
    decimal? CalorieAdjustment,
    decimal? RecommendedCalories,
    string? CalculationAlgorithmVersion,
    NutritionGoalsExplanationResponse? Explanation,
    string? AssessmentFingerprint,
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
    DateTime? AiGeneratedAt = null) : IRequest<Result<NutritionGoalsResponse>>;

public sealed class SaveNutritionGoalsCommandValidator : AbstractValidator<SaveNutritionGoalsCommand>
{
    public SaveNutritionGoalsCommandValidator()
    {
        RuleFor(command => command.DailyCalorieTarget).InclusiveBetween(800, 6000);
        RuleFor(command => command.ProteinTarget).GreaterThanOrEqualTo(0).LessThanOrEqualTo(1000);
        RuleFor(command => command.CarbTarget).GreaterThanOrEqualTo(0).LessThanOrEqualTo(1000);
        RuleFor(command => command.FatTarget).GreaterThanOrEqualTo(0).LessThanOrEqualTo(1000);
        RuleFor(command => command.WaterTargetMl).InclusiveBetween(500, 8000);
        RuleFor(command => command.MealFrequency).InclusiveBetween(1, 8);
    }
}

public sealed class NutritionGoalsHandler :
    IRequestHandler<GetNutritionGoalsQuery, Result<NutritionGoalsResponse>>,
    IRequestHandler<CalculateNutritionGoalsCommand, Result<NutritionGoalsCalculationResponse>>,
    IRequestHandler<SaveNutritionGoalsCommand, Result<NutritionGoalsResponse>>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly INutritionRepository _nutrition;
    private readonly IFitnessRepository _fitness;
    private readonly INutritionCalculationService _calculator;
    private readonly IAINutritionRecommendationService _recommendations;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public NutritionGoalsHandler(
        IOperationGuard guard,
        ICurrentActor actor,
        INutritionRepository nutrition,
        IFitnessRepository fitness,
        INutritionCalculationService calculator,
        IAINutritionRecommendationService recommendations,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock)
    {
        _guard = guard;
        _actor = actor;
        _nutrition = nutrition;
        _fitness = fitness;
        _calculator = calculator;
        _recommendations = recommendations;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<Result<NutritionGoalsResponse>> Handle(GetNutritionGoalsQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionRead, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<NutritionGoalsResponse>(scope.Error);
        }

        var today = DateOnly.FromDateTime(_clock.UtcNow);
        var assessment = await _fitness.GetAssessmentAsync(scope.Value.TenantId, scope.Value.UserId, cancellationToken).ConfigureAwait(false);
        var summary = _calculator.SummarizeAssessment(assessment, today);
        var profile = await EnsureProfileAsync(scope.Value.TenantId, scope.Value.UserId, cancellationToken).ConfigureAwait(false);
        return Result.Success(MapGoals(profile, summary));
    }

    public async Task<Result<NutritionGoalsCalculationResponse>> Handle(CalculateNutritionGoalsCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionRead, FeatureCodes.AiNutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            var nutritionOnly = await Scope.Open(_guard, _actor, PermissionCodes.NutritionRead, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
            if (nutritionOnly.IsFailure)
            {
                return Result.Failure<NutritionGoalsCalculationResponse>(scope.Error);
            }

            return Result.Failure<NutritionGoalsCalculationResponse>(AiErrors.Unavailable);
        }

        var today = DateOnly.FromDateTime(_clock.UtcNow);
        var assessment = await _fitness.GetAssessmentAsync(scope.Value.TenantId, scope.Value.UserId, cancellationToken).ConfigureAwait(false);
        var summary = _calculator.SummarizeAssessment(assessment, today);
        var lifestyleLitres = assessment is null
            ? null
            : AssessmentWorkoutBrief.Read<AssessmentLifestyleSection>(assessment.LifestyleJson)?.DailyWaterLitres;
        var lifestyleWater = lifestyleLitres is > 0 and <= 8
            ? (int?)Math.Round(lifestyleLitres.Value * 1000m, MidpointRounding.AwayFromZero)
            : null;

        var result = await _recommendations.RecommendAsync(
            new AiNutritionRecommendationRequest(
                scope.Value.UserId,
                scope.Value.TenantId,
                summary,
                request.Goal,
                request.Pace,
                request.CalorieOverride,
                assessment?.HealthJson,
                lifestyleWater,
                _clock.UtcNow),
            cancellationToken).ConfigureAwait(false);

        return Result.Success(MapCalculation(result));
    }

    public async Task<Result<NutritionGoalsResponse>> Handle(SaveNutritionGoalsCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionManage, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<NutritionGoalsResponse>(scope.Error);
        }

        if (!NutritionCalculationService.MacrosReconcile(request.DailyCalorieTarget, request.ProteinTarget, request.CarbTarget, request.FatTarget))
        {
            return Result.Failure<NutritionGoalsResponse>(NutritionErrors.MacrosInconsistent);
        }

        if (request.NutritionGoal is NutritionGoalKind goal && request.GoalPace is NutritionGoalPace pace
            && !NutritionCalculationPolicy.AllowedPaces(goal).Contains(pace))
        {
            return Result.Failure<NutritionGoalsResponse>(NutritionErrors.InvalidPace);
        }

        var today = DateOnly.FromDateTime(_clock.UtcNow);
        var assessment = await _fitness.GetAssessmentAsync(scope.Value.TenantId, scope.Value.UserId, cancellationToken).ConfigureAwait(false);
        var summary = _calculator.SummarizeAssessment(assessment, today);
        if (request.CalculationMode == NutritionCalculationMode.Automatic && !summary.CanCalculateAutomatic)
        {
            return Result.Failure<NutritionGoalsResponse>(NutritionErrors.AssessmentIncomplete);
        }

        if (request.CalculationMode == NutritionCalculationMode.Automatic
            && summary.BlocksAggressiveGoals
            && request.NutritionGoal is NutritionGoalKind.LoseFat or NutritionGoalKind.BuildMuscle)
        {
            return Result.Failure<NutritionGoalsResponse>(NutritionErrors.ManualRequired);
        }

        if (request.CalculationMode == NutritionCalculationMode.Automatic
            && !string.Equals(request.CalculationAlgorithmVersion, NutritionCalculationPolicy.AlgorithmVersion, StringComparison.OrdinalIgnoreCase)
            && string.IsNullOrWhiteSpace(request.AiValidatedRecommendationJson))
        {
            return Result.Failure<NutritionGoalsResponse>(NutritionErrors.CalculationFailed);
        }

        var profile = await EnsureProfileAsync(scope.Value.TenantId, scope.Value.UserId, cancellationToken).ConfigureAwait(false);
        var overrides = request.ManualOverrideFields is { Count: > 0 }
            ? string.Join(',', request.ManualOverrideFields.Where(item => !string.IsNullOrWhiteSpace(item)).Select(item => item.Trim()).Distinct(StringComparer.OrdinalIgnoreCase))
            : null;
        var detailsJson = request.Explanation is null ? null : JsonSerializer.Serialize(request.Explanation);
        var fingerprint = string.IsNullOrWhiteSpace(request.AssessmentFingerprint)
            ? summary.AssessmentFingerprint
            : request.AssessmentFingerprint;

        var recommendedProtein = request.RecommendedProteinGrams ?? (request.CalculationMode == NutritionCalculationMode.Automatic ? request.ProteinTarget : profile.RecommendedProteinGrams);
        var recommendedCarbs = request.RecommendedCarbGrams ?? (request.CalculationMode == NutritionCalculationMode.Automatic ? request.CarbTarget : profile.RecommendedCarbGrams);
        var recommendedFat = request.RecommendedFatGrams ?? (request.CalculationMode == NutritionCalculationMode.Automatic ? request.FatTarget : profile.RecommendedFatGrams);
        var recommendedWater = request.RecommendedWaterMl ?? (request.CalculationMode == NutritionCalculationMode.Automatic ? request.WaterTargetMl : profile.RecommendedWaterMl);
        var recommendedCalories = request.RecommendedCalories ?? (request.CalculationMode == NutritionCalculationMode.Automatic ? request.DailyCalorieTarget : profile.RecommendedCalories);

        profile.ApplyGoals(
            request.DailyCalorieTarget,
            request.ProteinTarget,
            request.CarbTarget,
            request.FatTarget,
            request.DietaryPreference,
            request.MealFrequency,
            request.WaterTargetMl,
            request.CalculationMode,
            request.NutritionGoal,
            request.GoalPace,
            request.Bmr,
            request.Tdee,
            request.CalorieAdjustment,
            recommendedCalories,
            request.CalculationAlgorithmVersion ?? NutritionCalculationPolicy.AlgorithmVersion,
            detailsJson,
            overrides,
            request.CalculationMode == NutritionCalculationMode.Automatic ? _clock.UtcNow : profile.CalculatedAt ?? _clock.UtcNow,
            fingerprint,
            recommendedProtein,
            recommendedCarbs,
            recommendedFat,
            recommendedWater,
            request.AiProvider,
            request.AiModel,
            request.AiPromptVersion ?? NutritionCalculationPolicy.PromptVersion,
            request.AiAssessmentSnapshotJson,
            request.AiRawRecommendationJson,
            request.AiValidatedRecommendationJson,
            request.AiValidationStatus ?? (request.CalculationMode == NutritionCalculationMode.Automatic ? "Valid" : profile.AiValidationStatus),
            request.AiGeneratedAt,
            _clock.UtcNow);

        await UpsertGoalHistoryAsync(profile, today, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(MapGoals(profile, summary));
    }

    private async Task UpsertGoalHistoryAsync(NutritionProfile profile, DateOnly effectiveFrom, CancellationToken cancellationToken)
    {
        var existing = await _nutrition.GetGoalHistoryExactAsync(profile.TenantId, profile.UserId, effectiveFrom, cancellationToken).ConfigureAwait(false);
        if (existing is null)
        {
            await _nutrition.AddGoalHistoryAsync(
                NutritionGoalHistory.Create(
                    Guid.NewGuid(),
                    profile.UserId,
                    profile.TenantId,
                    effectiveFrom,
                    profile.DailyCalorieTarget,
                    profile.ProteinTarget,
                    profile.CarbTarget,
                    profile.FatTarget,
                    profile.WaterTargetMl,
                    profile.CalculationMode,
                    profile.NutritionGoal,
                    profile.GoalPace,
                    profile.CalculationAlgorithmVersion,
                    _clock.UtcNow),
                cancellationToken).ConfigureAwait(false);
            return;
        }

        existing.ReplaceTargets(
            profile.DailyCalorieTarget,
            profile.ProteinTarget,
            profile.CarbTarget,
            profile.FatTarget,
            profile.WaterTargetMl,
            profile.CalculationMode,
            profile.NutritionGoal,
            profile.GoalPace,
            profile.CalculationAlgorithmVersion,
            _clock.UtcNow);
    }

    private async Task<NutritionProfile> EnsureProfileAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken)
    {
        var profile = await _nutrition.GetProfileAsync(tenantId, userId, cancellationToken).ConfigureAwait(false);
        if (profile is not null)
        {
            return profile;
        }

        profile = NutritionProfile.Create(Guid.NewGuid(), userId, tenantId);
        await _nutrition.AddProfileAsync(profile, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return profile;
    }

    private static NutritionGoalsResponse MapGoals(NutritionProfile profile, NutritionAssessmentSummary summary)
    {
        var goal = profile.NutritionGoal ?? NutritionCalculationPolicy.MapAssessmentGoal(summary.PrimaryGoal);
        var explanation = DeserializeExplanation(profile.CalculationDetailsJson);
        var overrides = string.IsNullOrWhiteSpace(profile.ManualOverrideFields)
            ? Array.Empty<string>()
            : profile.ManualOverrideFields.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var needsRecalc = !string.IsNullOrWhiteSpace(summary.AssessmentFingerprint)
            && !string.Equals(profile.AssessmentFingerprint, summary.AssessmentFingerprint, StringComparison.OrdinalIgnoreCase);

        return new NutritionGoalsResponse(
            new NutritionGoalsAssessmentResponse(
                summary.AssessmentExists,
                summary.IsCompleted,
                summary.AgeYears,
                summary.Gender,
                summary.HeightCm,
                summary.WeightKg,
                summary.TargetWeightKg,
                summary.ActivityLevel,
                summary.PrimaryGoal,
                summary.DietaryPreference ?? profile.DietaryPreference,
                summary.MealsPerDay ?? profile.MealFrequency,
                summary.MissingFields,
                summary.CanCalculateAutomatic,
                summary.BlocksAggressiveGoals,
                summary.SafetyFlags),
            NutritionProfileHandler.Map(profile),
            profile.CalculationMode,
            profile.NutritionGoal,
            profile.GoalPace,
            profile.Bmr,
            profile.Tdee,
            profile.CalorieAdjustment,
            profile.RecommendedCalories,
            profile.RecommendedProteinGrams,
            profile.RecommendedCarbGrams,
            profile.RecommendedFatGrams,
            profile.RecommendedWaterMl,
            profile.CalculationAlgorithmVersion,
            explanation,
            overrides,
            profile.CalculatedAt,
            needsRecalc,
            NutritionCalculationPolicy.AllowedPaces(goal));
    }

    internal static NutritionGoalsCalculationResponse MapCalculation(AiNutritionRecommendationResult result) =>
        new(
            result.Succeeded,
            result.CanUseAutomatic,
            result.BlocksAggressiveGoals,
            result.MissingFields,
            result.Warnings,
            result.AlgorithmVersion,
            result.Bmr,
            result.Tdee,
            result.CalorieAdjustment,
            result.RecommendedCalories,
            result.MinCalories,
            result.MaxCalories,
            result.DailyCalorieTarget,
            result.ProteinGrams,
            result.CarbohydrateGrams,
            result.FatGrams,
            result.WaterTargetMl,
            result.Explanation is null
                ? null
                : new NutritionGoalsExplanationResponse(
                    result.Explanation.Bmr,
                    result.Explanation.Tdee,
                    result.Explanation.ActivityMultiplier,
                    result.Explanation.CalorieAdjustment,
                    result.Explanation.DailyCalorieTarget,
                    result.Explanation.ProteinGrams,
                    result.Explanation.CarbohydrateGrams,
                    result.Explanation.FatGrams,
                    result.Explanation.WaterTargetMl,
                    result.Explanation.ProteinCalories,
                    result.Explanation.CarbohydrateCalories,
                    result.Explanation.FatCalories,
                    result.Explanation.ProteinBasis,
                    result.Explanation.FatBasis,
                    result.Explanation.CarbohydrateBasis,
                    result.Explanation.WaterBasis,
                    result.Explanation.BmrLabel,
                    result.Explanation.TdeeLabel,
                    result.Explanation.AdjustmentLabel,
                    result.Explanation.CalorieLabel,
                    result.Explanation.ProteinLabel,
                    result.Explanation.FatLabel,
                    result.Explanation.CarbohydrateLabel,
                    result.Explanation.WaterLabel),
            result.FailureCode,
            result.FailureMessage,
            result.Assumptions,
            result.MealDistribution.Select(item => new NutritionGoalsMealShareResponse(item.MealIndex, item.Label, item.CalorieSharePercent)).ToArray(),
            result.Confidence,
            result.SuitabilityStatus,
            result.RequiresProfessionalReview,
            result.PromptVersion,
            result.Provider,
            result.Model,
            result.AssessmentSnapshotJson,
            result.RawRecommendationJson,
            result.ValidatedRecommendationJson,
            result.ValidationStatus,
            result.GeneratedAt);

    private static NutritionGoalsExplanationResponse? DeserializeExplanation(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<NutritionGoalsExplanationResponse>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
