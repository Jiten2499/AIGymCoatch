using System.Text.Json;
using FluentValidation;
using LifeFitAI.Application.Fitness.Ai;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Fitness.Nutrition;

public sealed record AnalyzeFoodScanCommand(
    byte[] ImageBytes,
    string? ClientContentType,
    MealType? MealType,
    string? MemberNotes,
    string? ServingContext) : IRequest<Result<FoodScanAnalyzeResponse>>;

public sealed record ConfirmFoodScanCommand(
    DateOnly LogDate,
    MealType MealType,
    string? ClientRequestId,
    IReadOnlyList<FoodScanConfirmItemRequest> Items) : IRequest<Result<IReadOnlyList<NutritionLogResponse>>>;

public sealed class ConfirmFoodScanCommandValidator : AbstractValidator<ConfirmFoodScanCommand>
{
    public ConfirmFoodScanCommandValidator()
    {
        RuleFor(command => command.Items).NotEmpty().Must(items => items.Count <= 20);
        RuleForEach(command => command.Items).ChildRules(item =>
        {
            item.RuleFor(value => value.FoodName).NotEmpty().MaximumLength(200);
            item.RuleFor(value => value.Unit).NotEmpty().MaximumLength(32);
            item.RuleFor(value => value.Quantity).GreaterThan(0);
            item.RuleFor(value => value.Calories).GreaterThanOrEqualTo(0).LessThanOrEqualTo(10000);
            item.RuleFor(value => value.Protein).GreaterThanOrEqualTo(0).LessThanOrEqualTo(1000);
            item.RuleFor(value => value.Carbohydrates).GreaterThanOrEqualTo(0).LessThanOrEqualTo(1000);
            item.RuleFor(value => value.Fat).GreaterThanOrEqualTo(0).LessThanOrEqualTo(1000);
        });
        RuleFor(command => command.ClientRequestId).MaximumLength(64).When(command => command.ClientRequestId is not null);
    }
}

public sealed class FoodScanHandler :
    IRequestHandler<AnalyzeFoodScanCommand, Result<FoodScanAnalyzeResponse>>,
    IRequestHandler<ConfirmFoodScanCommand, Result<IReadOnlyList<NutritionLogResponse>>>
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly INutritionRepository _nutrition;
    private readonly IAiProvider _provider;
    private readonly IAiLimits _limits;
    private readonly IAiQuotaService _quota;
    private readonly IAiRepository _ai;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public FoodScanHandler(
        IOperationGuard guard,
        ICurrentActor actor,
        INutritionRepository nutrition,
        IAiProvider provider,
        IAiLimits limits,
        IAiQuotaService quota,
        IAiRepository ai,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock)
    {
        _guard = guard;
        _actor = actor;
        _nutrition = nutrition;
        _provider = provider;
        _limits = limits;
        _quota = quota;
        _ai = ai;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<Result<FoodScanAnalyzeResponse>> Handle(AnalyzeFoodScanCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionManage, FeatureCodes.AiNutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            var nutritionOnly = await Scope.Open(_guard, _actor, PermissionCodes.NutritionManage, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
            if (nutritionOnly.IsFailure)
            {
                return Result.Failure<FoodScanAnalyzeResponse>(scope.Error);
            }

            return Result.Failure<FoodScanAnalyzeResponse>(AiErrors.Unavailable);
        }

        var validation = FoodImageValidator.Validate(request.ImageBytes, request.ClientContentType);
        if (!validation.Ok)
        {
            return Result.Failure<FoodScanAnalyzeResponse>(AiErrors.InvalidImage);
        }

        var allow = await _quota.AllowAsync(scope.Value.UserId, scope.Value.TenantId, cancellationToken).ConfigureAwait(false);
        if (allow.IsFailure)
        {
            return Result.Failure<FoodScanAnalyzeResponse>(allow.Error);
        }

        string? tempPath = null;
        try
        {
            tempPath = Path.Combine(Path.GetTempPath(), $"lifefit-food-scan-{Guid.NewGuid():N}{validation.Extension}");
            await File.WriteAllBytesAsync(tempPath, request.ImageBytes, cancellationToken).ConfigureAwait(false);

            var dataUrl = FoodImageValidator.ToDataUrl(validation.ContentType, request.ImageBytes);
            var userText = BuildUserPrompt(request.MemberNotes, request.ServingContext, request.MealType);
            var completion = await _provider.CompleteAsync(
                new AiCompletionRequest(
                    _limits.VisionModel,
                    [
                        AiPromptMessage.Text("system", FitnessPrompts.FoodVision()),
                        AiPromptMessage.WithImage("user", userText, dataUrl),
                    ],
                    Math.Min(1200, _limits.MaxTokens),
                    JsonObjectResponse: true),
                cancellationToken).ConfigureAwait(false);

            await _ai.AddUsageAsync(
                AiUsageRecord.Create(
                    Guid.NewGuid(),
                    scope.Value.UserId,
                    scope.Value.TenantId,
                    completion.Provider ?? _limits.Provider,
                    completion.Model ?? _limits.Model,
                    AiRequestType.FoodScan,
                    completion.InputTokens,
                    completion.OutputTokens,
                    _limits.CostPerThousandTokens,
                    _clock.UtcNow),
                cancellationToken).ConfigureAwait(false);
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            if (!completion.Succeeded)
            {
                return Result.Failure<FoodScanAnalyzeResponse>(MapFailure(completion.FailureCode));
            }

            var parsed = ParseVision(completion.Content);
            if (parsed is null)
            {
                return Result.Failure<FoodScanAnalyzeResponse>(AiErrors.InvalidOutput);
            }

            var enriched = await EnrichAsync(parsed, cancellationToken).ConfigureAwait(false);
            return Result.Success(enriched);
        }
        finally
        {
            if (tempPath is not null)
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch
                {
                    // Temporary cleanup is best-effort; do not fail the request.
                }
            }
        }
    }

    public async Task<Result<IReadOnlyList<NutritionLogResponse>>> Handle(ConfirmFoodScanCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionManage, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<IReadOnlyList<NutritionLogResponse>>(scope.Error);
        }

        var saved = new List<NutritionLogResponse>();
        for (var index = 0; index < request.Items.Count; index++)
        {
            var item = request.Items[index];
            var clientId = string.IsNullOrWhiteSpace(request.ClientRequestId)
                ? null
                : $"{request.ClientRequestId.Trim()}:{index}";

            if (clientId is not null)
            {
                var existing = await _nutrition.FindLogByClientRequestAsync(scope.Value.TenantId, scope.Value.UserId, clientId, cancellationToken).ConfigureAwait(false);
                if (existing is not null)
                {
                    saved.Add(NutritionLogHandler.Map(existing));
                    continue;
                }
            }

            var quantity = item.WeightGrams is > 0 ? item.WeightGrams.Value : item.Quantity;
            var unit = item.WeightGrams is > 0 ? "g" : item.Unit;
            var log = NutritionLog.Create(
                Guid.NewGuid(),
                scope.Value.UserId,
                scope.Value.TenantId,
                request.LogDate,
                request.MealType,
                item.FoodName.Trim(),
                quantity,
                unit,
                item.Calories,
                item.Protein,
                item.Carbohydrates,
                item.Fat,
                _clock.UtcNow,
                NutritionLogSource.FoodScan,
                item.Notes,
                clientId);
            await _nutrition.AddLogAsync(log, cancellationToken).ConfigureAwait(false);
            saved.Add(NutritionLogHandler.Map(log));
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success<IReadOnlyList<NutritionLogResponse>>(saved);
    }

    private async Task<FoodScanAnalyzeResponse> EnrichAsync(VisionPayload parsed, CancellationToken cancellationToken)
    {
        var foods = new List<FoodScanCandidateResponse>();
        decimal totalCalories = 0, totalProtein = 0, totalCarbs = 0, totalFat = 0;
        var anyCatalogue = false;

        foreach (var detected in parsed.DetectedFoods ?? [])
        {
            var name = detected.Name?.Trim() ?? "Unknown food";
            var (exact, candidates) = await FoodCatalogueMatcher.MatchAsync(_nutrition, name, detected.Preparation, cancellationToken).ConfigureAwait(false);
            var candidateResponses = candidates.Select(MapFood).ToArray();
            var weight = detected.EstimatedWeightGrams is > 0
                ? detected.EstimatedWeightGrams
                : exact?.DefaultServingGrams;
            decimal? calories = null, protein = null, carbs = null, fat = null;
            var fromCatalogue = false;
            var matched = exact;
            var matchStatus = "Unmatched";

            if (exact is not null)
            {
                matchStatus = "Matched";
                fromCatalogue = true;
                anyCatalogue = true;
                var grams = weight ?? exact.DefaultServingGrams;
                var macros = NutritionMath.ScaleMacros(
                    exact.CaloriesPer100g,
                    exact.ProteinPer100g,
                    exact.CarbohydratesPer100g,
                    exact.FatPer100g,
                    grams,
                    100m);
                calories = macros.Calories;
                protein = macros.Protein;
                carbs = macros.Carbs;
                fat = macros.Fat;
                totalCalories += macros.Calories;
                totalProtein += macros.Protein;
                totalCarbs += macros.Carbs;
                totalFat += macros.Fat;
            }
            else if (candidates.Count > 0)
            {
                matchStatus = "Ambiguous";
            }

            foods.Add(new FoodScanCandidateResponse(
                name,
                detected.Preparation,
                detected.FoodCategory,
                detected.EstimatedQuantity <= 0 ? 1 : detected.EstimatedQuantity,
                string.IsNullOrWhiteSpace(detected.Unit) ? (exact?.DefaultUnit ?? "g") : detected.Unit,
                weight,
                string.IsNullOrWhiteSpace(detected.ConfidenceLevel) ? "Medium" : detected.ConfidenceLevel,
                detected.RequiresConfirmation ?? true,
                detected.Notes,
                matchStatus,
                matched?.Id,
                matched?.Name,
                candidateResponses,
                calories,
                protein,
                carbs,
                fat,
                fromCatalogue));
        }

        var clarifications = (parsed.ClarificationQuestions ?? [])
            .Select(item => new FoodScanClarificationResponse(item.Question ?? string.Empty, item.RelatedFoodIndex))
            .Where(item => !string.IsNullOrWhiteSpace(item.Question))
            .ToArray();
        var notes = new List<string>(parsed.GeneralNotes ?? []);
        notes.Add("Nutrition values are estimates until your entries are confirmed.");
        if (!anyCatalogue && foods.Count > 0)
        {
            notes.Add("Some foods need a catalogue match or manual macros before logging.");
        }

        var status = string.IsNullOrWhiteSpace(parsed.AnalysisStatus)
            ? (foods.Count == 0 ? "NoFoodDetected" : "Success")
            : parsed.AnalysisStatus;

        return new FoodScanAnalyzeResponse(
            status,
            foods,
            parsed.ClarificationRequired || clarifications.Length > 0,
            clarifications,
            notes.Distinct().ToArray(),
            anyCatalogue ? NutritionMath.Round(totalCalories) : null,
            anyCatalogue ? NutritionMath.Round(totalProtein) : null,
            anyCatalogue ? NutritionMath.Round(totalCarbs) : null,
            anyCatalogue ? NutritionMath.Round(totalFat) : null);
    }

    private static FoodCatalogueItemResponse MapFood(FoodCatalogueItem food) =>
        new(food.Id, food.Name, food.Category, food.Preparation, food.DefaultUnit, food.DefaultServingGrams, food.CaloriesPer100g, food.ProteinPer100g, food.CarbohydratesPer100g, food.FatPer100g);

    private static string BuildUserPrompt(string? notes, string? servingContext, MealType? mealType)
    {
        var parts = new List<string> { "Identify the foods in this photograph and return the JSON schema from the system prompt." };
        if (mealType is MealType meal)
        {
            parts.Add($"Meal context: {meal}.");
        }

        if (!string.IsNullOrWhiteSpace(servingContext))
        {
            parts.Add($"Serving context: {servingContext.Trim()}.");
        }

        if (!string.IsNullOrWhiteSpace(notes))
        {
            parts.Add($"Member notes: {notes.Trim()}.");
        }

        return string.Join(' ', parts);
    }

    private static Error MapFailure(string code) =>
        code switch
        {
            "quota" => AiErrors.Quota,
            "invalid" => AiErrors.InvalidOutput,
            "vision_unsupported" => AiErrors.VisionUnsupported,
            "invalid_image" => AiErrors.InvalidImage,
            _ => AiErrors.Unavailable,
        };

    private static VisionPayload? ParseVision(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        var json = content.Trim();
        var start = json.IndexOf('{');
        var end = json.LastIndexOf('}');
        if (start < 0 || end <= start)
        {
            return null;
        }

        json = json[start..(end + 1)];
        try
        {
            return JsonSerializer.Deserialize<VisionPayload>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed class VisionPayload
    {
        public string? AnalysisStatus { get; set; }
        public List<VisionFood>? DetectedFoods { get; set; }
        public bool ClarificationRequired { get; set; }
        public List<VisionClarification>? ClarificationQuestions { get; set; }
        public List<string>? GeneralNotes { get; set; }
    }

    private sealed class VisionFood
    {
        public string? Name { get; set; }
        public string? FoodCategory { get; set; }
        public string? Preparation { get; set; }
        public decimal EstimatedQuantity { get; set; }
        public string? Unit { get; set; }
        public decimal? EstimatedWeightGrams { get; set; }
        public string? ConfidenceLevel { get; set; }
        public bool? RequiresConfirmation { get; set; }
        public string? Notes { get; set; }
    }

    private sealed class VisionClarification
    {
        public string? Question { get; set; }
        public int? RelatedFoodIndex { get; set; }
    }
}
