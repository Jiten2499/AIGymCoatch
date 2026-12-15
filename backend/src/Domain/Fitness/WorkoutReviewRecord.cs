namespace LifeFitAI.Domain.Fitness;

public enum WorkoutReviewStatus
{
    Generating = 1,
    Generated = 2,
    Failed = 3,
}

/// <summary>
/// The stored AI review of one completed workout session. There is at most one row per session; the row also acts as the
/// generation lock so concurrent requests never start a second model call for the same session.
/// </summary>
public sealed class WorkoutReview
{
    /// <summary>How long a Generating row blocks a new attempt before it is treated as abandoned.</summary>
    public static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(2);

    private WorkoutReview()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public Guid TenantId { get; private set; }

    public Guid WorkoutSessionId { get; private set; }

    public WorkoutReviewStatus Status { get; private set; }

    public string? ReviewJson { get; private set; }

    public string? FailureCode { get; private set; }

    public string? PromptVersion { get; private set; }

    public string? Provider { get; private set; }

    public string? Model { get; private set; }

    public int? InputTokens { get; private set; }

    public int? OutputTokens { get; private set; }

    public DateTime GenerationStartedAt { get; private set; }

    public DateTime? GeneratedAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    public static WorkoutReview Begin(Guid id, Guid userId, Guid tenantId, Guid sessionId, DateTime utcNow) =>
        new()
        {
            Id = id,
            UserId = userId,
            TenantId = tenantId,
            WorkoutSessionId = sessionId,
            Status = WorkoutReviewStatus.Generating,
            GenerationStartedAt = utcNow,
            CreatedAt = utcNow,
            UpdatedAt = utcNow,
        };

    public bool IsInProgress(DateTime utcNow) =>
        Status == WorkoutReviewStatus.Generating && utcNow - GenerationStartedAt < StaleAfter;

    public void Restart(DateTime utcNow)
    {
        Status = WorkoutReviewStatus.Generating;
        FailureCode = null;
        GenerationStartedAt = utcNow;
        UpdatedAt = utcNow;
    }

    public void Complete(string reviewJson, string promptVersion, string? provider, string? model, int inputTokens, int outputTokens, DateTime utcNow)
    {
        Status = WorkoutReviewStatus.Generated;
        ReviewJson = reviewJson;
        PromptVersion = promptVersion;
        Provider = provider;
        Model = model;
        InputTokens = inputTokens;
        OutputTokens = outputTokens;
        FailureCode = null;
        GeneratedAt = utcNow;
        UpdatedAt = utcNow;
    }

    /// <summary>A failed regeneration keeps the earlier stored review instead of discarding it.</summary>
    public void KeepPreviousResult(DateTime utcNow)
    {
        Status = WorkoutReviewStatus.Generated;
        FailureCode = null;
        UpdatedAt = utcNow;
    }

    /// <summary>Marks only the review as failed. The workout session itself is never changed.</summary>
    public void Fail(string failureCode, DateTime utcNow)
    {
        Status = WorkoutReviewStatus.Failed;
        FailureCode = failureCode.Length <= 64 ? failureCode : failureCode[..64];
        UpdatedAt = utcNow;
    }
}
