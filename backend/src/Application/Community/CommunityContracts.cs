using LifeFitAI.Domain.Community;

namespace LifeFitAI.Application.Community;

public sealed record CommunityWorkoutCard(string? Name, int? DurationSeconds, int? ExerciseCount, int? SetCount, string? Muscles, DateTime? CompletedAt);

public sealed record CommunityAchievementCard(string? Key, string Title, string Description, DateTime AchievedAt);

public sealed record CommunityPostCard(
    Guid Id,
    string PostType,
    string? Caption,
    DateTime PublishedAt,
    Guid AuthorUserId,
    string AuthorName,
    bool AuthorHasPhoto,
    string GymName,
    int LikeCount,
    int CommentCount,
    bool LikedByMe,
    Guid? MediaId,
    string? MediaContentType,
    CommunityWorkoutCard? Workout,
    CommunityAchievementCard? Achievement);

public sealed record CommunityFeedPage(IReadOnlyList<CommunityPostCard> Items, string? NextCursor, int UnreadCount);

public sealed record CommunityCommentItem(Guid Id, Guid PostId, Guid AuthorUserId, string AuthorName, bool AuthorHasPhoto, string Content, DateTime CreatedAt);

public sealed record CommunityCommentPage(IReadOnlyList<CommunityCommentItem> Items, string? NextCursor);

public sealed record CommunityProfile(Guid UserId, string DisplayName, string GymName, DateTime? JoinedAt, int PostCount, int FollowerCount, int FollowingCount, bool IsSelf, bool IsFollowing, bool IsBlocked, bool HasPhoto);

public sealed record CommunityMemberItem(Guid UserId, string DisplayName, bool HasPhoto, bool IsFollowing);

public sealed record CommunityFollowingPage(IReadOnlyList<CommunityMemberItem> Items, int Total);

public sealed record CommunityShareSession(Guid Id, string Name, DateTime CompletedAt, int DurationSeconds, int ExerciseCount, int SetCount, string Muscles);

public sealed record CommunityShareRecord(Guid ExerciseId, string ExerciseName, decimal? Weight, int? Reps, DateTime AchievedAt);

public sealed record CommunityShareAchievement(string Key, string Title, string Description, DateTime AchievedAt);

public sealed record CommunityShareOptions(IReadOnlyList<CommunityShareSession> Sessions, IReadOnlyList<CommunityShareRecord> Records, IReadOnlyList<CommunityShareAchievement> Achievements);

public sealed record CommunityNotificationItem(Guid Id, string Type, string Title, string Message, bool IsRead, DateTime CreatedAt, string? ReferenceType, Guid? ReferenceId);

public sealed record CommunityNotificationPage(IReadOnlyList<CommunityNotificationItem> Items, string? NextCursor, int UnreadCount);

public sealed record CommunityReportItem(Guid Id, string TargetType, Guid TargetId, string Reason, string? Description, string Status, DateTime CreatedAt, Guid ReporterUserId);

public sealed record WorkoutShareFacts(Guid SessionId, Guid OwnerUserId, bool Completed, string Name, int DurationSeconds, int ExerciseCount, int SetCount, string Muscles, DateTime CompletedAt);

public sealed record RecordShareFacts(Guid ExerciseId, string ExerciseName, decimal? Weight, int? Reps, DateTime AchievedAt);

public static class CommunityCursor
{
    public static string Format(DateTime publishedAt, Guid id) => $"{publishedAt.Ticks}:{id:N}";

    public static bool TryParse(string? cursor, out DateTime publishedAt, out Guid id)
    {
        publishedAt = default;
        id = Guid.Empty;
        if (string.IsNullOrWhiteSpace(cursor))
        {
            return false;
        }

        var split = cursor.Split(':');
        if (split.Length != 2 || !long.TryParse(split[0], out var ticks) || !Guid.TryParse(split[1], out id))
        {
            return false;
        }

        publishedAt = new DateTime(ticks, DateTimeKind.Utc);
        return true;
    }
}

public static class CommunityKinds
{
    public const string ForYou = "for-you";

    public const string Following = "following";

    public const string Achievements = "achievements";

    public static bool Known(string? kind) =>
        kind is ForYou or Following or Achievements;
}
