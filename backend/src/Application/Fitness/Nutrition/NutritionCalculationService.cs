using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LifeFitAI.Application.Fitness.Ai;
using LifeFitAI.Application.Fitness.Assessment;
using LifeFitAI.Domain.Fitness;

namespace LifeFitAI.Application.Fitness.Nutrition;

public interface INutritionCalculationService
{
    NutritionAssessmentSummary SummarizeAssessment(FitnessAssessment? assessment, DateOnly today);
}

public sealed class NutritionCalculationService : INutritionCalculationService
{
    public NutritionAssessmentSummary SummarizeAssessment(FitnessAssessment? assessment, DateOnly today)
    {
        if (assessment is null)
        {
            return new NutritionAssessmentSummary(
                false,
                false,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                ["assessment"],
                false,
                false,
                string.Empty,
                []);
        }

        var lifestyle = AssessmentWorkoutBrief.Read<AssessmentLifestyleSection>(assessment.LifestyleJson);
        var diet = AssessmentWorkoutBrief.Read<AssessmentDietSection>(assessment.DietJson);
        var age = assessment.AgeYears(today);
        var activity = lifestyle?.ActivityLevel;
        var missing = new List<string>();
        if (age is null)
        {
            missing.Add("dateOfBirth");
        }

        if (string.IsNullOrWhiteSpace(assessment.Gender))
        {
            missing.Add("gender");
        }
        else if (!NutritionCalculationPolicy.HasRecognizedMetabolicSex(assessment.Gender))
        {
            missing.Add("metabolicSex");
        }

        if (assessment.HeightCm is not > 0)
        {
            missing.Add("heightCm");
        }

        if (assessment.CurrentWeightKg is not > 0)
        {
            missing.Add("weightKg");
        }

        if (activity is null)
        {
            missing.Add("activityLevel");
        }

        var safetyFlags = EvaluateSafetyFlags(assessment.HealthJson, age);
        var blocksAggressive = safetyFlags.Count > 0;
        var canAuto = missing.Count == 0 && age is >= NutritionCalculationPolicy.MinSupportedAge and <= NutritionCalculationPolicy.MaxSupportedAge;
        var preference = MapPreference(diet?.DietType);
        var meals = diet?.MealsPerDay is >= 1 and <= 8 ? diet.MealsPerDay : null;
        return new NutritionAssessmentSummary(
            true,
            assessment.IsCompleted,
            age,
            assessment.Gender,
            assessment.HeightCm,
            assessment.CurrentWeightKg,
            assessment.TargetWeightKg,
            activity,
            assessment.PrimaryGoal,
            preference,
            meals,
            missing,
            canAuto,
            blocksAggressive,
            BuildFingerprint(assessment, today, activity),
            safetyFlags);
    }

    public static bool MacrosReconcile(decimal calories, decimal protein, decimal carbs, decimal fat) =>
        Math.Abs((protein * 4m) + (carbs * 4m) + (fat * 9m) - calories) <= NutritionCalculationPolicy.MacroEnergyToleranceKcal;

    public static string BuildFingerprint(FitnessAssessment assessment, DateOnly today, ActivityLevel? activity)
    {
        var raw = string.Join('|',
            assessment.Id.ToString("N"),
            assessment.UpdatedAt.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture),
            assessment.DateOfBirth?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            assessment.Gender ?? string.Empty,
            assessment.HeightCm?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            assessment.CurrentWeightKg?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            assessment.TargetWeightKg?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            activity?.ToString() ?? string.Empty,
            assessment.PrimaryGoal ?? string.Empty,
            assessment.AgeYears(today)?.ToString(CultureInfo.InvariantCulture) ?? string.Empty);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(hash);
    }

    internal static IReadOnlyList<string> EvaluateSafetyFlags(string? healthJson, int? ageYears)
    {
        var flags = new List<string>();
        if (ageYears is < NutritionCalculationPolicy.MinSupportedAge or > NutritionCalculationPolicy.MaxSupportedAge)
        {
            flags.Add("unsupportedAge");
        }

        var health = ParseHealth(healthJson);
        if (health?.IsPregnant == true)
        {
            flags.Add("pregnancy");
        }

        if (health?.IsBreastfeeding == true)
        {
            flags.Add("breastfeeding");
        }

        if (health?.HasKidneyDisease == true)
        {
            flags.Add("kidneyDisease");
        }

        if (health?.HasHeartFailure == true)
        {
            flags.Add("heartFailure");
        }

        if (health?.HasPrescribedFluidRestriction == true)
        {
            flags.Add("fluidRestriction");
        }

        if (health?.HasEatingDisorderConcern == true)
        {
            flags.Add("eatingDisorderConcern");
        }

        var freeText = string.Join(' ', new[]
        {
            health?.DoctorRestrictions,
            health?.PhysicalLimitations,
            health?.AdditionalNotes,
            health?.Medications,
            health?.InjuryDetails,
            health?.MedicalConditions is null ? null : string.Join(' ', health.MedicalConditions),
            health is null ? healthJson : null,
        }.Where(item => !string.IsNullOrWhiteSpace(item))).ToLowerInvariant();

        if (!string.IsNullOrWhiteSpace(freeText))
        {
            if (ContainsAny(freeText, "pregnan") && !flags.Contains("pregnancy"))
            {
                flags.Add("pregnancy");
            }

            if (ContainsAny(freeText, "breastfeed", "lactat") && !flags.Contains("breastfeeding"))
            {
                flags.Add("breastfeeding");
            }

            if (ContainsAny(freeText, "kidney", "renal") && !flags.Contains("kidneyDisease"))
            {
                flags.Add("kidneyDisease");
            }

            if (ContainsAny(freeText, "heart failure", "congestive heart") && !flags.Contains("heartFailure"))
            {
                flags.Add("heartFailure");
            }

            if (ContainsAny(freeText, "fluid restriction", "fluid restricted", "water restriction", "restricted fluid") && !flags.Contains("fluidRestriction"))
            {
                flags.Add("fluidRestriction");
            }

            if (ContainsAny(freeText, "eating disorder", "anorex", "bulim") && !flags.Contains("eatingDisorderConcern"))
            {
                flags.Add("eatingDisorderConcern");
            }
        }

        return flags;
    }

    private static AssessmentHealthSection? ParseHealth(string? healthJson)
    {
        if (string.IsNullOrWhiteSpace(healthJson))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<AssessmentHealthSection>(healthJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool ContainsAny(string text, params string[] tokens) =>
        tokens.Any(token => text.Contains(token, StringComparison.Ordinal));

    private static DietaryPreference? MapPreference(string? dietType) =>
        dietType?.Trim().ToLowerInvariant() switch
        {
            "vegetarian" or "eggetarian" => DietaryPreference.Vegetarian,
            "vegan" => DietaryPreference.Vegan,
            "nonvegetarian" or "non-vegetarian" or "pescatarian" => DietaryPreference.NonVegetarian,
            null or "" => null,
            _ => DietaryPreference.Custom,
        };
}
