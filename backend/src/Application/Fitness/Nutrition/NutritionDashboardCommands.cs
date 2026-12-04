using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Fitness.Nutrition;

public sealed record GetNutritionDashboardQuery(DateOnly Date) : IRequest<Result<NutritionDashboardResponse>>;

public sealed record SearchFoodsQuery(string? Term, int Page, int PageSize) : IRequest<Result<FoodSearchPageResponse>>;

public sealed record LookupBarcodeQuery(string Code) : IRequest<Result>;

public sealed class NutritionDashboardHandler :
    IRequestHandler<GetNutritionDashboardQuery, Result<NutritionDashboardResponse>>,
    IRequestHandler<SearchFoodsQuery, Result<FoodSearchPageResponse>>,
    IRequestHandler<LookupBarcodeQuery, Result>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly INutritionRepository _nutrition;

    public NutritionDashboardHandler(IOperationGuard guard, ICurrentActor actor, INutritionRepository nutrition)
    {
        _guard = guard;
        _actor = actor;
        _nutrition = nutrition;
    }

    public async Task<Result<NutritionDashboardResponse>> Handle(GetNutritionDashboardQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionRead, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<NutritionDashboardResponse>(scope.Error);
        }

        var tenantId = scope.Value.TenantId;
        var userId = scope.Value.UserId;
        var summary = await _nutrition.SummarizeDayAsync(tenantId, userId, request.Date, cancellationToken).ConfigureAwait(false);
        var logs = await _nutrition.ListLogsForDateAsync(tenantId, userId, request.Date, cancellationToken).ConfigureAwait(false);
        var profile = await _nutrition.GetProfileAsync(tenantId, userId, cancellationToken).ConfigureAwait(false);
        var waterTarget = profile?.WaterTargetMl ?? 3000;
        var waterEntries = await _nutrition.ListWaterLogsAsync(tenantId, userId, request.Date, cancellationToken).ConfigureAwait(false);
        var waterConsumed = waterEntries.Sum(entry => entry.AmountMillilitres);
        var habits = await _nutrition.ListHabitsAsync(cancellationToken).ConfigureAwait(false);
        var habitLogs = await _nutrition.ListHabitLogsAsync(tenantId, userId, request.Date, cancellationToken).ConfigureAwait(false);
        var habitStatuses = habits.Select(habit =>
        {
            var completed = habitLogs.FirstOrDefault(log => log.HabitId == habit.Id)?.IsCompleted == true;
            return new NutritionHabitStatusResponse(habit.Id, habit.Code, habit.Name, habit.Description, completed);
        }).ToArray();

        MealPlanSummaryResponse? planResponse = null;
        var plannedByMeal = new Dictionary<MealType, decimal>();
        var active = await _nutrition.GetActiveMealPlanAsync(tenantId, userId, cancellationToken).ConfigureAwait(false);
        if (active is not null)
        {
            planResponse = await MealPlanMapper.ToSummaryAsync(_nutrition, active, cancellationToken).ConfigureAwait(false);
            foreach (var meal in planResponse.Meals)
            {
                plannedByMeal[meal.MealType] = meal.Calories;
            }
        }

        var mealOrder = new[] { MealType.Breakfast, MealType.MidMorning, MealType.Lunch, MealType.EveningSnack, MealType.Dinner, MealType.Snack };
        var mealGroups = mealOrder.Select(mealType =>
        {
            var mealLogs = logs.Where(log => log.MealType == mealType).Select(NutritionLogHandler.Map).ToArray();
            var planned = plannedByMeal.TryGetValue(mealType, out var value) ? value : (decimal?)null;
            return new NutritionMealGroupResponse(mealType, mealLogs.Sum(log => log.Calories), planned, mealLogs.Length, planned.HasValue, mealLogs);
        }).Where(group => group.LoggedItemCount > 0 || group.HasPlan).ToArray();

        var insights = BuildInsights(summary, waterConsumed, waterTarget, mealGroups, habitStatuses);
        var water = new NutritionWaterSummaryResponse(waterConsumed, waterTarget, Math.Max(0, waterTarget - waterConsumed), waterEntries.Select(entry => new WaterLogResponse(entry.Id, entry.LogDate, entry.AmountMillilitres, entry.LoggedAt)).ToArray());
        return Result.Success(new NutritionDashboardResponse(request.Date, summary, water, mealGroups, habitStatuses, insights, planResponse));
    }

    public async Task<Result<FoodSearchPageResponse>> Handle(SearchFoodsQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionRead, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<FoodSearchPageResponse>(scope.Error);
        }

        var page = await _nutrition.SearchFoodsAsync(request.Term, new Application.Gym.PageQuery(request.Page, request.PageSize), cancellationToken).ConfigureAwait(false);
        var items = page.Items.Select(food => new FoodCatalogueItemResponse(
            food.Id,
            food.Name,
            food.Category,
            food.Preparation,
            food.DefaultUnit,
            food.DefaultServingGrams,
            food.CaloriesPer100g,
            food.ProteinPer100g,
            food.CarbohydratesPer100g,
            food.FatPer100g)).ToArray();
        var available = page.TotalCount > 0 || string.IsNullOrWhiteSpace(request.Term);
        var reason = available
            ? string.Empty
            : "No matching foods found. Try another search or use Quick Add.";
        return Result.Success(new FoodSearchPageResponse(true, reason, items, page.Page, page.PageSize, page.TotalCount));
    }

    public async Task<Result> Handle(LookupBarcodeQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionRead, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure(scope.Error);
        }

        return Result.Failure(Error.Validation("Nutrition.BarcodeUnavailable", "Barcode lookup is not configured. Use Quick Add instead."));
    }

    private static IReadOnlyList<NutritionInsightResponse> BuildInsights(
        NutritionSummaryResponse summary,
        int waterConsumed,
        int waterTarget,
        IReadOnlyList<NutritionMealGroupResponse> meals,
        IReadOnlyList<NutritionHabitStatusResponse> habits)
    {
        var insights = new List<NutritionInsightResponse>();
        if (summary.ProteinTarget > 0 && summary.ProteinRemaining > 0)
        {
            insights.Add(new NutritionInsightResponse("protein-remaining", $"You have {summary.ProteinRemaining:0.#} g of protein remaining."));
        }

        if (waterTarget > 0 && waterConsumed < waterTarget)
        {
            insights.Add(new NutritionInsightResponse("water-below", "Your water intake is below your daily target."));
        }

        var planned = meals.Count(meal => meal.HasPlan);
        var loggedPlanned = meals.Count(meal => meal.HasPlan && meal.LoggedItemCount > 0);
        if (planned > 0)
        {
            insights.Add(new NutritionInsightResponse("meals-logged", $"You have logged {loggedPlanned} out of {planned} planned meals."));
        }

        var incomplete = habits.Count(habit => !habit.IsCompleted);
        if (habits.Count > 0 && incomplete > 0)
        {
            insights.Add(new NutritionInsightResponse("habits-open", $"{incomplete} nutrition habit{(incomplete == 1 ? string.Empty : "s")} still open today."));
        }

        return insights;
    }
}
