using LifeFitAI.Domain.Fitness;
using LifeFitAI.SharedKernel.Results;

namespace LifeFitAI.Application.Fitness.Ai;

public static class WorkoutReviewStates
{
    public const string NotGenerated = "NotGenerated";
}

public static class WorkoutReviewErrors
{
    public static readonly Error NotEligible = new("ai.review_not_eligible", "Only a completed workout can be reviewed.");
    public static readonly Error NoCompletedWorkout = new("ai.review_not_found", "No completed workout is available to review yet.");
}

/// <summary>Measurements recorded in the session or derived from them by the backend. Never produced by the model.</summary>
public sealed record WorkoutReviewFacts(
    string? WorkoutName,
    DateTime? StartedAt,
    DateTime? CompletedAt,
    int? DurationMinutes,
    IReadOnlyList<string> MuscleGroups,
    int ExercisesCompleted,
    int ExercisesLogged,
    int SetsCompleted,
    int SetsLogged,
    decimal? AverageRpe,
    string? Intensity,
    WorkoutVolumeComparison? PreviousComparison);

/// <summary>Compares total completed volume (reps x weight) with the latest earlier completed session of the same planned day.</summary>
public sealed record WorkoutVolumeComparison(Guid PreviousSessionId, DateTime? PreviousCompletedAt, decimal CurrentVolume, decimal PreviousVolume, decimal ChangePercent);

public sealed record WorkoutReviewRecommendation(string Category, string Title, string Description);

/// <summary>Validated AI observations and suggestions. These are opinions, not recorded data.</summary>
public sealed record WorkoutReviewAnalysis(
    string Summary,
    IReadOnlyList<string> Strengths,
    IReadOnlyList<string> Improvements,
    IReadOnlyList<string> Insights,
    IReadOnlyList<WorkoutReviewRecommendation> Recommendations);

public sealed record WorkoutReviewResponse(
    Guid WorkoutSessionId,
    string Status,
    string? FailureCode,
    DateTime? GeneratedAt,
    WorkoutReviewFacts Facts,
    WorkoutReviewAnalysis? Analysis);

public interface IWorkoutReviewRepository
{
    Task<WorkoutReview?> GetBySessionAsync(Guid tenantId, Guid userId, Guid sessionId, CancellationToken cancellationToken);

    /// <summary>Reads the current stored state without tracking, for use after a lost generation race.</summary>
    Task<WorkoutReview?> GetSnapshotBySessionAsync(Guid tenantId, Guid userId, Guid sessionId, CancellationToken cancellationToken);

    Task AddAsync(WorkoutReview review, CancellationToken cancellationToken);
}
