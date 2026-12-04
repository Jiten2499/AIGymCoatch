using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeFitAI.Infrastructure.Persistence.Configurations;

public sealed class MealPlanTemplateConfiguration : IEntityTypeConfiguration<MealPlanTemplate>
{
    public void Configure(EntityTypeBuilder<MealPlanTemplate> builder)
    {
        builder.ToTable("MealPlanTemplates", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Code).HasMaxLength(64).IsRequired();
        builder.Property(entity => entity.Name).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.DietaryPreference).HasConversion<string>().HasMaxLength(32);
        builder.Property(entity => entity.CalorieTarget).HasPrecision(8, 2);
        builder.Property(entity => entity.ProteinTarget).HasPrecision(8, 2);
        builder.Property(entity => entity.CarbTarget).HasPrecision(8, 2);
        builder.Property(entity => entity.FatTarget).HasPrecision(8, 2);
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
    }
}

public sealed class MealPlanTemplateMealConfiguration : IEntityTypeConfiguration<MealPlanTemplateMeal>
{
    public void Configure(EntityTypeBuilder<MealPlanTemplateMeal> builder)
    {
        builder.ToTable("MealPlanTemplateMeals", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.MealType).HasConversion<string>().HasMaxLength(32);
        builder.Property(entity => entity.MealName).HasMaxLength(120).IsRequired();
        builder.Property(entity => entity.ScheduledTime).HasMaxLength(32);
        builder.HasOne<MealPlanTemplate>().WithMany().HasForeignKey(entity => entity.TemplateId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MealPlanTemplateItemConfiguration : IEntityTypeConfiguration<MealPlanTemplateItem>
{
    public void Configure(EntityTypeBuilder<MealPlanTemplateItem> builder)
    {
        builder.ToTable("MealPlanTemplateItems", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.FoodName).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.Unit).HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.Quantity).HasPrecision(8, 2);
        builder.Property(entity => entity.Calories).HasPrecision(8, 2);
        builder.Property(entity => entity.Protein).HasPrecision(8, 2);
        builder.Property(entity => entity.Carbohydrates).HasPrecision(8, 2);
        builder.Property(entity => entity.Fat).HasPrecision(8, 2);
        builder.Property(entity => entity.SubstitutionGroup).HasMaxLength(64);
        builder.HasOne<MealPlanTemplateMeal>().WithMany().HasForeignKey(entity => entity.TemplateMealId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MealPlanConfiguration : IEntityTypeConfiguration<MealPlan>
{
    public void Configure(EntityTypeBuilder<MealPlan> builder)
    {
        builder.ToTable("MealPlans", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Name).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(entity => entity.CalorieTarget).HasPrecision(8, 2);
        builder.Property(entity => entity.ProteinTarget).HasPrecision(8, 2);
        builder.Property(entity => entity.CarbTarget).HasPrecision(8, 2);
        builder.Property(entity => entity.FatTarget).HasPrecision(8, 2);
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(entity => entity.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>().WithMany().HasForeignKey(entity => entity.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
    }
}

public sealed class PlannedMealConfiguration : IEntityTypeConfiguration<PlannedMeal>
{
    public void Configure(EntityTypeBuilder<PlannedMeal> builder)
    {
        builder.ToTable("PlannedMeals", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.MealType).HasConversion<string>().HasMaxLength(32);
        builder.Property(entity => entity.MealName).HasMaxLength(120).IsRequired();
        builder.Property(entity => entity.ScheduledTime).HasMaxLength(32);
        builder.HasOne<MealPlan>().WithMany().HasForeignKey(entity => entity.MealPlanId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PlannedMealItemConfiguration : IEntityTypeConfiguration<PlannedMealItem>
{
    public void Configure(EntityTypeBuilder<PlannedMealItem> builder)
    {
        builder.ToTable("PlannedMealItems", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.FoodName).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.Unit).HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.Quantity).HasPrecision(8, 2);
        builder.Property(entity => entity.Calories).HasPrecision(8, 2);
        builder.Property(entity => entity.Protein).HasPrecision(8, 2);
        builder.Property(entity => entity.Carbohydrates).HasPrecision(8, 2);
        builder.Property(entity => entity.Fat).HasPrecision(8, 2);
        builder.Property(entity => entity.SubstitutionGroup).HasMaxLength(64);
        builder.HasOne<PlannedMeal>().WithMany().HasForeignKey(entity => entity.PlannedMealId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MealPlanShoppingItemConfiguration : IEntityTypeConfiguration<MealPlanShoppingItem>
{
    public void Configure(EntityTypeBuilder<MealPlanShoppingItem> builder)
    {
        builder.ToTable("MealPlanShoppingItems", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Name).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.QuantityLabel).HasMaxLength(64).IsRequired();
        builder.Property(entity => entity.Category).HasMaxLength(64);
        builder.HasOne<MealPlan>().WithMany().HasForeignKey(entity => entity.MealPlanId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class WaterLogConfiguration : IEntityTypeConfiguration<WaterLog>
{
    public void Configure(EntityTypeBuilder<WaterLog> builder)
    {
        builder.ToTable("WaterLogs", "app");
        builder.HasKey(entity => entity.Id);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(entity => entity.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>().WithMany().HasForeignKey(entity => entity.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
    }
}

public sealed class NutritionHabitConfiguration : IEntityTypeConfiguration<NutritionHabit>
{
    public void Configure(EntityTypeBuilder<NutritionHabit> builder)
    {
        builder.ToTable("NutritionHabits", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Code).HasMaxLength(64).IsRequired();
        builder.Property(entity => entity.Name).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.Description).HasMaxLength(500);
        builder.Property(entity => entity.Category).HasMaxLength(64);
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
    }
}

public sealed class NutritionHabitLogConfiguration : IEntityTypeConfiguration<NutritionHabitLog>
{
    public void Configure(EntityTypeBuilder<NutritionHabitLog> builder)
    {
        builder.ToTable("NutritionHabitLogs", "app");
        builder.HasKey(entity => entity.Id);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(entity => entity.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>().WithMany().HasForeignKey(entity => entity.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<NutritionHabit>().WithMany().HasForeignKey(entity => entity.HabitId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RecipeConfiguration : IEntityTypeConfiguration<Recipe>
{
    public void Configure(EntityTypeBuilder<Recipe> builder)
    {
        builder.ToTable("Recipes", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Name).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.Description).HasMaxLength(1000);
        builder.Property(entity => entity.Category).HasMaxLength(64);
        builder.Property(entity => entity.Tags).HasMaxLength(200);
        builder.Property(entity => entity.CaloriesPerServing).HasPrecision(8, 2);
        builder.Property(entity => entity.ProteinPerServing).HasPrecision(8, 2);
        builder.Property(entity => entity.CarbPerServing).HasPrecision(8, 2);
        builder.Property(entity => entity.FatPerServing).HasPrecision(8, 2);
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
    }
}

public sealed class RecipeIngredientConfiguration : IEntityTypeConfiguration<RecipeIngredient>
{
    public void Configure(EntityTypeBuilder<RecipeIngredient> builder)
    {
        builder.ToTable("RecipeIngredients", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Name).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.Unit).HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.Quantity).HasPrecision(8, 2);
        builder.HasOne<Recipe>().WithMany().HasForeignKey(entity => entity.RecipeId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class FoodCatalogueItemConfiguration : IEntityTypeConfiguration<FoodCatalogueItem>
{
    public void Configure(EntityTypeBuilder<FoodCatalogueItem> builder)
    {
        builder.ToTable("Foods", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Name).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.NormalizedName).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.Category).HasMaxLength(64).IsRequired();
        builder.Property(entity => entity.Preparation).HasMaxLength(64);
        builder.Property(entity => entity.DefaultUnit).HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.DefaultServingGrams).HasPrecision(10, 2);
        builder.Property(entity => entity.CaloriesPer100g).HasPrecision(10, 2);
        builder.Property(entity => entity.ProteinPer100g).HasPrecision(10, 2);
        builder.Property(entity => entity.CarbohydratesPer100g).HasPrecision(10, 2);
        builder.Property(entity => entity.FatPer100g).HasPrecision(10, 2);
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
    }
}

public sealed class FoodAliasConfiguration : IEntityTypeConfiguration<FoodAlias>
{
    public void Configure(EntityTypeBuilder<FoodAlias> builder)
    {
        builder.ToTable("FoodAliases", "app");
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Alias).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.NormalizedAlias).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasOne<FoodCatalogueItem>().WithMany().HasForeignKey(entity => entity.FoodId).OnDelete(DeleteBehavior.Restrict);
        builder.HasQueryFilter(entity => entity.DeletedAt == null);
    }
}

public sealed class RecipeFavoriteConfiguration : IEntityTypeConfiguration<RecipeFavorite>
{
    public void Configure(EntityTypeBuilder<RecipeFavorite> builder)
    {
        builder.ToTable("RecipeFavorites", "app");
        builder.HasKey(entity => entity.Id);
        builder.HasOne<UserAccount>().WithMany().HasForeignKey(entity => entity.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>().WithMany().HasForeignKey(entity => entity.TenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Recipe>().WithMany().HasForeignKey(entity => entity.RecipeId).OnDelete(DeleteBehavior.Restrict);
    }
}
