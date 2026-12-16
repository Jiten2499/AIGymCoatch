using LifeFitAI.SharedKernel.Primitives;

namespace LifeFitAI.Domain.Community;

public sealed class CommunityPost : BaseEntity
{
    private CommunityPost()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid AuthorUserId { get; private set; }

    public CommunityPostType PostType { get; private set; }

    public string? Caption { get; private set; }

    public CommunityPostStatus Status { get; private set; }

    public string? ClientRequestId { get; private set; }

    public DateTime PublishedAt { get; private set; }

    public Guid? WorkoutSessionId { get; private set; }

    public string? ShareName { get; private set; }

    public int? ShareDurationSeconds { get; private set; }

    public int? ShareExerciseCount { get; private set; }

    public int? ShareSetCount { get; private set; }

    public string? ShareMuscles { get; private set; }

    public DateTime? ShareCompletedAt { get; private set; }

    public string? AchievementKey { get; private set; }

    public string? AchievementTitle { get; private set; }

    public string? AchievementDescription { get; private set; }

    public DateTime? AchievementAt { get; private set; }

    public static CommunityPost Publish(
        Guid id,
        Guid tenantId,
        Guid authorUserId,
        CommunityPostType postType,
        string? caption,
        string? clientRequestId,
        DateTime publishedAt,
        Guid? workoutSessionId,
        string? shareName,
        int? shareDurationSeconds,
        int? shareExerciseCount,
        int? shareSetCount,
        string? shareMuscles,
        DateTime? shareCompletedAt,
        string? achievementKey,
        string? achievementTitle,
        string? achievementDescription,
        DateTime? achievementAt) =>
        new()
        {
            Id = id,
            TenantId = tenantId,
            AuthorUserId = authorUserId,
            PostType = postType,
            Caption = string.IsNullOrWhiteSpace(caption) ? null : caption,
            ClientRequestId = clientRequestId,
            Status = CommunityPostStatus.Published,
            PublishedAt = publishedAt,
            WorkoutSessionId = workoutSessionId,
            ShareName = shareName,
            ShareDurationSeconds = shareDurationSeconds,
            ShareExerciseCount = shareExerciseCount,
            ShareSetCount = shareSetCount,
            ShareMuscles = shareMuscles,
            ShareCompletedAt = shareCompletedAt,
            AchievementKey = achievementKey,
            AchievementTitle = achievementTitle,
            AchievementDescription = achievementDescription,
            AchievementAt = achievementAt,
        };

    public bool EditCaption(Guid userId, string? caption)
    {
        if (AuthorUserId != userId || Status != CommunityPostStatus.Published)
        {
            return false;
        }

        Caption = string.IsNullOrWhiteSpace(caption) ? null : caption;
        return true;
    }

    public void Hide() => Status = CommunityPostStatus.Hidden;

    public void Remove(DateTime utcNow)
    {
        Status = CommunityPostStatus.Removed;
        SoftDelete(utcNow);
    }
}
