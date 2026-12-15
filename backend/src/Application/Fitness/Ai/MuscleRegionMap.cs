using LifeFitAI.Application.Fitness;

namespace LifeFitAI.Application.Fitness.Ai;

/// <summary>
/// Maps catalogue muscle names onto the muscle ids used by the body map and exercise library.
/// </summary>
public static class MuscleRegionMap
{
    public static readonly string[] Selectable =
    [
        "shoulders", "chest", "biceps", "forearms", "core_abs", "obliques", "quadriceps", "hip_flexors", "adductors", "abductors",
        "upper_back", "lats", "middle_back", "lower_back", "triceps", "glutes", "hamstrings", "calves",
    ];

    private static readonly Dictionary<string, string> Aliases = BuildAliases();

    public static bool IsSelectable(string? id) => id is not null && Selectable.Contains(id, StringComparer.Ordinal);

    public static string? FromAnatomicalName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var key = Normalize(name);
        if (Aliases.TryGetValue(key, out var id))
        {
            return id;
        }

        return IsSelectable(key.Replace(' ', '_')) ? key.Replace(' ', '_') : null;
    }

    public static IReadOnlyList<string> FromCoarseGroup(string? muscleGroup) => muscleGroup switch
    {
        "Chest" => ["chest"],
        "Back" => ["upper_back", "lats", "middle_back", "lower_back"],
        "Shoulders" => ["shoulders"],
        "Biceps" => ["biceps"],
        "Triceps" => ["triceps"],
        "Legs" => ["quadriceps", "hamstrings", "calves"],
        "Glutes" => ["glutes"],
        "Core" => ["core_abs", "obliques"],
        "Arms" => ["biceps", "triceps", "forearms"],
        "FullBody" => Selectable,
        _ => [],
    };

    public static IReadOnlyList<(string Id, bool Primary)> Assign(string coarseGroup, IReadOnlyList<CatalogMuscleTarget> targets)
    {
        var assigned = new List<(string Id, bool Primary)>();
        foreach (var target in targets)
        {
            var id = FromAnatomicalName(target.MuscleName);
            if (!IsSelectable(id))
            {
                continue;
            }

            var primary = string.Equals(target.Role, "Primary", StringComparison.OrdinalIgnoreCase);
            if (assigned.Any(item => item.Id == id && item.Primary == primary))
            {
                continue;
            }

            if (primary)
            {
                assigned.RemoveAll(item => item.Id == id);
            }
            else if (assigned.Any(item => item.Id == id && item.Primary))
            {
                continue;
            }

            assigned.Add((id!, primary));
        }

        if (assigned.Count > 0)
        {
            return assigned;
        }

        return FromCoarseGroup(coarseGroup).Select(id => (id, true)).ToArray();
    }

    private static Dictionary<string, string> BuildAliases()
    {
        var pairs = new (string Name, string Id)[]
        {
            ("Pectoralis major", "chest"), ("Clavicular pectoralis major", "chest"), ("Pectoralis major – clavicular portion", "chest"),
            ("Pectoralis major – sternocostal portion", "chest"), ("Pectoralis minor", "chest"), ("Upper pectoralis major", "chest"),
            ("Anterior deltoid", "shoulders"), ("Lateral deltoid", "shoulders"), ("Posterior deltoid", "shoulders"),
            ("Deltoids", "shoulders"), ("Shoulders", "shoulders"), ("Shoulder muscles", "shoulders"),
            ("Biceps", "biceps"), ("Biceps brachii", "biceps"), ("Brachialis", "biceps"),
            ("Triceps", "triceps"), ("Triceps brachii", "triceps"), ("Triceps brachii – long head", "triceps"), ("Long head of triceps", "triceps"), ("Other triceps heads", "triceps"), ("Anconeus", "triceps"),
            ("Forearms", "forearms"), ("Forearm flexors", "forearms"), ("Brachioradialis", "forearms"),
            ("Rectus abdominis", "core_abs"), ("Rectus abdominis – gentle lengthening", "core_abs"), ("Abdominal muscles – movement control", "core_abs"),
            ("Core", "core_abs"), ("Core stabilizers", "core_abs"), ("Transverse abdominis", "core_abs"), ("Obliques", "obliques"),
            ("Quadriceps", "quadriceps"), ("Rectus femoris", "quadriceps"),
            ("Hip flexors", "hip_flexors"), ("Iliopsoas", "hip_flexors"), ("Iliacus", "hip_flexors"), ("Psoas major", "hip_flexors"),
            ("Adductors", "adductors"), ("Adductor magnus", "adductors"), ("Adductor longus", "adductors"), ("Adductor brevis", "adductors"), ("Gracilis", "adductors"), ("Pectineus", "adductors"),
            ("Hip abductors", "abductors"), ("Tensor fasciae latae", "abductors"), ("Gluteus minimus", "abductors"),
            ("Hamstrings", "hamstrings"), ("Hamstrings – dynamic lengthening", "hamstrings"),
            ("Glutes", "glutes"), ("Gluteals", "glutes"), ("Gluteus maximus", "glutes"), ("Gluteus medius", "glutes"),
            ("Calves", "calves"), ("Gastrocnemius", "calves"), ("Soleus", "calves"), ("Soleus – mobility demand", "calves"),
            ("Latissimus dorsi", "lats"), ("Teres major", "lats"),
            ("Trapezius", "upper_back"), ("Upper trapezius", "upper_back"), ("Upper back", "upper_back"), ("Levator scapulae", "upper_back"),
            ("Rhomboids", "middle_back"), ("Middle trapezius", "middle_back"), ("Middle and lower trapezius", "middle_back"), ("Lower trapezius", "middle_back"),
            ("Erector spinae", "lower_back"), ("Erector spinae – gentle lengthening", "lower_back"), ("Spinal erectors", "lower_back"),
            ("Multifidus", "lower_back"), ("Quadratus lumborum", "lower_back"), ("Serratus anterior", "chest"),
        };
        return pairs.ToDictionary(pair => Normalize(pair.Name), pair => pair.Id, StringComparer.Ordinal);
    }

    private static string Normalize(string value)
    {
        var chars = value.Trim().ToLowerInvariant().Select(character => char.IsLetterOrDigit(character) ? character : ' ').ToArray();
        return string.Join(' ', new string(chars).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
