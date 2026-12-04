using LifeFitAI.Application.Gym;
using LifeFitAI.Domain.Fitness;

namespace LifeFitAI.Application.Fitness.Nutrition;

public static class FoodCatalogueMatcher
{
    public static async Task<(FoodCatalogueItem? Exact, IReadOnlyList<FoodCatalogueItem> Candidates)> MatchAsync(
        INutritionRepository nutrition,
        string detectedName,
        string? preparation,
        CancellationToken cancellationToken)
    {
        var normalized = FoodCatalogueItem.Normalize(detectedName);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return (null, []);
        }

        var exactNames = await nutrition.ListFoodsByNormalizedNamesAsync([normalized], cancellationToken).ConfigureAwait(false);
        var exact = PreferPreparation(exactNames, preparation);
        if (exact is not null)
        {
            return (exact, [exact]);
        }

        var aliases = await nutrition.ListAliasesForNamesAsync([normalized], cancellationToken).ConfigureAwait(false);
        if (aliases.Count > 0)
        {
            var byAlias = await nutrition.GetFoodAsync(aliases[0].FoodId, cancellationToken).ConfigureAwait(false);
            if (byAlias is not null)
            {
                return (byAlias, [byAlias]);
            }
        }

        var search = await nutrition.SearchFoodsAsync(detectedName, new PageQuery(1, 5), cancellationToken).ConfigureAwait(false);
        var candidates = PreferPreparationList(search.Items, preparation);
        if (candidates.Count == 1 && FoodCatalogueItem.Normalize(candidates[0].Name) == normalized)
        {
            return (candidates[0], candidates);
        }

        return (null, candidates);
    }

    private static FoodCatalogueItem? PreferPreparation(IReadOnlyList<FoodCatalogueItem> items, string? preparation)
    {
        if (items.Count == 0)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(preparation))
        {
            return items[0];
        }

        var normalizedPrep = FoodCatalogueItem.Normalize(preparation);
        return items.FirstOrDefault(item => item.Preparation is not null && FoodCatalogueItem.Normalize(item.Preparation).Contains(normalizedPrep))
            ?? items[0];
    }

    private static IReadOnlyList<FoodCatalogueItem> PreferPreparationList(IReadOnlyList<FoodCatalogueItem> items, string? preparation)
    {
        if (items.Count <= 1 || string.IsNullOrWhiteSpace(preparation))
        {
            return items;
        }

        var preferred = PreferPreparation(items, preparation);
        if (preferred is null)
        {
            return items;
        }

        return items.OrderByDescending(item => item.Id == preferred.Id).ToArray();
    }
}
