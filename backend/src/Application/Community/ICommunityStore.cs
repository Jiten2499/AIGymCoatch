using LifeFitAI.Domain.Community;
using LifeFitAI.Domain.Fitness;

namespace LifeFitAI.Application.Community;

public interface ICommunityStore
{
    Task<CommunityPost?> FindPostAsync(Guid tenantId, Guid postId, CancellationToken cancellationToken);

    Task<CommunityPost?> FindByRequestAsync(Guid tenantId, Guid authorId, string clientRequestId, CancellationToken cancellationToken);

    Task AddPostAsync(CommunityPost post, CancellationToken cancellationToken);

    Task<CommunityPostCard?> CardAsync(Guid tenantId, Guid viewerId, Guid postId, CancellationToken cancellationToken);

    Task<CommunityFeedPage> FeedAsync(Guid tenantId, Guid viewerId, string kind, string? cursor, int take, CancellationToken cancellationToken);

    Task<CommunityFeedPage> MemberPostsAsync(Guid tenantId, Guid viewerId, Guid authorId, bool achievementsOnly, string? cursor, int take, CancellationToken cancellationToken);

    Task<CommunityCommentPage> CommentsAsync(Guid tenantId, Guid viewerId, Guid postId, string? cursor, int take, CancellationToken cancellationToken);

    Task<CommunityPostComment?> FindCommentAsync(Guid tenantId, Guid commentId, CancellationToken cancellationToken);

    Task AddCommentAsync(CommunityPostComment comment, CancellationToken cancellationToken);

    Task<bool> ToggleLikeAsync(Guid tenantId, Guid userId, Guid postId, CancellationToken cancellationToken);

    Task<bool> FollowsAsync(Guid tenantId, Guid followerId, Guid followingId, CancellationToken cancellationToken);

    Task AddFollowAsync(CommunityFollow follow, CancellationToken cancellationToken);

    Task<bool> RemoveFollowAsync(Guid tenantId, Guid followerId, Guid followingId, CancellationToken cancellationToken);

    Task<bool> IsBlockedAsync(Guid tenantId, Guid leftUserId, Guid rightUserId, CancellationToken cancellationToken);

    Task SetBlockAsync(CommunityBlock block, CancellationToken cancellationToken);

    Task<bool> ClearBlockAsync(Guid tenantId, Guid actorId, Guid targetId, CommunityBlockKind kind, CancellationToken cancellationToken);

    Task<CommunityReport?> OpenReportAsync(Guid tenantId, Guid reporterId, CommunityReportTarget targetType, Guid targetId, CancellationToken cancellationToken);

    Task AddReportAsync(CommunityReport report, CancellationToken cancellationToken);

    Task<IReadOnlyList<CommunityReportItem>> ListOpenReportsAsync(Guid tenantId, int take, CancellationToken cancellationToken);

    Task<CommunityReport?> FindReportAsync(Guid tenantId, Guid reportId, CancellationToken cancellationToken);

    Task<CommunityProfile?> ProfileAsync(Guid tenantId, Guid viewerId, Guid memberId, CancellationToken cancellationToken);

    Task<IReadOnlyList<CommunityMemberItem>> MembersAsync(Guid tenantId, Guid viewerId, string? term, CancellationToken cancellationToken);

    Task<CommunityFollowingPage> FollowingAsync(Guid tenantId, Guid viewerId, int take, CancellationToken cancellationToken);

    Task<bool> IsActiveMemberAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken);

    Task<bool> CanSeeMemberAsync(Guid viewerId, Guid memberId, CancellationToken cancellationToken);

    Task<WorkoutShareFacts?> WorkoutFactsAsync(Guid tenantId, Guid sessionId, CancellationToken cancellationToken);

    Task<RecordShareFacts?> RecordFactsAsync(Guid tenantId, Guid userId, Guid exerciseId, CancellationToken cancellationToken);

    Task<IReadOnlyList<CommunityShareAchievement>> AchievementsAsync(Guid tenantId, Guid userId, DateTime utcNow, CancellationToken cancellationToken);

    Task<CommunityShareOptions> ShareOptionsAsync(Guid tenantId, Guid userId, DateTime utcNow, CancellationToken cancellationToken);

    Task AddMediaAsync(CommunityPostMedia media, CancellationToken cancellationToken);

    Task<CommunityPostMedia?> ActiveMediaAsync(Guid tenantId, Guid postId, CancellationToken cancellationToken);

    Task<CommunityPostMedia?> FindMediaAsync(Guid tenantId, Guid mediaId, CancellationToken cancellationToken);

    Task<bool> NotifyAsync(Notification notification, CancellationToken cancellationToken);

    Task<CommunityNotificationPage> NotificationsAsync(Guid tenantId, Guid userId, string? cursor, int take, CancellationToken cancellationToken);

    Task MarkCommunityReadAsync(Guid tenantId, Guid userId, DateTime utcNow, CancellationToken cancellationToken);

    Task<int> UnreadCountAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken);

    Task SaveAsync(CancellationToken cancellationToken);
}
