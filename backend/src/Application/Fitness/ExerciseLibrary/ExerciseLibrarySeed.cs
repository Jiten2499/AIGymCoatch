using LifeFitAI.Domain.Fitness;

namespace LifeFitAI.Application.Fitness.ExerciseLibrary;

/// <summary>A seed record that passed validation and is mapped to the existing catalogue fields.</summary>
public sealed record ExerciseSeedItem(
    string Name,
    string Slug,
    MuscleGroup MuscleGroup,
    ExerciseType ExerciseType,
    WorkoutDifficulty Difficulty,
    string? Equipment,
    string? Description,
    string? Instructions,
    IReadOnlyList<string> Aliases,
    IReadOnlyList<SeedMuscle> Muscles,
    SeedPrescription? Prescription);

public sealed record SeedMuscle(ExerciseMuscleRole Role, string Name);

public sealed record SeedPrescription(int? Sets, string? Reps, int? DurationSeconds, string? DurationUnit, int? RestSeconds);

public sealed record ExerciseSeedEntry(string DisplayName, ExerciseSeedItem? Item, string? InvalidReason);

public sealed record ExerciseSeedFile(IReadOnlyList<ExerciseSeedEntry> Entries);

public static class ExerciseCatalogLimits
{
    public const int MaxRecords = 1000;
    public const int MaxNameLength = 200;
    public const int MaxDescriptionLength = 1000;
    public const int MaxInstructionsLength = 2000;
    public const int MaxEquipmentLength = 100;
    public const int MaxMuscleNameLength = 100;
    public const int MaxRepsLength = 50;
    public const string NoEquipment = "None";
}

public static class ExerciseCatalogMapping
{
    public static bool TryMuscleGroup(string? value, out MuscleGroup group) => TryEnum(value, out group);

    public static bool TryExerciseType(string? value, out ExerciseType type) => TryEnum(value, out type);

    public static bool TryDifficulty(string? value, out WorkoutDifficulty difficulty) => TryEnum(value, out difficulty);

    private static bool TryEnum<T>(string? value, out T result)
        where T : struct, Enum
    {
        result = default;
        var key = Compact(value);
        if (key.Length == 0)
        {
            return false;
        }

        foreach (var candidate in Enum.GetValues<T>())
        {
            if (string.Equals(Compact(candidate.ToString()), key, StringComparison.Ordinal))
            {
                result = candidate;
                return true;
            }
        }

        return false;
    }

    private static string Compact(string? value) =>
        string.Concat((value ?? string.Empty).Where(char.IsLetterOrDigit)).ToLowerInvariant();
}
