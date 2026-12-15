namespace LifeFitAI.Application.Fitness.Ai;

public static class MuscleWorkoutComposer
{
    public const string LibraryWarning = "This workout was built from your exercise library for the selected muscles.";

    public static MuscleWorkoutDraft Compose(string goal, string level, int minutes, IReadOnlyList<string> muscles, IReadOnlyList<MuscleMatchExercise> candidates, string? warning)
    {
        var picked = Pick(muscles, candidates, MuscleWorkoutMatcher.MaxExercises(minutes));
        var (sets, reps, restSeconds) = Prescription(goal, level);
        var labels = muscles.Select(Label).ToArray();
        var title = labels.Length switch
        {
            1 => $"{labels[0]} workout",
            2 => $"{labels[0]} and {labels[1]} workout",
            _ => "Targeted muscle workout",
        };
        var description = $"{level} session for {string.Join(", ", labels)}.";
        var note = string.IsNullOrWhiteSpace(warning) ? LibraryWarning : warning;
        var exercises = picked.Select(item => new MuscleWorkoutDraftExercise(item.ExerciseId, sets, reps, null, restSeconds, null)).ToArray();
        return new MuscleWorkoutDraft(title, description, note, exercises);
    }

    private static List<MuscleMatchExercise> Pick(IReadOnlyList<string> muscles, IReadOnlyList<MuscleMatchExercise> candidates, int limit)
    {
        var picked = new List<MuscleMatchExercise>();
        var seen = new HashSet<Guid>();
        var pools = muscles.Select(id => candidates.Where(item => item.PrimaryMatch && item.MatchedMuscles.Contains(id, StringComparer.Ordinal)).ToList()).ToList();
        var index = 0;
        var added = true;
        while (picked.Count < limit && added)
        {
            added = false;
            foreach (var pool in pools)
            {
                if (picked.Count >= limit || index >= pool.Count)
                {
                    continue;
                }

                var item = pool[index];
                if (seen.Add(item.ExerciseId))
                {
                    picked.Add(item);
                    added = true;
                }
            }

            index++;
        }

        foreach (var item in candidates)
        {
            if (picked.Count >= limit)
            {
                break;
            }

            if (seen.Add(item.ExerciseId))
            {
                picked.Add(item);
            }
        }

        return picked;
    }

    private static (int Sets, int Reps, int RestSeconds) Prescription(string goal, string level)
    {
        var fatLoss = string.Equals(goal, "FatLoss", StringComparison.Ordinal);
        var strength = string.Equals(goal, "Strength", StringComparison.Ordinal);
        var sets = strength && !string.Equals(level, "Beginner", StringComparison.Ordinal) ? 5 : string.Equals(level, "Advanced", StringComparison.Ordinal) ? 4 : 3;
        var reps = fatLoss ? 12 : strength ? 5 : string.Equals(level, "Beginner", StringComparison.Ordinal) ? 10 : 8;
        var rest = fatLoss ? 45 : strength ? 120 : 75;
        return (sets, reps, rest);
    }

    private static string Label(string id) => id switch
    {
        "core_abs" => "Abs",
        "upper_back" => "Trapezius",
        "lats" => "Back",
        "lower_back" => "Lower back",
        "quadriceps" => "Quadriceps",
        _ => string.IsNullOrEmpty(id) ? "Muscle" : char.ToUpperInvariant(id[0]) + id[1..].Replace('_', ' '),
    };
}
