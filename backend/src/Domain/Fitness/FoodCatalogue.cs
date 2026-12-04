using LifeFitAI.SharedKernel.Primitives;

namespace LifeFitAI.Domain.Fitness;

public sealed class FoodCatalogueItem : BaseEntity
{
    private FoodCatalogueItem()
    {
    }

    public string Name { get; private set; } = string.Empty;

    public string NormalizedName { get; private set; } = string.Empty;

    public string Category { get; private set; } = string.Empty;

    public string? Preparation { get; private set; }

    public string DefaultUnit { get; private set; } = "g";

    public decimal DefaultServingGrams { get; private set; }

    public decimal CaloriesPer100g { get; private set; }

    public decimal ProteinPer100g { get; private set; }

    public decimal CarbohydratesPer100g { get; private set; }

    public decimal FatPer100g { get; private set; }

    public bool IsActive { get; private set; }

    public static FoodCatalogueItem Create(
        Guid id,
        string name,
        string category,
        string? preparation,
        string defaultUnit,
        decimal defaultServingGrams,
        decimal caloriesPer100g,
        decimal proteinPer100g,
        decimal carbohydratesPer100g,
        decimal fatPer100g) =>
        new()
        {
            Id = id,
            Name = name.Trim(),
            NormalizedName = Normalize(name),
            Category = category.Trim(),
            Preparation = string.IsNullOrWhiteSpace(preparation) ? null : preparation.Trim(),
            DefaultUnit = string.IsNullOrWhiteSpace(defaultUnit) ? "g" : defaultUnit.Trim(),
            DefaultServingGrams = defaultServingGrams,
            CaloriesPer100g = caloriesPer100g,
            ProteinPer100g = proteinPer100g,
            CarbohydratesPer100g = carbohydratesPer100g,
            FatPer100g = fatPer100g,
            IsActive = true,
        };

    public static string Normalize(string value)
    {
        var trimmed = value.Trim().ToLowerInvariant();
        return string.Join(' ', trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }
}

public sealed class FoodAlias : BaseEntity
{
    private FoodAlias()
    {
    }

    public Guid FoodId { get; private set; }

    public string Alias { get; private set; } = string.Empty;

    public string NormalizedAlias { get; private set; } = string.Empty;

    public static FoodAlias Create(Guid id, Guid foodId, string alias) =>
        new()
        {
            Id = id,
            FoodId = foodId,
            Alias = alias.Trim(),
            NormalizedAlias = FoodCatalogueItem.Normalize(alias),
        };
}
