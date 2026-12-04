using FluentValidation;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Fitness.Nutrition;

public sealed record GetActiveMealPlanQuery : IRequest<Result<MealPlanSummaryResponse>>;

public sealed record GenerateMealPlanCommand : IRequest<Result<MealPlanSummaryResponse>>;

public sealed record ReplacePlannedMealItemCommand(Guid ItemId, string FoodName, decimal Quantity, string Unit, decimal Calories, decimal Protein, decimal Carbohydrates, decimal Fat) : IRequest<Result<PlannedMealItemResponse>>;

public sealed class ReplacePlannedMealItemCommandValidator : AbstractValidator<ReplacePlannedMealItemCommand>
{
    public ReplacePlannedMealItemCommandValidator()
    {
        RuleFor(command => command.FoodName).NotEmpty().MaximumLength(200);
        RuleFor(command => command.Unit).NotEmpty().MaximumLength(32);
        RuleFor(command => command.Quantity).GreaterThan(0);
        RuleFor(command => command.Calories).GreaterThanOrEqualTo(0);
        RuleFor(command => command.Protein).GreaterThanOrEqualTo(0);
        RuleFor(command => command.Carbohydrates).GreaterThanOrEqualTo(0);
        RuleFor(command => command.Fat).GreaterThanOrEqualTo(0);
    }
}

public sealed record ListShoppingItemsQuery : IRequest<Result<IReadOnlyList<MealPlanShoppingItemResponse>>>;

public sealed record SetShoppingItemPurchasedCommand(Guid Id, bool IsPurchased) : IRequest<Result<MealPlanShoppingItemResponse>>;

public sealed record AddShoppingItemCommand(string Name, string QuantityLabel, string? Category) : IRequest<Result<MealPlanShoppingItemResponse>>;

public sealed class AddShoppingItemCommandValidator : AbstractValidator<AddShoppingItemCommand>
{
    public AddShoppingItemCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(200);
        RuleFor(command => command.QuantityLabel).NotEmpty().MaximumLength(64);
    }
}

public sealed record LogPlannedMealCommand(Guid PlannedMealId, DateOnly LogDate, string? ClientRequestId) : IRequest<Result<IReadOnlyList<NutritionLogResponse>>>;

public sealed class MealPlanHandler :
    IRequestHandler<GetActiveMealPlanQuery, Result<MealPlanSummaryResponse>>,
    IRequestHandler<GenerateMealPlanCommand, Result<MealPlanSummaryResponse>>,
    IRequestHandler<ReplacePlannedMealItemCommand, Result<PlannedMealItemResponse>>,
    IRequestHandler<ListShoppingItemsQuery, Result<IReadOnlyList<MealPlanShoppingItemResponse>>>,
    IRequestHandler<SetShoppingItemPurchasedCommand, Result<MealPlanShoppingItemResponse>>,
    IRequestHandler<AddShoppingItemCommand, Result<MealPlanShoppingItemResponse>>,
    IRequestHandler<LogPlannedMealCommand, Result<IReadOnlyList<NutritionLogResponse>>>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly INutritionRepository _nutrition;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public MealPlanHandler(IOperationGuard guard, ICurrentActor actor, INutritionRepository nutrition, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    {
        _guard = guard;
        _actor = actor;
        _nutrition = nutrition;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<Result<MealPlanSummaryResponse>> Handle(GetActiveMealPlanQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionRead, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<MealPlanSummaryResponse>(scope.Error);
        }

        var plan = await _nutrition.GetActiveMealPlanAsync(scope.Value.TenantId, scope.Value.UserId, cancellationToken).ConfigureAwait(false);
        if (plan is null)
        {
            return Result.Failure<MealPlanSummaryResponse>(FitnessErrors.NotFound);
        }

        return Result.Success(await MealPlanMapper.ToSummaryAsync(_nutrition, plan, cancellationToken).ConfigureAwait(false));
    }

    public async Task<Result<MealPlanSummaryResponse>> Handle(GenerateMealPlanCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionManage, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<MealPlanSummaryResponse>(scope.Error);
        }

        var profile = await _nutrition.GetProfileAsync(scope.Value.TenantId, scope.Value.UserId, cancellationToken).ConfigureAwait(false)
            ?? NutritionProfile.Create(Guid.NewGuid(), scope.Value.UserId, scope.Value.TenantId);
        if (await _nutrition.GetProfileAsync(scope.Value.TenantId, scope.Value.UserId, cancellationToken).ConfigureAwait(false) is null)
        {
            await _nutrition.AddProfileAsync(profile, cancellationToken).ConfigureAwait(false);
        }

        var templates = await _nutrition.ListTemplatesAsync(cancellationToken).ConfigureAwait(false);
        var template = templates
            .Where(item => item.DietaryPreference == profile.DietaryPreference || (profile.DietaryPreference == DietaryPreference.Custom && item.DietaryPreference == DietaryPreference.NonVegetarian))
            .OrderBy(item => Math.Abs(item.CalorieTarget - profile.DailyCalorieTarget))
            .FirstOrDefault()
            ?? templates.OrderBy(item => Math.Abs(item.CalorieTarget - profile.DailyCalorieTarget)).FirstOrDefault();
        if (template is null)
        {
            return Result.Failure<MealPlanSummaryResponse>(Error.NotFound("Nutrition.TemplateMissing", "No meal plan template is available."));
        }

        var existing = await _nutrition.GetActiveMealPlanAsync(scope.Value.TenantId, scope.Value.UserId, cancellationToken).ConfigureAwait(false);
        var today = DateOnly.FromDateTime(_clock.UtcNow);
        if (existing is not null)
        {
            existing.Archive(today);
        }

        var plan = MealPlan.Create(Guid.NewGuid(), scope.Value.UserId, scope.Value.TenantId, template.Id, template.Name, profile.DailyCalorieTarget, profile.ProteinTarget, profile.CarbTarget, profile.FatTarget, today);
        await _nutrition.AddMealPlanAsync(plan, cancellationToken).ConfigureAwait(false);

        var templateMeals = await _nutrition.ListTemplateMealsAsync(template.Id, cancellationToken).ConfigureAwait(false);
        var templateItems = await _nutrition.ListTemplateItemsAsync(templateMeals.Select(meal => meal.Id).ToArray(), cancellationToken).ConfigureAwait(false);
        var shoppingIndex = 0;
        var aggregated = new Dictionary<string, (string Name, string Label, int Order)>(StringComparer.OrdinalIgnoreCase);

        foreach (var templateMeal in templateMeals)
        {
            var meal = PlannedMeal.Create(Guid.NewGuid(), plan.Id, templateMeal.MealType, templateMeal.MealName, templateMeal.ScheduledTime, templateMeal.DisplayOrder);
            await _nutrition.AddPlannedMealAsync(meal, cancellationToken).ConfigureAwait(false);
            foreach (var item in templateItems.Where(row => row.TemplateMealId == templateMeal.Id).OrderBy(row => row.DisplayOrder))
            {
                await _nutrition.AddPlannedMealItemAsync(
                    PlannedMealItem.Create(Guid.NewGuid(), meal.Id, item.FoodName, item.Quantity, item.Unit, item.Calories, item.Protein, item.Carbohydrates, item.Fat, item.SubstitutionGroup, item.DisplayOrder),
                    cancellationToken).ConfigureAwait(false);
                var key = item.FoodName.Trim();
                if (!aggregated.ContainsKey(key))
                {
                    aggregated[key] = (item.FoodName.Trim(), $"{item.Quantity:0.##} {item.Unit}", shoppingIndex++);
                }
            }
        }

        foreach (var value in aggregated.Values)
        {
            await _nutrition.AddShoppingItemAsync(MealPlanShoppingItem.Create(Guid.NewGuid(), plan.Id, value.Name, value.Label, null, false, value.Order), cancellationToken).ConfigureAwait(false);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(await MealPlanMapper.ToSummaryAsync(_nutrition, plan, cancellationToken).ConfigureAwait(false));
    }

    public async Task<Result<PlannedMealItemResponse>> Handle(ReplacePlannedMealItemCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionManage, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<PlannedMealItemResponse>(scope.Error);
        }

        var item = await _nutrition.GetPlannedItemAsync(scope.Value.TenantId, scope.Value.UserId, request.ItemId, cancellationToken).ConfigureAwait(false);
        if (item is null)
        {
            return Result.Failure<PlannedMealItemResponse>(FitnessErrors.NotFound);
        }

        item.Replace(request.FoodName, request.Quantity, request.Unit, request.Calories, request.Protein, request.Carbohydrates, request.Fat);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(new PlannedMealItemResponse(item.Id, item.FoodName, item.Quantity, item.Unit, item.Calories, item.Protein, item.Carbohydrates, item.Fat, item.SubstitutionGroup, item.DisplayOrder));
    }

    public async Task<Result<IReadOnlyList<MealPlanShoppingItemResponse>>> Handle(ListShoppingItemsQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionRead, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<IReadOnlyList<MealPlanShoppingItemResponse>>(scope.Error);
        }

        var plan = await _nutrition.GetActiveMealPlanAsync(scope.Value.TenantId, scope.Value.UserId, cancellationToken).ConfigureAwait(false);
        if (plan is null)
        {
            return Result.Failure<IReadOnlyList<MealPlanShoppingItemResponse>>(FitnessErrors.NotFound);
        }

        var items = await _nutrition.ListShoppingItemsAsync(plan.Id, cancellationToken).ConfigureAwait(false);
        return Result.Success<IReadOnlyList<MealPlanShoppingItemResponse>>(items.Select(MapShopping).ToArray());
    }

    public async Task<Result<MealPlanShoppingItemResponse>> Handle(SetShoppingItemPurchasedCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionManage, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<MealPlanShoppingItemResponse>(scope.Error);
        }

        var item = await _nutrition.GetShoppingItemAsync(scope.Value.TenantId, scope.Value.UserId, request.Id, cancellationToken).ConfigureAwait(false);
        if (item is null)
        {
            return Result.Failure<MealPlanShoppingItemResponse>(FitnessErrors.NotFound);
        }

        item.SetPurchased(request.IsPurchased);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(MapShopping(item));
    }

    public async Task<Result<MealPlanShoppingItemResponse>> Handle(AddShoppingItemCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionManage, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<MealPlanShoppingItemResponse>(scope.Error);
        }

        var plan = await _nutrition.GetActiveMealPlanAsync(scope.Value.TenantId, scope.Value.UserId, cancellationToken).ConfigureAwait(false);
        if (plan is null)
        {
            return Result.Failure<MealPlanShoppingItemResponse>(FitnessErrors.NotFound);
        }

        var existing = await _nutrition.ListShoppingItemsAsync(plan.Id, cancellationToken).ConfigureAwait(false);
        var item = MealPlanShoppingItem.Create(Guid.NewGuid(), plan.Id, request.Name, request.QuantityLabel, request.Category, true, existing.Count + 1);
        await _nutrition.AddShoppingItemAsync(item, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(MapShopping(item));
    }

    public async Task<Result<IReadOnlyList<NutritionLogResponse>>> Handle(LogPlannedMealCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NutritionManage, FeatureCodes.Nutrition, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<IReadOnlyList<NutritionLogResponse>>(scope.Error);
        }

        var plan = await _nutrition.GetActiveMealPlanAsync(scope.Value.TenantId, scope.Value.UserId, cancellationToken).ConfigureAwait(false);
        if (plan is null)
        {
            return Result.Failure<IReadOnlyList<NutritionLogResponse>>(FitnessErrors.NotFound);
        }

        var meals = await _nutrition.ListPlannedMealsAsync(plan.Id, cancellationToken).ConfigureAwait(false);
        var meal = meals.FirstOrDefault(item => item.Id == request.PlannedMealId);
        if (meal is null)
        {
            return Result.Failure<IReadOnlyList<NutritionLogResponse>>(FitnessErrors.NotFound);
        }

        if (!string.IsNullOrWhiteSpace(request.ClientRequestId))
        {
            var existing = await _nutrition.FindLogByClientRequestAsync(scope.Value.TenantId, scope.Value.UserId, $"{request.ClientRequestId}:0", cancellationToken).ConfigureAwait(false);
            if (existing is not null)
            {
                var dayLogs = await _nutrition.ListLogsForDateAsync(scope.Value.TenantId, scope.Value.UserId, request.LogDate, cancellationToken).ConfigureAwait(false);
                return Result.Success<IReadOnlyList<NutritionLogResponse>>(dayLogs.Where(log => log.MealType == meal.MealType && log.Source == NutritionLogSource.MealPlan).Select(NutritionLogHandler.Map).ToArray());
            }
        }

        var items = await _nutrition.ListPlannedItemsAsync([meal.Id], cancellationToken).ConfigureAwait(false);
        var created = new List<NutritionLogResponse>();
        var index = 0;
        foreach (var item in items)
        {
            var clientId = string.IsNullOrWhiteSpace(request.ClientRequestId) ? null : $"{request.ClientRequestId}:{index++}";
            var log = NutritionLog.Create(Guid.NewGuid(), scope.Value.UserId, scope.Value.TenantId, request.LogDate, meal.MealType, item.FoodName, item.Quantity, item.Unit, item.Calories, item.Protein, item.Carbohydrates, item.Fat, _clock.UtcNow, NutritionLogSource.MealPlan, null, clientId);
            await _nutrition.AddLogAsync(log, cancellationToken).ConfigureAwait(false);
            created.Add(NutritionLogHandler.Map(log));
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success<IReadOnlyList<NutritionLogResponse>>(created);
    }

    private static MealPlanShoppingItemResponse MapShopping(MealPlanShoppingItem item) =>
        new(item.Id, item.Name, item.QuantityLabel, item.Category, item.IsPurchased, item.IsManual, item.DisplayOrder);
}

internal static class MealPlanMapper
{
    public static async Task<MealPlanSummaryResponse> ToSummaryAsync(INutritionRepository nutrition, MealPlan plan, CancellationToken cancellationToken)
    {
        var meals = await nutrition.ListPlannedMealsAsync(plan.Id, cancellationToken).ConfigureAwait(false);
        var items = await nutrition.ListPlannedItemsAsync(meals.Select(meal => meal.Id).ToArray(), cancellationToken).ConfigureAwait(false);
        var mappedMeals = meals.Select(meal =>
        {
            var mealItems = items.Where(item => item.PlannedMealId == meal.Id).Select(item =>
                new PlannedMealItemResponse(item.Id, item.FoodName, item.Quantity, item.Unit, item.Calories, item.Protein, item.Carbohydrates, item.Fat, item.SubstitutionGroup, item.DisplayOrder)).ToArray();
            return new PlannedMealResponse(
                meal.Id,
                meal.MealType,
                meal.MealName,
                meal.ScheduledTime,
                meal.DisplayOrder,
                mealItems.Sum(item => item.Calories),
                mealItems.Sum(item => item.Protein),
                mealItems.Sum(item => item.Carbohydrates),
                mealItems.Sum(item => item.Fat),
                mealItems);
        }).ToArray();
        return new MealPlanSummaryResponse(plan.Id, plan.Name, plan.CalorieTarget, plan.ProteinTarget, plan.CarbTarget, plan.FatTarget, plan.StartDate, mappedMeals);
    }
}
