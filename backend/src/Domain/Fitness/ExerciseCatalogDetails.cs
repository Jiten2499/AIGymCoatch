using LifeFitAI.SharedKernel.Primitives;

namespace LifeFitAI.Domain.Fitness;

/// <summary>Alternative name for a catalogue exercise. Used for duplicate detection and search.</summary>
public sealed class ExerciseAlias : BaseEntity
{
    private ExerciseAlias()
    {
    }

    public Guid ExerciseId { get; private set; }

    public string Alias { get; private set; } = string.Empty;

    public string NormalizedAlias { get; private set; } = string.Empty;

    public static ExerciseAlias Create(Guid id, Guid exerciseId, string alias, string normalizedAlias) =>
        new()
        {
            Id = id,
            ExerciseId = exerciseId,
            Alias = alias.Trim(),
            NormalizedAlias = normalizedAlias,
        };
}

/// <summary>A muscle the exercise trains, with its role. Supporting muscles are not primary targets.</summary>
public sealed class ExerciseMuscleTarget : BaseEntity
{
    private ExerciseMuscleTarget()
    {
    }

    public Guid ExerciseId { get; private set; }

    public ExerciseMuscleRole Role { get; private set; }

    public string MuscleName { get; private set; } = string.Empty;

    public int SortOrder { get; private set; }

    public static ExerciseMuscleTarget Create(Guid id, Guid exerciseId, ExerciseMuscleRole role, string muscleName, int sortOrder) =>
        new()
        {
            Id = id,
            ExerciseId = exerciseId,
            Role = role,
            MuscleName = muscleName.Trim(),
            SortOrder = sortOrder,
        };
}

/// <summary>An optional educational starting suggestion. It is never copied into a workout program automatically.</summary>
public sealed class ExerciseDefaultPrescription : BaseEntity
{
    private ExerciseDefaultPrescription()
    {
    }

    public Guid ExerciseId { get; private set; }

    public int? Sets { get; private set; }

    public string? Reps { get; private set; }

    public int? DurationSeconds { get; private set; }

    public string? DurationUnit { get; private set; }

    public int? RestSeconds { get; private set; }

    public static ExerciseDefaultPrescription Create(Guid id, Guid exerciseId, int? sets, string? reps, int? durationSeconds, string? durationUnit, int? restSeconds) =>
        new()
        {
            Id = id,
            ExerciseId = exerciseId,
            Sets = sets,
            Reps = string.IsNullOrWhiteSpace(reps) ? null : reps.Trim(),
            DurationSeconds = durationSeconds,
            DurationUnit = string.IsNullOrWhiteSpace(durationUnit) ? null : durationUnit.Trim(),
            RestSeconds = restSeconds,
        };
}
