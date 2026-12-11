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

public sealed record CreateWaterLogCommand(DateOnly LogDate, int AmountMillilitres) : IRequest<Result<WaterLogResponse>>;

public sealed class CreateWaterLogCommandValidator : AbstractValidator<CreateWaterLogCommand>
{
    public CreateWaterLogCommandValidator() => RuleFor(command => command.AmountMillilitres).InclusiveBetween(1, 5000);
}

public sealed record DeleteWaterLogCommand(Guid Id) : IRequest<Result>;

public sealed record ListWaterLogsQuery(DateOnly Date) : IRequest<Result<NutritionWaterSummaryResponse>>;

public sealed record SetHabitLogCommand(Guid HabitId, DateOnly LogDate, bool IsCompleted) : IRequest<Result<NutritionHabitStatusResponse>>;

public sealed record ListHabitsQuery(DateOnly Date) : IRequest<Result<IReadOnlyList<NutritionHabitStatusResponse>>>;

public sealed record ListRecipesQuery(string? Search, string? Tag, int Page, int PageSize) : IRequest<Result<PageResult<RecipeListItemResponse>>>;

public sealed record GetRecipeQuery(Guid Id) : IRequest<Result<RecipeDetailResponse>>;

public sealed record ToggleRecipeFavoriteCommand(Guid RecipeId, bool IsFavorite) : IRequest<Result>;

public sealed record LogRecipeCommand(Guid RecipeId, DateOnly LogDate, MealType MealType, decimal Servings, string? ClientRequestId) : IRequest<Result<NutritionLogResponse>>;

public sealed class LogRecipeCommandValidator : AbstractValidator<LogRecipeCommand>
{
    public LogRecipeCommandValidator() => RuleFor(command => command.Servings).InclusiveBetween(0.25m, 20m);
}

public sealed record GetNutritionProgressQuery(DateOnly From, DateOnly To) : IRequest<Result<NutritionProgressResponse>>;

public sealed record SyncNutritionFromAssessmentCommand(bool ApplySuggestedTargets) : IRequest<Result<NutritionProfileResponse>>;

public sealed record SuggestNutritionTargetsQuery : IRequest<Result<SuggestedTargetsResponse>>;

public sealed class NutritionEngagementHandler :
    IRequestHandler<CreateWaterLogCommand, Result<WaterLogResponse>>,
    IRequestHandler<DeleteWaterLogCommand, Result>,
    IRequestHandler<ListWaterLogsQuery, Result<NutritionWaterSummaryResponse>>,
    IRequestHandler<SetHabitLogCommand, Result<NutritionHabitStatusResponse>>,
    IRequestHandler<ListHabitsQuery, Result<IReadOnlyList<NutritionHabitStatusResponse>>>,
    IRequestHandler<ListRecipesQuery, Result<PageResult<RecipeListItemResponse>>>,
    IRequestHandler<GetRecipeQuery, Result<RecipeDetailResponse>>,
    IRequestHandler<ToggleRecipeFavoriteCommand, Result>,
    IRequestHandler<LogRecipeCommand, Result<NutritionLogResponse>>,
    IRequestHandler<GetNutritionProgressQuery, Result<NutritionProgressResponse>>,
    IRequestHandler<SyncNutritionFromAssessmentCommand, Result<NutritionProfileResponse>>,
    IRequestHandler<SuggestNutritionTargetsQuery, Result<SuggestedTargetsResponse>>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly INutritionRepository _nutrition;
    private readonly IFitnessRepository _fitness;
    private readonly INutritionCalculationService _calculator;
    private readonly IAINutritionRecommendationService _recommendations;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public NutritionEngagementHandler(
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

    public async Task<Result<WaterLogResponse>> Handle(CreateWaterLogCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionManage, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<WaterLogResponse>(scope.Error);
        }

        var log = WaterLog.Create(Guid.NewGuid(), scope.Value.UserId, scope.Value.TenantId, request.LogDate, request.AmountMillilitres, _clock.UtcNow);
        await _nutrition.AddWaterLogAsync(log, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(new WaterLogResponse(log.Id, log.LogDate, log.AmountMillilitres, log.LoggedAt));
    }

    public async Task<Result> Handle(DeleteWaterLogCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionManage, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure(scope.Error);
        }

        var log = await _nutrition.GetWaterLogAsync(scope.Value.TenantId, scope.Value.UserId, request.Id, cancellationToken).ConfigureAwait(false);
        if (log is null)
        {
            return Result.Failure(FitnessErrors.NotFound);
        }

        log.SoftDelete(_clock.UtcNow);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    public async Task<Result<NutritionWaterSummaryResponse>> Handle(ListWaterLogsQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionRead, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<NutritionWaterSummaryResponse>(scope.Error);
        }

        var profile = await _nutrition.GetProfileAsync(scope.Value.TenantId, scope.Value.UserId, cancellationToken).ConfigureAwait(false);
        var target = profile?.WaterTargetMl ?? 3000;
        var entries = await _nutrition.ListWaterLogsAsync(scope.Value.TenantId, scope.Value.UserId, request.Date, cancellationToken).ConfigureAwait(false);
        var consumed = entries.Sum(entry => entry.AmountMillilitres);
        return Result.Success(new NutritionWaterSummaryResponse(consumed, target, Math.Max(0, target - consumed), entries.Select(entry => new WaterLogResponse(entry.Id, entry.LogDate, entry.AmountMillilitres, entry.LoggedAt)).ToArray()));
    }

    public async Task<Result<NutritionHabitStatusResponse>> Handle(SetHabitLogCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionManage, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<NutritionHabitStatusResponse>(scope.Error);
        }

        var habits = await _nutrition.ListHabitsAsync(cancellationToken).ConfigureAwait(false);
        var habit = habits.FirstOrDefault(item => item.Id == request.HabitId);
        if (habit is null)
        {
            return Result.Failure<NutritionHabitStatusResponse>(FitnessErrors.NotFound);
        }

        var log = await _nutrition.GetHabitLogAsync(scope.Value.TenantId, scope.Value.UserId, request.HabitId, request.LogDate, cancellationToken).ConfigureAwait(false);
        if (log is null)
        {
            log = NutritionHabitLog.Create(Guid.NewGuid(), scope.Value.UserId, scope.Value.TenantId, request.HabitId, request.LogDate, request.IsCompleted, _clock.UtcNow);
            await _nutrition.AddHabitLogAsync(log, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            log.SetCompleted(request.IsCompleted, _clock.UtcNow);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(new NutritionHabitStatusResponse(habit.Id, habit.Code, habit.Name, habit.Description, request.IsCompleted));
    }

    public async Task<Result<IReadOnlyList<NutritionHabitStatusResponse>>> Handle(ListHabitsQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionRead, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<IReadOnlyList<NutritionHabitStatusResponse>>(scope.Error);
        }

        var habits = await _nutrition.ListHabitsAsync(cancellationToken).ConfigureAwait(false);
        var logs = await _nutrition.ListHabitLogsAsync(scope.Value.TenantId, scope.Value.UserId, request.Date, cancellationToken).ConfigureAwait(false);
        return Result.Success<IReadOnlyList<NutritionHabitStatusResponse>>(habits.Select(habit =>
            new NutritionHabitStatusResponse(habit.Id, habit.Code, habit.Name, habit.Description, logs.FirstOrDefault(log => log.HabitId == habit.Id)?.IsCompleted == true)).ToArray());
    }

    public async Task<Result<PageResult<RecipeListItemResponse>>> Handle(ListRecipesQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionRead, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<PageResult<RecipeListItemResponse>>(scope.Error);
        }

        var page = await _nutrition.ListRecipesAsync(request.Search, request.Tag, new PageQuery(request.Page, request.PageSize), cancellationToken).ConfigureAwait(false);
        var items = new List<RecipeListItemResponse>();
        foreach (var recipe in page.Items)
        {
            var favorite = await _nutrition.IsRecipeFavoriteAsync(scope.Value.TenantId, scope.Value.UserId, recipe.Id, cancellationToken).ConfigureAwait(false);
            items.Add(new RecipeListItemResponse(recipe.Id, recipe.Name, recipe.Description, recipe.Category, recipe.Tags, recipe.PreparationTimeMinutes, recipe.CookingTimeMinutes, recipe.Servings, recipe.CaloriesPerServing, recipe.ProteinPerServing, recipe.CarbPerServing, recipe.FatPerServing, favorite));
        }

        return Result.Success(new PageResult<RecipeListItemResponse>(items, page.Page, page.PageSize, page.TotalCount));
    }

    public async Task<Result<RecipeDetailResponse>> Handle(GetRecipeQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionRead, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<RecipeDetailResponse>(scope.Error);
        }

        var recipe = await _nutrition.GetRecipeAsync(request.Id, cancellationToken).ConfigureAwait(false);
        if (recipe is null)
        {
            return Result.Failure<RecipeDetailResponse>(FitnessErrors.NotFound);
        }

        var ingredients = await _nutrition.ListRecipeIngredientsAsync(recipe.Id, cancellationToken).ConfigureAwait(false);
        var favorite = await _nutrition.IsRecipeFavoriteAsync(scope.Value.TenantId, scope.Value.UserId, recipe.Id, cancellationToken).ConfigureAwait(false);
        return Result.Success(new RecipeDetailResponse(recipe.Id, recipe.Name, recipe.Description, recipe.Category, recipe.Tags, recipe.PreparationTimeMinutes, recipe.CookingTimeMinutes, recipe.Servings, recipe.CaloriesPerServing, recipe.ProteinPerServing, recipe.CarbPerServing, recipe.FatPerServing, recipe.Instructions, favorite, ingredients.Select(item => new RecipeIngredientResponse(item.Id, item.Name, item.Quantity, item.Unit, item.DisplayOrder)).ToArray()));
    }

    public async Task<Result> Handle(ToggleRecipeFavoriteCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionManage, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure(scope.Error);
        }

        if (await _nutrition.GetRecipeAsync(request.RecipeId, cancellationToken).ConfigureAwait(false) is null)
        {
            return Result.Failure(FitnessErrors.NotFound);
        }

        if (request.IsFavorite)
        {
            if (!await _nutrition.IsRecipeFavoriteAsync(scope.Value.TenantId, scope.Value.UserId, request.RecipeId, cancellationToken).ConfigureAwait(false))
            {
                await _nutrition.AddRecipeFavoriteAsync(RecipeFavorite.Create(Guid.NewGuid(), scope.Value.UserId, scope.Value.TenantId, request.RecipeId, _clock.UtcNow), cancellationToken).ConfigureAwait(false);
            }
        }
        else
        {
            await _nutrition.RemoveRecipeFavoriteAsync(scope.Value.TenantId, scope.Value.UserId, request.RecipeId, cancellationToken).ConfigureAwait(false);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    public async Task<Result<NutritionLogResponse>> Handle(LogRecipeCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionManage, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<NutritionLogResponse>(scope.Error);
        }

        if (!string.IsNullOrWhiteSpace(request.ClientRequestId))
        {
            var existing = await _nutrition.FindLogByClientRequestAsync(scope.Value.TenantId, scope.Value.UserId, request.ClientRequestId.Trim(), cancellationToken).ConfigureAwait(false);
            if (existing is not null)
            {
                return Result.Success(NutritionLogHandler.Map(existing));
            }
        }

        var recipe = await _nutrition.GetRecipeAsync(request.RecipeId, cancellationToken).ConfigureAwait(false);
        if (recipe is null)
        {
            return Result.Failure<NutritionLogResponse>(FitnessErrors.NotFound);
        }

        var macros = NutritionMath.ScaleMacros(recipe.CaloriesPerServing, recipe.ProteinPerServing, recipe.CarbPerServing, recipe.FatPerServing, request.Servings, 1m);
        var log = NutritionLog.Create(Guid.NewGuid(), scope.Value.UserId, scope.Value.TenantId, request.LogDate, request.MealType, recipe.Name, request.Servings, "serving", macros.Calories, macros.Protein, macros.Carbs, macros.Fat, _clock.UtcNow, NutritionLogSource.Recipe, null, request.ClientRequestId);
        await _nutrition.AddLogAsync(log, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(NutritionLogHandler.Map(log));
    }

    public async Task<Result<NutritionProgressResponse>> Handle(GetNutritionProgressQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionRead, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<NutritionProgressResponse>(scope.Error);
        }

        if (request.To < request.From || request.To > request.From.AddDays(120))
        {
            return Result.Failure<NutritionProgressResponse>(Error.Validation("Nutrition.InvalidRange", "Progress range must be 1 to 120 days."));
        }

        var profile = await _nutrition.GetProfileAsync(scope.Value.TenantId, scope.Value.UserId, cancellationToken).ConfigureAwait(false);
        var calorieTarget = profile?.DailyCalorieTarget ?? 0;
        var waterTarget = profile?.WaterTargetMl ?? 3000;
        var food = await _nutrition.SummarizeRangeAsync(scope.Value.TenantId, scope.Value.UserId, request.From, request.To, cancellationToken).ConfigureAwait(false);
        var water = await _nutrition.WaterRangeAsync(scope.Value.TenantId, scope.Value.UserId, request.From, request.To, cancellationToken).ConfigureAwait(false);
        var plan = await _nutrition.GetActiveMealPlanAsync(scope.Value.TenantId, scope.Value.UserId, cancellationToken).ConfigureAwait(false);
        var plannedCount = 0;
        if (plan is not null)
        {
            plannedCount = (await _nutrition.ListPlannedMealsAsync(plan.Id, cancellationToken).ConfigureAwait(false)).Count;
        }

        var foodMap = food.ToDictionary(row => row.Date);
        var waterMap = water.ToDictionary(row => row.Date);
        var days = new List<NutritionProgressDayResponse>();
        for (var day = request.From; day <= request.To; day = day.AddDays(1))
        {
            foodMap.TryGetValue(day, out var foodDay);
            waterMap.TryGetValue(day, out var waterDay);
            days.Add(new NutritionProgressDayResponse(day, foodDay.Calories, foodDay.Protein, foodDay.Carbs, foodDay.Fat, calorieTarget, waterDay.Ml, waterTarget, foodDay.MealCount, plannedCount));
        }

        var loggedDays = days.Where(day => day.Calories > 0 || day.LoggedMealCount > 0).ToArray();
        var averageCalories = loggedDays.Length == 0 ? 0 : NutritionMath.Round(loggedDays.Average(day => day.Calories));
        var averageProtein = loggedDays.Length == 0 ? 0 : NutritionMath.Round(loggedDays.Average(day => day.Protein));
        var averageCarbs = loggedDays.Length == 0 ? 0 : NutritionMath.Round(loggedDays.Average(day => day.Carbohydrates));
        var averageFat = loggedDays.Length == 0 ? 0 : NutritionMath.Round(loggedDays.Average(day => day.Fat));
        return Result.Success(new NutritionProgressResponse(request.From, request.To, days, averageCalories, averageProtein, averageCarbs, averageFat));
    }

    public async Task<Result<SuggestedTargetsResponse>> Handle(SuggestNutritionTargetsQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionRead, FeatureCodes.AiNutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<SuggestedTargetsResponse>(AiErrors.Unavailable);
        }

        var assessment = await _fitness.GetAssessmentAsync(scope.Value.TenantId, scope.Value.UserId, cancellationToken).ConfigureAwait(false);
        var today = DateOnly.FromDateTime(_clock.UtcNow);
        var summary = _calculator.SummarizeAssessment(assessment, today);
        var goal = NutritionCalculationPolicy.MapAssessmentGoal(summary.PrimaryGoal);
        var pace = NutritionCalculationPolicy.DefaultPace(goal);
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
                goal,
                pace,
                null,
                assessment?.HealthJson,
                lifestyleWater,
                _clock.UtcNow),
            cancellationToken).ConfigureAwait(false);
        if (!result.Succeeded || result.DailyCalorieTarget is null)
        {
            return Result.Failure<SuggestedTargetsResponse>(MapRecommendationError(result));
        }

        return Result.Success(new SuggestedTargetsResponse(
            result.DailyCalorieTarget.Value,
            result.ProteinGrams ?? 0,
            result.CarbohydrateGrams ?? 0,
            result.FatGrams ?? 0,
            result.WaterTargetMl ?? 3000,
            result.AlgorithmVersion));
    }

    public async Task<Result<NutritionProfileResponse>> Handle(SyncNutritionFromAssessmentCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionManage, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<NutritionProfileResponse>(scope.Error);
        }

        var assessment = await _fitness.GetAssessmentAsync(scope.Value.TenantId, scope.Value.UserId, cancellationToken).ConfigureAwait(false);
        var today = DateOnly.FromDateTime(_clock.UtcNow);
        var summary = _calculator.SummarizeAssessment(assessment, today);
        var diet = assessment is null ? null : AssessmentWorkoutBrief.Read<AssessmentDietSection>(assessment.DietJson);
        var profile = await _nutrition.GetProfileAsync(scope.Value.TenantId, scope.Value.UserId, cancellationToken).ConfigureAwait(false);
        if (profile is null)
        {
            profile = NutritionProfile.Create(Guid.NewGuid(), scope.Value.UserId, scope.Value.TenantId);
            await _nutrition.AddProfileAsync(profile, cancellationToken).ConfigureAwait(false);
        }

        var preference = summary.DietaryPreference ?? MapPreference(diet?.DietType) ?? profile.DietaryPreference;
        var meals = summary.MealsPerDay ?? profile.MealFrequency;
        var water = profile.WaterTargetMl;
        var calories = profile.DailyCalorieTarget;
        var protein = profile.ProteinTarget;
        var carbs = profile.CarbTarget;
        var fat = profile.FatTarget;
        if (request.ApplySuggestedTargets)
        {
            var aiScope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionManage, FeatureCodes.AiNutrition, cancellationToken).ConfigureAwait(false);
            if (aiScope.IsFailure)
            {
                return Result.Failure<NutritionProfileResponse>(AiErrors.Unavailable);
            }

            var goal = NutritionCalculationPolicy.MapAssessmentGoal(summary.PrimaryGoal);
            var pace = NutritionCalculationPolicy.DefaultPace(goal);
            var lifestyleLitres = assessment is null
                ? null
                : AssessmentWorkoutBrief.Read<AssessmentLifestyleSection>(assessment.LifestyleJson)?.DailyWaterLitres;
            var lifestyleWater = lifestyleLitres is > 0 and <= 8
                ? (int?)Math.Round(lifestyleLitres.Value * 1000m, MidpointRounding.AwayFromZero)
                : null;
            var calculated = await _recommendations.RecommendAsync(
                new AiNutritionRecommendationRequest(
                    scope.Value.UserId,
                    scope.Value.TenantId,
                    summary,
                    goal,
                    pace,
                    null,
                    assessment?.HealthJson,
                    lifestyleWater,
                    _clock.UtcNow),
                cancellationToken).ConfigureAwait(false);
            if (!calculated.Succeeded || calculated.DailyCalorieTarget is null)
            {
                return Result.Failure<NutritionProfileResponse>(MapRecommendationError(calculated));
            }

            calories = calculated.DailyCalorieTarget.Value;
            protein = calculated.ProteinGrams ?? protein;
            carbs = calculated.CarbohydrateGrams ?? carbs;
            fat = calculated.FatGrams ?? fat;
            water = calculated.WaterTargetMl ?? water;
            profile.ApplyGoals(
                calories,
                protein,
                carbs,
                fat,
                preference,
                meals,
                water,
                NutritionCalculationMode.Automatic,
                goal,
                pace,
                calculated.Bmr,
                calculated.Tdee,
                calculated.CalorieAdjustment,
                calculated.RecommendedCalories,
                calculated.AlgorithmVersion,
                calculated.Explanation is null ? null : System.Text.Json.JsonSerializer.Serialize(NutritionGoalsHandler.MapCalculation(calculated).Explanation),
                null,
                _clock.UtcNow,
                summary.AssessmentFingerprint,
                calculated.ProteinGrams,
                calculated.CarbohydrateGrams,
                calculated.FatGrams,
                calculated.WaterTargetMl,
                calculated.Provider,
                calculated.Model,
                calculated.PromptVersion,
                calculated.AssessmentSnapshotJson,
                calculated.RawRecommendationJson,
                calculated.ValidatedRecommendationJson,
                calculated.ValidationStatus,
                calculated.GeneratedAt,
                _clock.UtcNow);

            var historyDay = today;
            var existingHistory = await _nutrition.GetGoalHistoryExactAsync(scope.Value.TenantId, scope.Value.UserId, historyDay, cancellationToken).ConfigureAwait(false);
            if (existingHistory is null)
            {
                await _nutrition.AddGoalHistoryAsync(
                    NutritionGoalHistory.Create(
                        Guid.NewGuid(),
                        scope.Value.UserId,
                        scope.Value.TenantId,
                        historyDay,
                        calories,
                        protein,
                        carbs,
                        fat,
                        water,
                        NutritionCalculationMode.Automatic,
                        goal,
                        pace,
                        calculated.AlgorithmVersion,
                        _clock.UtcNow),
                    cancellationToken).ConfigureAwait(false);
            }
            else
            {
                existingHistory.ReplaceTargets(calories, protein, carbs, fat, water, NutritionCalculationMode.Automatic, goal, pace, calculated.AlgorithmVersion, _clock.UtcNow);
            }
        }
        else
        {
            profile.Update(calories, protein, carbs, fat, preference, meals, water);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(NutritionProfileHandler.Map(profile));
    }

    private static Error MapRecommendationError(AiNutritionRecommendationResult result) =>
        result.FailureCode switch
        {
            "nutrition.assessment_incomplete" => NutritionErrors.AssessmentIncomplete,
            "nutrition.manual_required" => NutritionErrors.ManualRequired,
            "nutrition.invalid_pace" => NutritionErrors.InvalidPace,
            "nutrition.calorie_out_of_range" => NutritionErrors.CalorieOutOfRange,
            "nutrition.macros_infeasible" => NutritionErrors.MacrosInfeasible,
            "nutrition.macros_inconsistent" => NutritionErrors.MacrosInconsistent,
            "ai.quota" => AiErrors.Quota,
            "ai.unavailable" => AiErrors.Unavailable,
            "ai.invalid_output" => AiErrors.InvalidOutput,
            _ => NutritionErrors.CalculationFailed,
        };

    private static DietaryPreference? MapPreference(string? dietType) =>
        dietType?.Trim().ToLowerInvariant() switch
        {
            "vegetarian" or "eggetarian" => DietaryPreference.Vegetarian,
            "vegan" => DietaryPreference.Vegan,
            "nonvegetarian" or "non-vegetarian" or "pescatarian" => DietaryPreference.NonVegetarian,
            null or "" => null,
            _ => DietaryPreference.Custom,
        };
}
