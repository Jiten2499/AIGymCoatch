using LifeFitAI.Api.Contracts;
using LifeFitAI.Api.Endpoints;
using LifeFitAI.Application.Fitness;
using LifeFitAI.Application.Fitness.Nutrition;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LifeFitAI.Api.Controllers;

[Authorize]
public sealed class NutritionController : ApiControllerBase
{
    public NutritionController(MediatR.ISender sender) : base(sender)
    {
    }

    [HttpGet("nutrition/profile")]
    [RequiresPermission(PermissionCodes.NutritionRead)]
    public async Task<IActionResult> GetProfile(CancellationToken cancellationToken) =>
        (await Sender.Send(new GetNutritionProfileQuery(), cancellationToken)).ToActionResult();

    [HttpPut("nutrition/profile")]
    [RequiresPermission(PermissionCodes.NutritionManage)]
    public async Task<IActionResult> SaveProfile(SaveNutritionProfileRequest request, CancellationToken cancellationToken) =>
        (await Sender.Send(new SaveNutritionProfileCommand(request.DailyCalorieTarget, request.ProteinTarget, request.CarbTarget, request.FatTarget, request.DietaryPreference, request.MealFrequency, request.WaterTargetMl), cancellationToken)).ToActionResult();

    [HttpGet("nutrition/goals")]
    [RequiresPermission(PermissionCodes.NutritionRead)]
    public async Task<IActionResult> GetGoals(CancellationToken cancellationToken) =>
        (await Sender.Send(new GetNutritionGoalsQuery(), cancellationToken)).ToActionResult();

    [HttpPost("nutrition/goals/calculate")]
    [RequiresPermission(PermissionCodes.NutritionRead)]
    public async Task<IActionResult> CalculateGoals(CalculateNutritionGoalsRequest request, CancellationToken cancellationToken) =>
        (await Sender.Send(new CalculateNutritionGoalsCommand(request.Goal, request.Pace, request.CalorieOverride), cancellationToken)).ToActionResult();

    [HttpPut("nutrition/goals")]
    [RequiresPermission(PermissionCodes.NutritionManage)]
    public async Task<IActionResult> SaveGoals(SaveNutritionGoalsRequest request, CancellationToken cancellationToken) =>
        (await Sender.Send(new SaveNutritionGoalsCommand(
            request.CalculationMode,
            request.NutritionGoal,
            request.GoalPace,
            request.DailyCalorieTarget,
            request.ProteinTarget,
            request.CarbTarget,
            request.FatTarget,
            request.WaterTargetMl,
            request.MealFrequency,
            request.DietaryPreference,
            request.ManualOverrideFields,
            request.Bmr,
            request.Tdee,
            request.CalorieAdjustment,
            request.RecommendedCalories,
            request.CalculationAlgorithmVersion,
            request.Explanation,
            request.AssessmentFingerprint,
            request.RecommendedProteinGrams,
            request.RecommendedCarbGrams,
            request.RecommendedFatGrams,
            request.RecommendedWaterMl,
            request.AiProvider,
            request.AiModel,
            request.AiPromptVersion,
            request.AiAssessmentSnapshotJson,
            request.AiRawRecommendationJson,
            request.AiValidatedRecommendationJson,
            request.AiValidationStatus,
            request.AiGeneratedAt), cancellationToken)).ToActionResult();

    [HttpPost("nutrition/profile/sync-assessment")]
    [RequiresPermission(PermissionCodes.NutritionManage)]
    public async Task<IActionResult> SyncAssessment([FromQuery] bool applySuggestedTargets, CancellationToken cancellationToken) =>
        (await Sender.Send(new SyncNutritionFromAssessmentCommand(applySuggestedTargets), cancellationToken)).ToActionResult();

    [HttpGet("nutrition/profile/suggested-targets")]
    [RequiresPermission(PermissionCodes.NutritionRead)]
    public async Task<IActionResult> SuggestedTargets(CancellationToken cancellationToken) =>
        (await Sender.Send(new SuggestNutritionTargetsQuery(), cancellationToken)).ToActionResult();

    [HttpGet("nutrition/logs")]
    [RequiresPermission(PermissionCodes.NutritionRead)]
    public async Task<IActionResult> Logs(DateOnly? date, int? page, int? pageSize, CancellationToken cancellationToken) =>
        (await Sender.Send(new ListNutritionLogsQuery(date, page ?? 1, pageSize ?? 20), cancellationToken)).ToActionResult();

    [HttpPost("nutrition/logs")]
    [RequiresPermission(PermissionCodes.NutritionManage)]
    public async Task<IActionResult> CreateLog(CreateNutritionLogRequest request, CancellationToken cancellationToken) =>
        (await Sender.Send(new CreateNutritionLogCommand(request.LogDate, request.MealType, request.FoodName, request.Quantity, request.Unit, request.Calories, request.Protein, request.Carbohydrates, request.Fat, request.Source ?? NutritionLogSource.QuickAdd, request.Notes, request.ClientRequestId), cancellationToken)).ToActionResult();

    [HttpPut("nutrition/logs/{id:guid}")]
    [RequiresPermission(PermissionCodes.NutritionManage)]
    public async Task<IActionResult> UpdateLog(Guid id, UpdateNutritionLogRequest request, CancellationToken cancellationToken) =>
        (await Sender.Send(new UpdateNutritionLogCommand(id, request.MealType, request.FoodName, request.Quantity, request.Unit, request.Calories, request.Protein, request.Carbohydrates, request.Fat, request.Notes), cancellationToken)).ToActionResult();

    [HttpDelete("nutrition/logs/{id:guid}")]
    [RequiresPermission(PermissionCodes.NutritionManage)]
    public async Task<IActionResult> DeleteLog(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new DeleteNutritionLogCommand(id), cancellationToken)).ToActionResult();

    [HttpGet("nutrition/summary")]
    [RequiresPermission(PermissionCodes.NutritionRead)]
    public async Task<IActionResult> Summary(DateOnly date, CancellationToken cancellationToken) =>
        (await Sender.Send(new GetNutritionSummaryQuery(date), cancellationToken)).ToActionResult();

    [HttpGet("nutrition/dashboard")]
    [RequiresPermission(PermissionCodes.NutritionRead)]
    public async Task<IActionResult> Dashboard(DateOnly date, CancellationToken cancellationToken) =>
        (await Sender.Send(new GetNutritionDashboardQuery(date), cancellationToken)).ToActionResult();

    [HttpGet("nutrition/foods/search")]
    [RequiresPermission(PermissionCodes.NutritionRead)]
    public async Task<IActionResult> SearchFoods(string? term, int? page, int? pageSize, CancellationToken cancellationToken) =>
        (await Sender.Send(new SearchFoodsQuery(term, page ?? 1, pageSize ?? 20), cancellationToken)).ToActionResult();

    [HttpGet("nutrition/foods/barcode/{code}")]
    [RequiresPermission(PermissionCodes.NutritionRead)]
    public async Task<IActionResult> Barcode(string code, CancellationToken cancellationToken) =>
        (await Sender.Send(new LookupBarcodeQuery(code), cancellationToken)).ToActionResult();

    [HttpGet("nutrition/meal-plans/active")]
    [RequiresPermission(PermissionCodes.NutritionRead)]
    public async Task<IActionResult> ActiveMealPlan(CancellationToken cancellationToken) =>
        (await Sender.Send(new GetActiveMealPlanQuery(), cancellationToken)).ToActionResult();

    [HttpPost("nutrition/meal-plans/generate")]
    [RequiresPermission(PermissionCodes.NutritionManage)]
    public async Task<IActionResult> GenerateMealPlan(CancellationToken cancellationToken) =>
        (await Sender.Send(new GenerateMealPlanCommand(), cancellationToken)).ToActionResult();

    [HttpPut("nutrition/meal-plans/items/{itemId:guid}")]
    [RequiresPermission(PermissionCodes.NutritionManage)]
    public async Task<IActionResult> ReplaceItem(Guid itemId, ReplacePlannedMealItemRequest request, CancellationToken cancellationToken) =>
        (await Sender.Send(new ReplacePlannedMealItemCommand(itemId, request.FoodName, request.Quantity, request.Unit, request.Calories, request.Protein, request.Carbohydrates, request.Fat), cancellationToken)).ToActionResult();

    [HttpPost("nutrition/meal-plans/meals/{plannedMealId:guid}/log")]
    [RequiresPermission(PermissionCodes.NutritionManage)]
    public async Task<IActionResult> LogPlannedMeal(Guid plannedMealId, LogPlannedMealRequest request, CancellationToken cancellationToken) =>
        (await Sender.Send(new LogPlannedMealCommand(plannedMealId, request.LogDate, request.ClientRequestId), cancellationToken)).ToActionResult();

    [HttpGet("nutrition/meal-plans/shopping-list")]
    [RequiresPermission(PermissionCodes.NutritionRead)]
    public async Task<IActionResult> ShoppingList(CancellationToken cancellationToken) =>
        (await Sender.Send(new ListShoppingItemsQuery(), cancellationToken)).ToActionResult();

    [HttpPost("nutrition/meal-plans/shopping-list")]
    [RequiresPermission(PermissionCodes.NutritionManage)]
    public async Task<IActionResult> AddShoppingItem(AddShoppingItemRequest request, CancellationToken cancellationToken) =>
        (await Sender.Send(new AddShoppingItemCommand(request.Name, request.QuantityLabel, request.Category), cancellationToken)).ToActionResult();

    [HttpPut("nutrition/meal-plans/shopping-list/{id:guid}")]
    [RequiresPermission(PermissionCodes.NutritionManage)]
    public async Task<IActionResult> SetShoppingPurchased(Guid id, SetShoppingPurchasedRequest request, CancellationToken cancellationToken) =>
        (await Sender.Send(new SetShoppingItemPurchasedCommand(id, request.IsPurchased), cancellationToken)).ToActionResult();

    [HttpGet("nutrition/water-logs")]
    [RequiresPermission(PermissionCodes.NutritionRead)]
    public async Task<IActionResult> WaterLogs(DateOnly date, CancellationToken cancellationToken) =>
        (await Sender.Send(new ListWaterLogsQuery(date), cancellationToken)).ToActionResult();

    [HttpPost("nutrition/water-logs")]
    [RequiresPermission(PermissionCodes.NutritionManage)]
    public async Task<IActionResult> CreateWater(CreateWaterLogRequest request, CancellationToken cancellationToken) =>
        (await Sender.Send(new CreateWaterLogCommand(request.LogDate, request.AmountMillilitres), cancellationToken)).ToActionResult();

    [HttpDelete("nutrition/water-logs/{id:guid}")]
    [RequiresPermission(PermissionCodes.NutritionManage)]
    public async Task<IActionResult> DeleteWater(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new DeleteWaterLogCommand(id), cancellationToken)).ToActionResult();

    [HttpGet("nutrition/habits")]
    [RequiresPermission(PermissionCodes.NutritionRead)]
    public async Task<IActionResult> Habits(DateOnly date, CancellationToken cancellationToken) =>
        (await Sender.Send(new ListHabitsQuery(date), cancellationToken)).ToActionResult();

    [HttpPut("nutrition/habits/{habitId:guid}")]
    [RequiresPermission(PermissionCodes.NutritionManage)]
    public async Task<IActionResult> SetHabit(Guid habitId, SetHabitRequest request, CancellationToken cancellationToken) =>
        (await Sender.Send(new SetHabitLogCommand(habitId, request.LogDate, request.IsCompleted), cancellationToken)).ToActionResult();

    [HttpGet("nutrition/recipes")]
    [RequiresPermission(PermissionCodes.NutritionRead)]
    public async Task<IActionResult> Recipes(string? search, string? tag, int? page, int? pageSize, CancellationToken cancellationToken) =>
        (await Sender.Send(new ListRecipesQuery(search, tag, page ?? 1, pageSize ?? 20), cancellationToken)).ToActionResult();

    [HttpGet("nutrition/recipes/{id:guid}")]
    [RequiresPermission(PermissionCodes.NutritionRead)]
    public async Task<IActionResult> Recipe(Guid id, CancellationToken cancellationToken) =>
        (await Sender.Send(new GetRecipeQuery(id), cancellationToken)).ToActionResult();

    [HttpPut("nutrition/recipes/{id:guid}/favorite")]
    [RequiresPermission(PermissionCodes.NutritionManage)]
    public async Task<IActionResult> Favorite(Guid id, ToggleFavoriteRequest request, CancellationToken cancellationToken) =>
        (await Sender.Send(new ToggleRecipeFavoriteCommand(id, request.IsFavorite), cancellationToken)).ToActionResult();

    [HttpPost("nutrition/recipes/{id:guid}/log")]
    [RequiresPermission(PermissionCodes.NutritionManage)]
    public async Task<IActionResult> LogRecipe(Guid id, LogRecipeRequest request, CancellationToken cancellationToken) =>
        (await Sender.Send(new LogRecipeCommand(id, request.LogDate, request.MealType, request.Servings, request.ClientRequestId), cancellationToken)).ToActionResult();

    [HttpGet("nutrition/progress")]
    [RequiresPermission(PermissionCodes.NutritionRead)]
    public async Task<IActionResult> Progress(DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        (await Sender.Send(new GetNutritionProgressQuery(from, to), cancellationToken)).ToActionResult();

    [HttpPost("nutrition/food-scan/analyze")]
    [RequiresPermission(PermissionCodes.NutritionManage)]
    [EnableRateLimiting("ai")]
    [RequestSizeLimit(FoodImageValidator.MaxBytes + 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = FoodImageValidator.MaxBytes + 1024)]
    public async Task<IActionResult> AnalyzeFoodScan(IFormFile? image, [FromForm] string? mealType, [FromForm] string? memberNotes, [FromForm] string? servingContext, CancellationToken cancellationToken)
    {
        if (image is null || image.Length <= 0)
        {
            return Problem(detail: AiErrors.InvalidImage.Description, statusCode: StatusCodes.Status400BadRequest, title: AiErrors.InvalidImage.Code);
        }

        await using var stream = image.OpenReadStream();
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory, cancellationToken);
        MealType? parsedMeal = null;
        if (!string.IsNullOrWhiteSpace(mealType) && Enum.TryParse<MealType>(mealType, true, out var meal))
        {
            parsedMeal = meal;
        }

        return (await Sender.Send(new AnalyzeFoodScanCommand(memory.ToArray(), image.ContentType, parsedMeal, memberNotes, servingContext), cancellationToken)).ToActionResult();
    }

    [HttpPost("nutrition/food-scan/confirm")]
    [RequiresPermission(PermissionCodes.NutritionManage)]
    public async Task<IActionResult> ConfirmFoodScan(FoodScanConfirmRequest request, CancellationToken cancellationToken) =>
        (await Sender.Send(new ConfirmFoodScanCommand(request.LogDate, request.MealType, request.ClientRequestId, request.Items), cancellationToken)).ToActionResult();
}
