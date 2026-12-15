using LifeFitAI.Application.Fitness;

namespace LifeFitAI.Application.Fitness.Ai;

public sealed record MuscleMatchExercise(Guid ExerciseId, string Name, string MuscleGroup, string? Equipment, string Difficulty, bool PrimaryMatch, IReadOnlyList<string> MatchedMuscles);

public sealed record MuscleMatchResult(
    IReadOnlyList<string> Equipment,
    IReadOnlyList<MuscleMatchExercise> Primary,
    IReadOnlyList<MuscleMatchExercise> Secondary,
    IReadOnlyList<string> UnsupportedMuscles);

public static class MuscleWorkoutMatcher
{
    public const string Bodyweight = "Bodyweight";

    public static readonly int[] Durations = [15, 30, 45, 60, 75, 90];

    public static int MaxExercises(int minutes) => minutes switch
    {
        <= 15 => 4,
        <= 30 => 6,
        <= 45 => 8,
        <= 60 => 10,
        <= 75 => 12,
        _ => 14,
    };

    public static IReadOnlyList<string> EquipmentOptions(IReadOnlyList<CatalogMuscleExercise> exercises)
    {
        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var exercise in exercises)
        {
            foreach (var token in Tokens(exercise.Equipment))
            {
                names.Add(token.Equals("None", StringComparison.OrdinalIgnoreCase) ? Bodyweight : token);
            }
        }

        return names.ToArray();
    }

    public static MuscleMatchResult Match(IReadOnlyList<CatalogMuscleExercise> exercises, IReadOnlyCollection<string> selected, IReadOnlyCollection<string> equipment, string level, IReadOnlyCollection<string> excludedNames)
    {
        var chosen = selected.Where(MuscleRegionMap.IsSelectable).Distinct(StringComparer.Ordinal).ToArray();
        var chosenSet = chosen.ToHashSet(StringComparer.Ordinal);
        var equipmentSet = equipment.Where(item => !string.IsNullOrWhiteSpace(item)).Select(item => item.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var excluded = excludedNames.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var rank = LevelRank(level);
        var primary = new List<MuscleMatchExercise>();
        var secondary = new List<MuscleMatchExercise>();
        foreach (var exercise in exercises.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (LevelRank(exercise.Difficulty) > rank || excluded.Contains(exercise.Name) || !EquipmentFits(exercise.Equipment, equipmentSet))
            {
                continue;
            }

            var assigned = MuscleRegionMap.Assign(exercise.MuscleGroup, exercise.Targets);
            var hits = assigned.Where(item => chosenSet.Contains(item.Id)).ToArray();
            if (chosenSet.Count > 0 && hits.Length == 0)
            {
                continue;
            }

            var match = new MuscleMatchExercise(exercise.Id, exercise.Name, exercise.MuscleGroup, exercise.Equipment, exercise.Difficulty, hits.Any(item => item.Primary), hits.Select(item => item.Id).Distinct(StringComparer.Ordinal).ToArray());
            if (chosenSet.Count == 0)
            {
                continue;
            }

            (match.PrimaryMatch ? primary : secondary).Add(match);
        }

        var covered = primary.SelectMany(item => item.MatchedMuscles).Concat(secondary.SelectMany(item => item.MatchedMuscles)).ToHashSet(StringComparer.Ordinal);
        var unsupported = chosen.Where(id => !covered.Contains(id)).ToArray();
        return new MuscleMatchResult(EquipmentOptions(exercises), primary, secondary, unsupported);
    }

    public static bool EquipmentFits(string? equipment, IReadOnlySet<string> selected)
    {
        if (selected.Count == 0)
        {
            return true;
        }

        var tokens = Tokens(equipment);
        var bodyweight = tokens.Count == 0 || tokens.All(token => token.Equals("None", StringComparison.OrdinalIgnoreCase) || token.Equals(Bodyweight, StringComparison.OrdinalIgnoreCase));
        if (bodyweight && selected.Contains(Bodyweight))
        {
            return true;
        }

        return tokens.Any(token => selected.Contains(token));
    }

    private static List<string> Tokens(string? equipment) =>
        string.IsNullOrWhiteSpace(equipment)
            ? []
            : equipment.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(token => token.Length > 0).ToList();

    private static int LevelRank(string? level) => level switch
    {
        "Beginner" => 1,
        "Intermediate" => 2,
        "Advanced" => 3,
        _ => 4,
    };
}
