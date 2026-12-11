using LifeFitAI.Domain.Fitness;

namespace LifeFitAI.Application.Fitness.Nutrition;

internal static class AiNutritionRecommendationValidator
{
    public sealed record ValidationOutcome(
        bool Succeeded,
        AiNutritionRecommendationPayload? Payload,
        IReadOnlyList<string> Warnings,
        string? FailureCode,
        string? FailureMessage);

    public static ValidationOutcome Validate(
        AiNutritionRecommendationPayload payload,
        AiNutritionRecommendationRequest request,
        NutritionAssessmentSummary assessment)
    {
        var warnings = new List<string>();
        if (payload.BmrKcal is < NutritionCalculationPolicy.MinCalorieAbsolute or > NutritionCalculationPolicy.MaxCalorieAbsolute
            || payload.TdeeKcal is < NutritionCalculationPolicy.MinCalorieAbsolute or > NutritionCalculationPolicy.MaxCalorieAbsolute
            || payload.RecommendedCaloriesKcal is < NutritionCalculationPolicy.MinCalorieAbsolute or > NutritionCalculationPolicy.MaxCalorieAbsolute)
        {
            return Invalid("nutrition.calorie_out_of_range", "Calorie values from the AI recommendation are outside the permitted policy range.");
        }

        if (payload.ProteinGrams is < 0 or > 1000
            || payload.CarbohydrateGrams is < 0 or > 1000
            || payload.FatGrams is < 0 or > 1000)
        {
            return Invalid("ai.invalid_output", "Macro values from the AI recommendation are outside the permitted range.");
        }

        if (payload.WaterTargetMl is < NutritionCalculationPolicy.AbsoluteMinWaterMl or > NutritionCalculationPolicy.AbsoluteMaxWaterMl)
        {
            return Invalid("ai.invalid_output", "Hydration target from the AI recommendation is outside the permitted range.");
        }

        if (payload.WaterTargetMl < NutritionCalculationPolicy.MinWaterMl || payload.WaterTargetMl > NutritionCalculationPolicy.MaxWaterMl)
        {
            warnings.Add("waterOutsidePreferredRange");
        }

        if (payload.TdeeKcal < payload.BmrKcal)
        {
            return Invalid("ai.invalid_output", "TDEE must be greater than or equal to BMR.");
        }

        var calories = Math.Round(payload.RecommendedCaloriesKcal, 0, MidpointRounding.AwayFromZero);
        if (request.CalorieOverride is decimal overrideCalories)
        {
            var min = payload.MinCaloriesKcal ?? Math.Round(payload.TdeeKcal * NutritionCalculationPolicy.MinCalorieFloorRatio, 0, MidpointRounding.AwayFromZero);
            var max = payload.MaxCaloriesKcal ?? Math.Round(payload.TdeeKcal * NutritionCalculationPolicy.MaxCalorieCeilingRatio, 0, MidpointRounding.AwayFromZero);
            if (overrideCalories < min || overrideCalories > max)
            {
                return Invalid("nutrition.calorie_out_of_range", "Calorie override is outside the permitted policy range.");
            }

            calories = Math.Round(overrideCalories, 0, MidpointRounding.AwayFromZero);
            warnings.Add("calorieOverrideApplied");
        }

        var protein = Math.Round(payload.ProteinGrams, 2, MidpointRounding.AwayFromZero);
        var carbs = Math.Round(payload.CarbohydrateGrams, 2, MidpointRounding.AwayFromZero);
        var fat = Math.Round(payload.FatGrams, 2, MidpointRounding.AwayFromZero);
        var proteinCalories = protein * 4m;
        var fatCalories = fat * 9m;
        if (proteinCalories + fatCalories > calories + NutritionCalculationPolicy.MacroEnergyToleranceKcal)
        {
            return Invalid("nutrition.macros_infeasible", "Protein and fat targets do not fit inside the calorie target.");
        }

        if (!NutritionCalculationService.MacrosReconcile(calories, protein, carbs, fat))
        {
            return Invalid("nutrition.macros_inconsistent", "Macro energy does not reconcile with the calorie target.");
        }

        if (request.Goal == NutritionGoalKind.LoseFat
            && calories < payload.TdeeKcal * (1m - NutritionCalculationPolicy.MaxAggressiveDeficitFraction) - NutritionCalculationPolicy.MacroEnergyToleranceKcal)
        {
            return Invalid("ai.invalid_output", "The recommended calorie deficit is more aggressive than policy allows.");
        }

        if (request.Goal == NutritionGoalKind.BuildMuscle
            && calories > payload.TdeeKcal * (1m + NutritionCalculationPolicy.MaxAggressiveSurplusFraction) + NutritionCalculationPolicy.MacroEnergyToleranceKcal)
        {
            return Invalid("ai.invalid_output", "The recommended calorie surplus is more aggressive than policy allows.");
        }

        if (assessment.SafetyFlags.Contains("fluidRestriction", StringComparer.OrdinalIgnoreCase)
            && payload.RequiresProfessionalReview != true)
        {
            warnings.Add("fluidRestrictionRequiresReview");
        }

        if (payload.MealDistribution is { Count: > 0 })
        {
            var share = payload.MealDistribution.Sum(item => item.CalorieSharePercent);
            if (Math.Abs(share - 100m) > 5m)
            {
                warnings.Add("mealDistributionNotNormalized");
            }
        }

        var adjustment = Math.Round(payload.CalorieAdjustmentKcal, 0, MidpointRounding.AwayFromZero);
        var expectedAdjustment = Math.Round(calories - payload.TdeeKcal, 0, MidpointRounding.AwayFromZero);
        if (Math.Abs(adjustment - expectedAdjustment) > NutritionCalculationPolicy.MacroEnergyToleranceKcal)
        {
            adjustment = expectedAdjustment;
            warnings.Add("calorieAdjustmentReconciled");
        }

        var minCalories = payload.MinCaloriesKcal ?? Math.Round(payload.TdeeKcal * NutritionCalculationPolicy.MinCalorieFloorRatio, 0, MidpointRounding.AwayFromZero);
        var maxCalories = payload.MaxCaloriesKcal ?? Math.Round(payload.TdeeKcal * NutritionCalculationPolicy.MaxCalorieCeilingRatio, 0, MidpointRounding.AwayFromZero);
        var water = (int)Math.Clamp(payload.WaterTargetMl, NutritionCalculationPolicy.AbsoluteMinWaterMl, NutritionCalculationPolicy.AbsoluteMaxWaterMl);

        var normalized = payload with
        {
            BmrKcal = Math.Round(payload.BmrKcal, 0, MidpointRounding.AwayFromZero),
            TdeeKcal = Math.Round(payload.TdeeKcal, 0, MidpointRounding.AwayFromZero),
            RecommendedCaloriesKcal = calories,
            CalorieAdjustmentKcal = adjustment,
            ProteinGrams = protein,
            CarbohydrateGrams = carbs,
            FatGrams = fat,
            WaterTargetMl = water,
            MinCaloriesKcal = minCalories,
            MaxCaloriesKcal = maxCalories,
            Warnings = Merge(payload.Warnings, warnings),
            RequiresProfessionalReview = payload.RequiresProfessionalReview
                || assessment.BlocksAggressiveGoals
                || string.Equals(payload.SuitabilityStatus, "NeedsProfessionalReview", StringComparison.OrdinalIgnoreCase),
        };

        return new ValidationOutcome(true, normalized, normalized.Warnings ?? warnings, null, null);
    }

    private static ValidationOutcome Invalid(string code, string message) =>
        new(false, null, Array.Empty<string>(), code, message);

    private static IReadOnlyList<string> Merge(IReadOnlyList<string>? left, IReadOnlyList<string> right) =>
        (left ?? Array.Empty<string>()).Concat(right).Where(item => !string.IsNullOrWhiteSpace(item)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
}
