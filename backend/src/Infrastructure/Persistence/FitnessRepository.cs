using LifeFitAI.Application.Fitness;
using LifeFitAI.Application.Fitness.Nutrition;
using LifeFitAI.Application.Gym;
using LifeFitAI.Domain.Fitness;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Infrastructure.Persistence;

public sealed class FitnessRepository : IFitnessRepository
{
    private readonly ApplicationDbContext _db;

    public FitnessRepository(ApplicationDbContext db) => _db = db;

    public Task<FitnessProfile?> GetProfileAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken) =>
        _db.FitnessProfiles.FirstOrDefaultAsync(profile => profile.TenantId == tenantId && profile.UserId == userId, cancellationToken);

    public Task AddProfileAsync(FitnessProfile profile, CancellationToken cancellationToken) =>
        _db.FitnessProfiles.AddAsync(profile, cancellationToken).AsTask();

    public async Task<IReadOnlyList<FitnessGoal>> ListGoalsAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken) =>
        await _db.FitnessGoals.AsNoTracking().Where(goal => goal.TenantId == tenantId && goal.UserId == userId).OrderByDescending(goal => goal.StartDate).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<FitnessGoal>> ListActiveGoalsAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken) =>
        await _db.FitnessGoals.Where(goal => goal.TenantId == tenantId && goal.UserId == userId && goal.Status == GoalStatus.Active).ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task<FitnessGoal?> GetGoalAsync(Guid tenantId, Guid userId, Guid id, CancellationToken cancellationToken) =>
        _db.FitnessGoals.FirstOrDefaultAsync(goal => goal.TenantId == tenantId && goal.UserId == userId && goal.Id == id, cancellationToken);

    public Task AddGoalAsync(FitnessGoal goal, CancellationToken cancellationToken) =>
        _db.FitnessGoals.AddAsync(goal, cancellationToken).AsTask();

    public async Task<PageResult<Exercise>> ListExercisesAsync(Guid tenantId, string? search, PageQuery page, CancellationToken cancellationToken)
    {
        var query = _db.Exercises.AsNoTracking().Where(exercise => exercise.IsActive && (exercise.TenantId == null || exercise.TenantId == tenantId));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(exercise => exercise.Name.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query.OrderBy(exercise => exercise.Name).Skip(page.Skip).Take(page.NormalizedSize).ToListAsync(cancellationToken).ConfigureAwait(false);
        return new PageResult<Exercise>(items, page.NormalizedPage, page.NormalizedSize, total);
    }

    public Task<Exercise?> GetExerciseAsync(Guid tenantId, Guid id, CancellationToken cancellationToken) =>
        _db.Exercises.FirstOrDefaultAsync(exercise => exercise.Id == id && (exercise.TenantId == null || exercise.TenantId == tenantId), cancellationToken);

    public Task AddExerciseAsync(Exercise exercise, CancellationToken cancellationToken) =>
        _db.Exercises.AddAsync(exercise, cancellationToken).AsTask();

    public async Task<IReadOnlyList<ExerciseOption>> ListExerciseOptionsAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var rows = await _db.Exercises.AsNoTracking()
            .Where(exercise => exercise.IsActive && (exercise.TenantId == null || exercise.TenantId == tenantId))
            .OrderBy(exercise => exercise.Name)
            .Select(exercise => new { exercise.Id, exercise.Name, exercise.ExerciseType })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return rows.Select(exercise => new ExerciseOption(exercise.Id, exercise.Name, exercise.ExerciseType.ToString())).ToArray();
    }

    public async Task<IReadOnlyList<GenerationExercise>> ListGenerationExercisesAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var rows = await _db.Exercises.AsNoTracking()
            .Where(exercise => exercise.IsActive && (exercise.TenantId == null || exercise.TenantId == tenantId))
            .OrderBy(exercise => exercise.Name)
            .Select(exercise => new { exercise.Id, exercise.Name, exercise.ExerciseType, exercise.MuscleGroup, exercise.Equipment, exercise.Difficulty })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return rows.Select(exercise => new GenerationExercise(exercise.Id, exercise.Name, exercise.ExerciseType.ToString(), exercise.MuscleGroup.ToString(), exercise.Equipment, exercise.Difficulty.ToString())).ToArray();
    }

    public async Task<IReadOnlyList<CatalogMuscleExercise>> ListCatalogMuscleExercisesAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var exercises = await _db.Exercises.AsNoTracking()
            .Where(exercise => exercise.DeletedAt == null && exercise.IsActive && (exercise.TenantId == null || exercise.TenantId == tenantId))
            .Select(exercise => new { exercise.Id, exercise.Name, exercise.MuscleGroup, exercise.Equipment, exercise.Difficulty, exercise.ExerciseType })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var ids = exercises.Select(exercise => exercise.Id).ToArray();
        var targets = await _db.ExerciseMuscleTargets.AsNoTracking()
            .Where(target => target.DeletedAt == null && ids.Contains(target.ExerciseId))
            .Select(target => new { target.ExerciseId, target.Role, target.MuscleName })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var grouped = targets.GroupBy(target => target.ExerciseId).ToDictionary(group => group.Key, group => (IReadOnlyList<CatalogMuscleTarget>)group.Select(target => new CatalogMuscleTarget(target.Role.ToString(), target.MuscleName)).ToArray());
        return exercises
            .Select(exercise => new CatalogMuscleExercise(exercise.Id, exercise.Name, exercise.MuscleGroup.ToString(), exercise.Equipment, exercise.Difficulty.ToString(), exercise.ExerciseType.ToString(), grouped.TryGetValue(exercise.Id, out var rows) ? rows : []))
            .ToArray();
    }

    public async Task<PageResult<BodyMeasurement>> ListMeasurementsAsync(Guid tenantId, Guid userId, PageQuery page, CancellationToken cancellationToken)
    {
        var query = _db.BodyMeasurements.AsNoTracking().Where(row => row.TenantId == tenantId && row.UserId == userId);
        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query.OrderByDescending(row => row.MeasurementDate).Skip(page.Skip).Take(page.NormalizedSize).ToListAsync(cancellationToken).ConfigureAwait(false);
        return new PageResult<BodyMeasurement>(items, page.NormalizedPage, page.NormalizedSize, total);
    }

    public Task AddMeasurementAsync(BodyMeasurement measurement, CancellationToken cancellationToken) =>
        _db.BodyMeasurements.AddAsync(measurement, cancellationToken).AsTask();

    public Task AddScanAsync(BodyScanRecord scan, CancellationToken cancellationToken) =>
        _db.BodyScanRecords.AddAsync(scan, cancellationToken).AsTask();

    public Task<FitnessAssessment?> GetAssessmentAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken) =>
        _db.FitnessAssessments.FirstOrDefaultAsync(item => item.TenantId == tenantId && item.UserId == userId, cancellationToken);

    public Task AddAssessmentAsync(FitnessAssessment assessment, CancellationToken cancellationToken) =>
        _db.FitnessAssessments.AddAsync(assessment, cancellationToken).AsTask();
}

public sealed class NutritionRepository : INutritionRepository
{
    private readonly ApplicationDbContext _db;

    public NutritionRepository(ApplicationDbContext db) => _db = db;

    public Task<NutritionProfile?> GetProfileAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken) =>
        _db.NutritionProfiles.FirstOrDefaultAsync(profile => profile.TenantId == tenantId && profile.UserId == userId, cancellationToken);

    public Task AddProfileAsync(NutritionProfile profile, CancellationToken cancellationToken) =>
        _db.NutritionProfiles.AddAsync(profile, cancellationToken).AsTask();

    public Task<NutritionGoalHistory?> GetGoalHistoryForDateAsync(Guid tenantId, Guid userId, DateOnly date, CancellationToken cancellationToken) =>
        _db.NutritionGoalHistories.AsNoTracking()
            .Where(item => item.TenantId == tenantId && item.UserId == userId && item.EffectiveFrom <= date)
            .OrderByDescending(item => item.EffectiveFrom)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<NutritionGoalHistory?> GetGoalHistoryExactAsync(Guid tenantId, Guid userId, DateOnly effectiveFrom, CancellationToken cancellationToken) =>
        _db.NutritionGoalHistories.FirstOrDefaultAsync(
            item => item.TenantId == tenantId && item.UserId == userId && item.EffectiveFrom == effectiveFrom,
            cancellationToken);

    public Task AddGoalHistoryAsync(NutritionGoalHistory history, CancellationToken cancellationToken) =>
        _db.NutritionGoalHistories.AddAsync(history, cancellationToken).AsTask();

    public async Task<PageResult<NutritionLog>> ListLogsAsync(Guid tenantId, Guid userId, DateOnly? date, PageQuery page, CancellationToken cancellationToken)
    {
        var query = _db.NutritionLogs.AsNoTracking().Where(log => log.TenantId == tenantId && log.UserId == userId);
        if (date is DateOnly day)
        {
            query = query.Where(log => log.LogDate == day);
        }

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query.OrderByDescending(log => log.LogDate).ThenByDescending(log => log.CreatedAt).Skip(page.Skip).Take(page.NormalizedSize).ToListAsync(cancellationToken).ConfigureAwait(false);
        return new PageResult<NutritionLog>(items, page.NormalizedPage, page.NormalizedSize, total);
    }

    public Task<NutritionLog?> GetLogAsync(Guid tenantId, Guid userId, Guid id, CancellationToken cancellationToken) =>
        _db.NutritionLogs.FirstOrDefaultAsync(log => log.TenantId == tenantId && log.UserId == userId && log.Id == id, cancellationToken);

    public Task<NutritionLog?> FindLogByClientRequestAsync(Guid tenantId, Guid userId, string clientRequestId, CancellationToken cancellationToken) =>
        _db.NutritionLogs.FirstOrDefaultAsync(log => log.TenantId == tenantId && log.UserId == userId && log.ClientRequestId == clientRequestId, cancellationToken);

    public Task AddLogAsync(NutritionLog log, CancellationToken cancellationToken) =>
        _db.NutritionLogs.AddAsync(log, cancellationToken).AsTask();

    public async Task<IReadOnlyList<NutritionLog>> ListLogsForDateAsync(Guid tenantId, Guid userId, DateOnly date, CancellationToken cancellationToken) =>
        await _db.NutritionLogs.AsNoTracking()
            .Where(log => log.TenantId == tenantId && log.UserId == userId && log.LogDate == date)
            .OrderBy(log => log.CreatedAt)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<NutritionSummaryResponse> SummarizeDayAsync(Guid tenantId, Guid userId, DateOnly date, CancellationToken cancellationToken)
    {
        var totals = await _db.NutritionLogs.AsNoTracking()
            .Where(log => log.TenantId == tenantId && log.UserId == userId && log.LogDate == date)
            .GroupBy(_ => 1)
            .Select(group => new
            {
                Calories = group.Sum(log => log.Calories),
                Protein = group.Sum(log => log.Protein),
                Carbohydrates = group.Sum(log => log.Carbohydrates),
                Fat = group.Sum(log => log.Fat),
            })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        var profile = await _db.NutritionProfiles.AsNoTracking().FirstOrDefaultAsync(item => item.TenantId == tenantId && item.UserId == userId, cancellationToken).ConfigureAwait(false);
        var history = await _db.NutritionGoalHistories.AsNoTracking()
            .Where(item => item.TenantId == tenantId && item.UserId == userId && item.EffectiveFrom <= date)
            .OrderByDescending(item => item.EffectiveFrom)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        var calories = totals?.Calories ?? 0;
        var protein = totals?.Protein ?? 0;
        var carbs = totals?.Carbohydrates ?? 0;
        var fat = totals?.Fat ?? 0;
        var calorieTarget = history?.DailyCalorieTarget ?? profile?.DailyCalorieTarget ?? 0;
        var proteinTarget = history?.ProteinTarget ?? profile?.ProteinTarget ?? 0;
        var carbTarget = history?.CarbTarget ?? profile?.CarbTarget ?? 0;
        var fatTarget = history?.FatTarget ?? profile?.FatTarget ?? 0;
        return new NutritionSummaryResponse(
            date,
            calories,
            protein,
            carbs,
            fat,
            calorieTarget,
            proteinTarget,
            carbTarget,
            fatTarget,
            NutritionMath.RemainingOrZero(calorieTarget, calories),
            NutritionMath.ExcessOrZero(calorieTarget, calories),
            NutritionMath.RemainingOrZero(proteinTarget, protein),
            NutritionMath.RemainingOrZero(carbTarget, carbs),
            NutritionMath.RemainingOrZero(fatTarget, fat),
            NutritionMath.ProgressPercent(calorieTarget, calories));
    }

    public Task<MealPlan?> GetActiveMealPlanAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken) =>
        _db.MealPlans.FirstOrDefaultAsync(plan => plan.TenantId == tenantId && plan.UserId == userId && plan.Status == MealPlanStatus.Active, cancellationToken);

    public Task<MealPlan?> GetMealPlanAsync(Guid tenantId, Guid userId, Guid id, CancellationToken cancellationToken) =>
        _db.MealPlans.FirstOrDefaultAsync(plan => plan.TenantId == tenantId && plan.UserId == userId && plan.Id == id, cancellationToken);

    public async Task<IReadOnlyList<MealPlanTemplate>> ListTemplatesAsync(CancellationToken cancellationToken) =>
        await _db.MealPlanTemplates.AsNoTracking().Where(template => template.IsActive).OrderBy(template => template.CalorieTarget).ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task<MealPlanTemplate?> GetTemplateAsync(Guid id, CancellationToken cancellationToken) =>
        _db.MealPlanTemplates.AsNoTracking().FirstOrDefaultAsync(template => template.Id == id && template.IsActive, cancellationToken);

    public async Task<IReadOnlyList<MealPlanTemplateMeal>> ListTemplateMealsAsync(Guid templateId, CancellationToken cancellationToken) =>
        await _db.MealPlanTemplateMeals.AsNoTracking().Where(meal => meal.TemplateId == templateId).OrderBy(meal => meal.DisplayOrder).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<MealPlanTemplateItem>> ListTemplateItemsAsync(IReadOnlyList<Guid> mealIds, CancellationToken cancellationToken) =>
        await _db.MealPlanTemplateItems.AsNoTracking().Where(item => mealIds.Contains(item.TemplateMealId)).OrderBy(item => item.DisplayOrder).ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task AddMealPlanAsync(MealPlan plan, CancellationToken cancellationToken) =>
        _db.MealPlans.AddAsync(plan, cancellationToken).AsTask();

    public Task AddPlannedMealAsync(PlannedMeal meal, CancellationToken cancellationToken) =>
        _db.PlannedMeals.AddAsync(meal, cancellationToken).AsTask();

    public Task AddPlannedMealItemAsync(PlannedMealItem item, CancellationToken cancellationToken) =>
        _db.PlannedMealItems.AddAsync(item, cancellationToken).AsTask();

    public Task AddShoppingItemAsync(MealPlanShoppingItem item, CancellationToken cancellationToken) =>
        _db.MealPlanShoppingItems.AddAsync(item, cancellationToken).AsTask();

    public async Task<IReadOnlyList<PlannedMeal>> ListPlannedMealsAsync(Guid planId, CancellationToken cancellationToken) =>
        await _db.PlannedMeals.Where(meal => meal.MealPlanId == planId).OrderBy(meal => meal.DisplayOrder).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<PlannedMealItem>> ListPlannedItemsAsync(IReadOnlyList<Guid> mealIds, CancellationToken cancellationToken) =>
        await _db.PlannedMealItems.Where(item => mealIds.Contains(item.PlannedMealId)).OrderBy(item => item.DisplayOrder).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<PlannedMealItem?> GetPlannedItemAsync(Guid tenantId, Guid userId, Guid itemId, CancellationToken cancellationToken)
    {
        return await (
            from item in _db.PlannedMealItems
            join meal in _db.PlannedMeals on item.PlannedMealId equals meal.Id
            join plan in _db.MealPlans on meal.MealPlanId equals plan.Id
            where item.Id == itemId && plan.TenantId == tenantId && plan.UserId == userId
            select item).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<MealPlanShoppingItem>> ListShoppingItemsAsync(Guid planId, CancellationToken cancellationToken) =>
        await _db.MealPlanShoppingItems.Where(item => item.MealPlanId == planId).OrderBy(item => item.DisplayOrder).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<MealPlanShoppingItem?> GetShoppingItemAsync(Guid tenantId, Guid userId, Guid id, CancellationToken cancellationToken)
    {
        return await (
            from item in _db.MealPlanShoppingItems
            join plan in _db.MealPlans on item.MealPlanId equals plan.Id
            where item.Id == id && plan.TenantId == tenantId && plan.UserId == userId
            select item).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<WaterLog>> ListWaterLogsAsync(Guid tenantId, Guid userId, DateOnly date, CancellationToken cancellationToken) =>
        await _db.WaterLogs.AsNoTracking().Where(log => log.TenantId == tenantId && log.UserId == userId && log.LogDate == date).OrderByDescending(log => log.LoggedAt).ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task AddWaterLogAsync(WaterLog log, CancellationToken cancellationToken) =>
        _db.WaterLogs.AddAsync(log, cancellationToken).AsTask();

    public Task<WaterLog?> GetWaterLogAsync(Guid tenantId, Guid userId, Guid id, CancellationToken cancellationToken) =>
        _db.WaterLogs.FirstOrDefaultAsync(log => log.TenantId == tenantId && log.UserId == userId && log.Id == id, cancellationToken);

    public async Task<int> SumWaterAsync(Guid tenantId, Guid userId, DateOnly date, CancellationToken cancellationToken) =>
        await _db.WaterLogs.AsNoTracking().Where(log => log.TenantId == tenantId && log.UserId == userId && log.LogDate == date).SumAsync(log => (int?)log.AmountMillilitres, cancellationToken).ConfigureAwait(false) ?? 0;

    public async Task<IReadOnlyList<NutritionHabit>> ListHabitsAsync(CancellationToken cancellationToken) =>
        await _db.NutritionHabits.AsNoTracking().Where(habit => habit.IsActive).OrderBy(habit => habit.Name).ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task<NutritionHabitLog?> GetHabitLogAsync(Guid tenantId, Guid userId, Guid habitId, DateOnly date, CancellationToken cancellationToken) =>
        _db.NutritionHabitLogs.FirstOrDefaultAsync(log => log.TenantId == tenantId && log.UserId == userId && log.HabitId == habitId && log.LogDate == date, cancellationToken);

    public Task AddHabitLogAsync(NutritionHabitLog log, CancellationToken cancellationToken) =>
        _db.NutritionHabitLogs.AddAsync(log, cancellationToken).AsTask();

    public async Task<IReadOnlyList<NutritionHabitLog>> ListHabitLogsAsync(Guid tenantId, Guid userId, DateOnly date, CancellationToken cancellationToken) =>
        await _db.NutritionHabitLogs.AsNoTracking().Where(log => log.TenantId == tenantId && log.UserId == userId && log.LogDate == date).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<PageResult<Recipe>> ListRecipesAsync(string? search, string? tag, PageQuery page, CancellationToken cancellationToken)
    {
        var query = _db.Recipes.AsNoTracking().Where(recipe => recipe.IsActive);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(recipe => recipe.Name.Contains(term) || (recipe.Description != null && recipe.Description.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(tag))
        {
            var value = tag.Trim();
            query = query.Where(recipe => recipe.Tags != null && recipe.Tags.Contains(value));
        }

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query.OrderBy(recipe => recipe.Name).Skip(page.Skip).Take(page.NormalizedSize).ToListAsync(cancellationToken).ConfigureAwait(false);
        return new PageResult<Recipe>(items, page.NormalizedPage, page.NormalizedSize, total);
    }

    public Task<Recipe?> GetRecipeAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Recipes.AsNoTracking().FirstOrDefaultAsync(recipe => recipe.Id == id && recipe.IsActive, cancellationToken);

    public async Task<IReadOnlyList<RecipeIngredient>> ListRecipeIngredientsAsync(Guid recipeId, CancellationToken cancellationToken) =>
        await _db.RecipeIngredients.AsNoTracking().Where(item => item.RecipeId == recipeId).OrderBy(item => item.DisplayOrder).ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task<bool> IsRecipeFavoriteAsync(Guid tenantId, Guid userId, Guid recipeId, CancellationToken cancellationToken) =>
        _db.RecipeFavorites.AsNoTracking().AnyAsync(item => item.TenantId == tenantId && item.UserId == userId && item.RecipeId == recipeId, cancellationToken);

    public Task AddRecipeFavoriteAsync(RecipeFavorite favorite, CancellationToken cancellationToken) =>
        _db.RecipeFavorites.AddAsync(favorite, cancellationToken).AsTask();

    public async Task RemoveRecipeFavoriteAsync(Guid tenantId, Guid userId, Guid recipeId, CancellationToken cancellationToken)
    {
        var rows = await _db.RecipeFavorites.Where(item => item.TenantId == tenantId && item.UserId == userId && item.RecipeId == recipeId).ToListAsync(cancellationToken).ConfigureAwait(false);
        _db.RecipeFavorites.RemoveRange(rows);
    }

    public async Task<IReadOnlyList<(DateOnly Date, decimal Calories, decimal Protein, decimal Carbs, decimal Fat, int MealCount)>> SummarizeRangeAsync(Guid tenantId, Guid userId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var rows = await _db.NutritionLogs.AsNoTracking()
            .Where(log => log.TenantId == tenantId && log.UserId == userId && log.LogDate >= from && log.LogDate <= to)
            .GroupBy(log => log.LogDate)
            .Select(group => new { Date = group.Key, Calories = group.Sum(log => log.Calories), Protein = group.Sum(log => log.Protein), Carbs = group.Sum(log => log.Carbohydrates), Fat = group.Sum(log => log.Fat), MealCount = group.Select(log => log.MealType).Distinct().Count() })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return rows.Select(row => (row.Date, row.Calories, row.Protein, row.Carbs, row.Fat, row.MealCount)).ToArray();
    }

    public async Task<IReadOnlyList<(DateOnly Date, int Ml)>> WaterRangeAsync(Guid tenantId, Guid userId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var rows = await _db.WaterLogs.AsNoTracking()
            .Where(log => log.TenantId == tenantId && log.UserId == userId && log.LogDate >= from && log.LogDate <= to)
            .GroupBy(log => log.LogDate)
            .Select(group => new { Date = group.Key, Ml = group.Sum(log => log.AmountMillilitres) })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return rows.Select(row => (row.Date, row.Ml)).ToArray();
    }

    public async Task<PageResult<FoodCatalogueItem>> SearchFoodsAsync(string? term, PageQuery page, CancellationToken cancellationToken)
    {
        var query = _db.Foods.AsNoTracking().Where(food => food.IsActive);
        if (!string.IsNullOrWhiteSpace(term))
        {
            var normalized = FoodCatalogueItem.Normalize(term);
            var aliasFoodIds = _db.FoodAliases.AsNoTracking()
                .Where(alias => alias.NormalizedAlias.Contains(normalized))
                .Select(alias => alias.FoodId);
            query = query.Where(food => food.NormalizedName.Contains(normalized) || food.Name.Contains(term) || aliasFoodIds.Contains(food.Id));
        }

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query.OrderBy(food => food.Name).Skip(page.Skip).Take(page.NormalizedSize).ToListAsync(cancellationToken).ConfigureAwait(false);
        return new PageResult<FoodCatalogueItem>(items, page.NormalizedPage, page.NormalizedSize, total);
    }

    public Task<FoodCatalogueItem?> GetFoodAsync(Guid id, CancellationToken cancellationToken) =>
        _db.Foods.AsNoTracking().FirstOrDefaultAsync(food => food.Id == id && food.IsActive, cancellationToken);

    public async Task<IReadOnlyList<FoodCatalogueItem>> ListFoodsByNormalizedNamesAsync(IReadOnlyList<string> normalizedNames, CancellationToken cancellationToken)
    {
        if (normalizedNames.Count == 0)
        {
            return [];
        }

        return await _db.Foods.AsNoTracking()
            .Where(food => food.IsActive && normalizedNames.Contains(food.NormalizedName))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<FoodAlias>> ListAliasesForNamesAsync(IReadOnlyList<string> normalizedAliases, CancellationToken cancellationToken)
    {
        if (normalizedAliases.Count == 0)
        {
            return [];
        }

        return await _db.FoodAliases.AsNoTracking()
            .Where(alias => normalizedAliases.Contains(alias.NormalizedAlias))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}
