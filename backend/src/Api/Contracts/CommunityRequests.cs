namespace LifeFitAI.Api.Contracts;

public sealed record CreateCommunityPostRequest(string PostType, string? Caption, Guid? WorkoutSessionId, Guid? ExerciseId, string? AchievementKey, bool ShareName, bool ShareDuration, bool ShareExercises, bool ShareSets, bool ShareMuscles, string? ClientRequestId);

public sealed record UpdateCommunityPostRequest(string? Caption);

public sealed record CreateCommunityCommentRequest(string Content);

public sealed record SetCommunityBlockRequest(string Kind, bool Enabled);

public sealed record CreateCommunityReportRequest(string TargetType, Guid TargetId, string Reason, string? Description);

public sealed record ResolveCommunityReportRequest(string Action);
