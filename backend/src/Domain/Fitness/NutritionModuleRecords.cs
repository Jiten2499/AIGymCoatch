using LifeFitAI.SharedKernel.Primitives;

namespace LifeFitAI.Domain.Fitness;

public sealed class MealPlanTemplate : BaseEntity
{
    private MealPlanTemplate()
    {
    }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public DietaryPreference DietaryPreference { get; private set; }

    public decimal CalorieTarget { get; private set; }

    public decimal ProteinTarget { get; private set; }

    public decimal CarbTarget { get; private set; }

    public decimal FatTarget { get; private set; }

    public bool IsActive { get; private set; }
}

public sealed class MealPlanTemplateMeal
{
    private MealPlanTemplateMeal()
    {
    }

    public Guid Id { get; private set; }

    public Guid TemplateId { get; private set; }

    public MealType MealType { get; private set; }

    public string MealName { get; private set; } = string.Empty;

    public string? ScheduledTime { get; private set; }

    public int DisplayOrder { get; private set; }
}

public sealed class MealPlanTemplateItem
{
    private MealPlanTemplateItem()
    {
    }

    public Guid Id { get; private set; }

    public Guid TemplateMealId { get; private set; }

    public string FoodName { get; private set; } = string.Empty;

    public decimal Quantity { get; private set; }

    public string Unit { get; private set; } = string.Empty;

    public decimal Calories { get; private set; }

    public decimal Protein { get; private set; }

    public decimal Carbohydrates { get; private set; }

    public decimal Fat { get; private set; }

    public string? SubstitutionGroup { get; private set; }

    public int DisplayOrder { get; private set; }
}

public sealed class MealPlan : BaseEntity
{
    private MealPlan()
    {
    }

    public Guid UserId { get; private set; }

    public Guid TenantId { get; private set; }

    public Guid? TemplateId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public MealPlanStatus Status { get; private set; }

    public decimal CalorieTarget { get; private set; }

    public decimal ProteinTarget { get; private set; }

    public decimal CarbTarget { get; private set; }

    public decimal FatTarget { get; private set; }

    public DateOnly StartDate { get; private set; }

    public DateOnly? EndDate { get; private set; }

    public static MealPlan Create(Guid id, Guid userId, Guid tenantId, Guid? templateId, string name, decimal calories, decimal protein, decimal carbs, decimal fat, DateOnly start)
    {
        var plan = new MealPlan
        {
            Id = id,
            UserId = userId,
            TenantId = tenantId,
            TemplateId = templateId,
            Name = name.Trim(),
            Status = MealPlanStatus.Active,
            CalorieTarget = calories,
            ProteinTarget = protein,
            CarbTarget = carbs,
            FatTarget = fat,
            StartDate = start,
        };
        return plan;
    }

    public void Archive(DateOnly endDate)
    {
        Status = MealPlanStatus.Archived;
        EndDate = endDate;
    }
}

public sealed class PlannedMeal
{
    private PlannedMeal()
    {
    }

    public Guid Id { get; private set; }

    public Guid MealPlanId { get; private set; }

    public MealType MealType { get; private set; }

    public string MealName { get; private set; } = string.Empty;

    public string? ScheduledTime { get; private set; }

    public int DisplayOrder { get; private set; }

    public static PlannedMeal Create(Guid id, Guid planId, MealType mealType, string name, string? time, int order) =>
        new()
        {
            Id = id,
            MealPlanId = planId,
            MealType = mealType,
            MealName = name.Trim(),
            ScheduledTime = time,
            DisplayOrder = order,
        };
}

public sealed class PlannedMealItem
{
    private PlannedMealItem()
    {
    }

    public Guid Id { get; private set; }

    public Guid PlannedMealId { get; private set; }

    public string FoodName { get; private set; } = string.Empty;

    public decimal Quantity { get; private set; }

    public string Unit { get; private set; } = string.Empty;

    public decimal Calories { get; private set; }

    public decimal Protein { get; private set; }

    public decimal Carbohydrates { get; private set; }

    public decimal Fat { get; private set; }

    public string? SubstitutionGroup { get; private set; }

    public int DisplayOrder { get; private set; }

    public static PlannedMealItem Create(Guid id, Guid mealId, string food, decimal quantity, string unit, decimal calories, decimal protein, decimal carbs, decimal fat, string? group, int order) =>
        new()
        {
            Id = id,
            PlannedMealId = mealId,
            FoodName = food.Trim(),
            Quantity = quantity,
            Unit = unit.Trim(),
            Calories = calories,
            Protein = protein,
            Carbohydrates = carbs,
            Fat = fat,
            SubstitutionGroup = group,
            DisplayOrder = order,
        };

    public void Replace(string food, decimal quantity, string unit, decimal calories, decimal protein, decimal carbs, decimal fat)
    {
        FoodName = food.Trim();
        Quantity = quantity;
        Unit = unit.Trim();
        Calories = calories;
        Protein = protein;
        Carbohydrates = carbs;
        Fat = fat;
    }
}

public sealed class MealPlanShoppingItem
{
    private MealPlanShoppingItem()
    {
    }

    public Guid Id { get; private set; }

    public Guid MealPlanId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string QuantityLabel { get; private set; } = string.Empty;

    public string? Category { get; private set; }

    public bool IsPurchased { get; private set; }

    public bool IsManual { get; private set; }

    public int DisplayOrder { get; private set; }

    public static MealPlanShoppingItem Create(Guid id, Guid planId, string name, string quantityLabel, string? category, bool manual, int order) =>
        new()
        {
            Id = id,
            MealPlanId = planId,
            Name = name.Trim(),
            QuantityLabel = quantityLabel.Trim(),
            Category = category,
            IsManual = manual,
            DisplayOrder = order,
        };

    public void SetPurchased(bool purchased) => IsPurchased = purchased;
}

public sealed class WaterLog
{
    private WaterLog()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public Guid TenantId { get; private set; }

    public DateOnly LogDate { get; private set; }

    public int AmountMillilitres { get; private set; }

    public DateTime LoggedAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public DateTime? DeletedAt { get; private set; }

    public static WaterLog Create(Guid id, Guid userId, Guid tenantId, DateOnly date, int ml, DateTime utcNow) =>
        new()
        {
            Id = id,
            UserId = userId,
            TenantId = tenantId,
            LogDate = date,
            AmountMillilitres = ml,
            LoggedAt = utcNow,
            CreatedAt = utcNow,
            UpdatedAt = utcNow,
        };

    public void SoftDelete(DateTime utcNow) => DeletedAt ??= utcNow;
}

public sealed class NutritionHabit : BaseEntity
{
    private NutritionHabit()
    {
    }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public string? Category { get; private set; }

    public bool IsSystem { get; private set; }

    public bool IsActive { get; private set; }
}

public sealed class NutritionHabitLog
{
    private NutritionHabitLog()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public Guid TenantId { get; private set; }

    public Guid HabitId { get; private set; }

    public DateOnly LogDate { get; private set; }

    public bool IsCompleted { get; private set; }

    public DateTime? CompletedAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public static NutritionHabitLog Create(Guid id, Guid userId, Guid tenantId, Guid habitId, DateOnly date, bool completed, DateTime utcNow) =>
        new()
        {
            Id = id,
            UserId = userId,
            TenantId = tenantId,
            HabitId = habitId,
            LogDate = date,
            IsCompleted = completed,
            CompletedAt = completed ? utcNow : null,
            CreatedAt = utcNow,
            UpdatedAt = utcNow,
        };

    public void SetCompleted(bool completed, DateTime utcNow)
    {
        IsCompleted = completed;
        CompletedAt = completed ? utcNow : null;
        UpdatedAt = utcNow;
    }
}

public sealed class Recipe : BaseEntity
{
    private Recipe()
    {
    }

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public string? Category { get; private set; }

    public string? Tags { get; private set; }

    public int PreparationTimeMinutes { get; private set; }

    public int CookingTimeMinutes { get; private set; }

    public int Servings { get; private set; }

    public decimal CaloriesPerServing { get; private set; }

    public decimal ProteinPerServing { get; private set; }

    public decimal CarbPerServing { get; private set; }

    public decimal FatPerServing { get; private set; }

    public string Instructions { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }
}

public sealed class RecipeIngredient
{
    private RecipeIngredient()
    {
    }

    public Guid Id { get; private set; }

    public Guid RecipeId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public decimal Quantity { get; private set; }

    public string Unit { get; private set; } = string.Empty;

    public int DisplayOrder { get; private set; }
}

public sealed class RecipeFavorite
{
    private RecipeFavorite()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public Guid TenantId { get; private set; }

    public Guid RecipeId { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public static RecipeFavorite Create(Guid id, Guid userId, Guid tenantId, Guid recipeId, DateTime utcNow) =>
        new()
        {
            Id = id,
            UserId = userId,
            TenantId = tenantId,
            RecipeId = recipeId,
            CreatedAt = utcNow,
        };
}
