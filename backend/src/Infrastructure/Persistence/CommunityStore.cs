using LifeFitAI.Application.Community;
using LifeFitAI.Domain.Community;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Infrastructure.Persistence;

public sealed partial class CommunityStore : ICommunityStore
{
    private readonly ApplicationDbContext _db;

    public CommunityStore(ApplicationDbContext db) => _db = db;

    public Task SaveAsync(CancellationToken cancellationToken) => _db.SaveChangesAsync(cancellationToken);

    public Task<CommunityPost?> FindPostAsync(Guid tenantId, Guid postId, CancellationToken cancellationToken) =>
        _db.CommunityPosts.FirstOrDefaultAsync(post => post.TenantId == tenantId && post.Id == postId, cancellationToken);

    public Task<CommunityPost?> FindByRequestAsync(Guid tenantId, Guid authorId, string clientRequestId, CancellationToken cancellationToken) =>
        _db.CommunityPosts.FirstOrDefaultAsync(post => post.TenantId == tenantId && post.AuthorUserId == authorId && post.ClientRequestId == clientRequestId, cancellationToken);

    public Task AddPostAsync(CommunityPost post, CancellationToken cancellationToken) =>
        _db.CommunityPosts.AddAsync(post, cancellationToken).AsTask();

    public async Task<CommunityPostCard?> CardAsync(Guid tenantId, Guid viewerId, Guid postId, CancellationToken cancellationToken)
    {
        var post = await _db.CommunityPosts.AsNoTracking().FirstOrDefaultAsync(item => item.TenantId == tenantId && item.Id == postId, cancellationToken).ConfigureAwait(false);
        if (post is null)
        {
            return null;
        }

        var cards = await CardsAsync(tenantId, viewerId, [post], cancellationToken).ConfigureAwait(false);
        return cards.FirstOrDefault();
    }

    public Task<CommunityFeedPage> FeedAsync(Guid tenantId, Guid viewerId, string kind, string? cursor, int take, CancellationToken cancellationToken)
    {
        var query = Visible(_db.CommunityPosts.AsNoTracking().Where(post => post.TenantId == tenantId && post.Status == CommunityPostStatus.Published), tenantId, viewerId);
        if (kind == CommunityKinds.Following)
        {
            query = query.Where(post => _db.CommunityFollows.Any(follow => follow.TenantId == tenantId && follow.FollowerUserId == viewerId && follow.FollowingUserId == post.AuthorUserId));
        }

        if (kind == CommunityKinds.Achievements)
        {
            query = query.Where(post => post.PostType == CommunityPostType.PersonalRecord || post.PostType == CommunityPostType.Achievement);
        }

        return PageAsync(tenantId, viewerId, query, cursor, take, cancellationToken);
    }

    public Task<CommunityFeedPage> MemberPostsAsync(Guid tenantId, Guid viewerId, Guid authorId, bool achievementsOnly, string? cursor, int take, CancellationToken cancellationToken)
    {
        var query = Visible(_db.CommunityPosts.AsNoTracking().Where(post => post.TenantId == tenantId && post.AuthorUserId == authorId && post.Status == CommunityPostStatus.Published), tenantId, viewerId);
        if (achievementsOnly)
        {
            query = query.Where(post => post.PostType == CommunityPostType.PersonalRecord || post.PostType == CommunityPostType.Achievement);
        }

        return PageAsync(tenantId, viewerId, query, cursor, take, cancellationToken);
    }

    private IQueryable<CommunityPost> Visible(IQueryable<CommunityPost> query, Guid tenantId, Guid viewerId) =>
        query.Where(post =>
            UserVisibilityQuery.Visible(_db, viewerId).Any(user => user.Id == post.AuthorUserId)
            && !_db.CommunityBlocks.Any(block =>
                block.TenantId == tenantId
                && ((block.ActorUserId == viewerId && block.TargetUserId == post.AuthorUserId)
                    || (block.Kind == CommunityBlockKind.Block && block.ActorUserId == post.AuthorUserId && block.TargetUserId == viewerId))));

    private async Task<CommunityFeedPage> PageAsync(Guid tenantId, Guid viewerId, IQueryable<CommunityPost> query, string? cursor, int take, CancellationToken cancellationToken)
    {
        var size = Math.Clamp(take, 1, 30);
        if (CommunityCursor.TryParse(cursor, out var publishedAt, out var id))
        {
            query = query.Where(post => CommunitySql.OlderThan(post.PublishedAt, post.Id, publishedAt, id));
        }

        var rows = await query.OrderByDescending(post => post.PublishedAt).ThenByDescending(post => post.Id).Take(size + 1).ToListAsync(cancellationToken).ConfigureAwait(false);
        var page = rows.Take(size).ToArray();
        var cards = await CardsAsync(tenantId, viewerId, page, cancellationToken).ConfigureAwait(false);
        var next = rows.Count > size ? CommunityCursor.Format(page[^1].PublishedAt, page[^1].Id) : null;
        return new CommunityFeedPage(cards, next, await UnreadCountAsync(tenantId, viewerId, cancellationToken).ConfigureAwait(false));
    }

    private async Task<IReadOnlyList<CommunityPostCard>> CardsAsync(Guid tenantId, Guid viewerId, IReadOnlyList<CommunityPost> posts, CancellationToken cancellationToken)
    {
        if (posts.Count == 0)
        {
            return [];
        }

        var ids = posts.Select(post => post.Id).ToArray();
        var authorIds = posts.Select(post => post.AuthorUserId).Distinct().ToArray();
        var gym = await _db.Tenants.AsNoTracking().Where(tenant => tenant.Id == tenantId).Select(tenant => tenant.Name).FirstAsync(cancellationToken).ConfigureAwait(false);
        var authors = await _db.Users.AsNoTracking().Where(user => authorIds.Contains(user.Id)).Select(user => new { user.Id, user.FirstName, user.LastName, user.PhotoStorageKey }).ToListAsync(cancellationToken).ConfigureAwait(false);
        var likes = await _db.CommunityPostLikes.AsNoTracking().Where(like => ids.Contains(like.PostId)).GroupBy(like => like.PostId).Select(group => new { group.Key, Count = group.Count() }).ToListAsync(cancellationToken).ConfigureAwait(false);
        var comments = await _db.CommunityPostComments.AsNoTracking().Where(comment => ids.Contains(comment.PostId)).GroupBy(comment => comment.PostId).Select(group => new { group.Key, Count = group.Count() }).ToListAsync(cancellationToken).ConfigureAwait(false);
        var mine = await _db.CommunityPostLikes.AsNoTracking().Where(like => like.UserId == viewerId && ids.Contains(like.PostId)).Select(like => like.PostId).ToListAsync(cancellationToken).ConfigureAwait(false);
        var media = await _db.CommunityPostMedia.AsNoTracking().Where(item => ids.Contains(item.PostId)).OrderBy(item => item.DisplayOrder).ToListAsync(cancellationToken).ConfigureAwait(false);
        return posts.Select(post =>
        {
            var author = authors.FirstOrDefault(item => item.Id == post.AuthorUserId);
            var photo = media.FirstOrDefault(item => item.PostId == post.Id);
            CommunityWorkoutCard? workout = post.PostType == CommunityPostType.Workout
                ? new CommunityWorkoutCard(post.ShareName, post.ShareDurationSeconds, post.ShareExerciseCount, post.ShareSetCount, post.ShareMuscles, post.ShareCompletedAt)
                : null;
            CommunityAchievementCard? achievement = post.AchievementTitle is null || post.AchievementAt is null
                ? null
                : new CommunityAchievementCard(post.AchievementKey, post.AchievementTitle, post.AchievementDescription ?? string.Empty, post.AchievementAt.Value);
            return new CommunityPostCard(
                post.Id,
                post.PostType.ToString(),
                post.Caption,
                post.PublishedAt,
                post.AuthorUserId,
                DisplayName(author?.FirstName, author?.LastName),
                !string.IsNullOrWhiteSpace(author?.PhotoStorageKey),
                gym,
                likes.FirstOrDefault(item => item.Key == post.Id)?.Count ?? 0,
                comments.FirstOrDefault(item => item.Key == post.Id)?.Count ?? 0,
                mine.Contains(post.Id),
                photo?.Id,
                photo?.ContentType,
                workout,
                achievement);
        }).ToArray();
    }

    internal static string DisplayName(string? firstName, string? lastName)
    {
        var name = $"{firstName} {lastName}".Trim();
        return string.IsNullOrWhiteSpace(name) ? "Member" : name;
    }
}
