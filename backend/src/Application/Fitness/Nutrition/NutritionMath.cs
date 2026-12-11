namespace LifeFitAI.Application.Fitness.Nutrition;

public static class NutritionMath
{
    public static decimal Scale(decimal nutrientPerBasis, decimal selectedQuantity, decimal basisQuantity)
    {
        if (basisQuantity <= 0)
        {
            return 0;
        }

        return Round(nutrientPerBasis * selectedQuantity / basisQuantity);
    }

    public static (decimal Calories, decimal Protein, decimal Carbs, decimal Fat) ScaleMacros(
        decimal calories,
        decimal protein,
        decimal carbs,
        decimal fat,
        decimal selectedQuantity,
        decimal basisQuantity) =>
        (
            Scale(calories, selectedQuantity, basisQuantity),
            Scale(protein, selectedQuantity, basisQuantity),
            Scale(carbs, selectedQuantity, basisQuantity),
            Scale(fat, selectedQuantity, basisQuantity));

    public static decimal RemainingOrZero(decimal target, decimal consumed) =>
        target <= 0 ? 0 : Math.Max(0, Round(target - consumed));

    public static decimal ExcessOrZero(decimal target, decimal consumed) =>
        target <= 0 ? 0 : Math.Max(0, Round(consumed - target));

    public static decimal ProgressPercent(decimal target, decimal consumed)
    {
        if (target <= 0)
        {
            return 0;
        }

        return Round(Math.Min(999, consumed * 100 / target));
    }

    public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public static decimal? CarbohydrateFromRemainder(decimal calories, decimal proteinGrams, decimal fatGrams)
    {
        var carbCalories = calories - (proteinGrams * 4m) - (fatGrams * 9m);
        if (carbCalories < 0)
        {
            return null;
        }

        return Round(carbCalories / 4m);
    }
}
