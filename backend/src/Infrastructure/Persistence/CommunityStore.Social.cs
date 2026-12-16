using LifeFitAI.Application.Community;
using LifeFitAI.Domain.Community;
using LifeFitAI.Domain.Fitness;
using Microsoft.EntityFrameworkCore;

namespace LifeFitAI.Infrastructure.Persistence;

public sealed partial class CommunityStore
{
    private static readonly NotificationType[] CommunityNotificationTypes =
    [
        NotificationType.CommunityLike,
        NotificationType.CommunityComment,
        NotificationType.CommunityFollow,
        NotificationType.CommunityModeration,
    ];

    public async Task<CommunityCommentPage> CommentsAsync(Guid tenantId, Guid viewerId, Guid postId, string? cursor, int take, CancellationToken cancellationToken)
    {
        var size = Math.Clamp(take, 1, 30);
        var visible = UserVisibilityQuery.Visible(_db, viewerId).Select(user => user.Id);
        var query = _db.CommunityPostComments.AsNoTracking().Where(comment =>
            comment.TenantId == tenantId
            && comment.PostId == postId
            && visible.Contains(comment.UserId)
            && !_db.CommunityBlocks.Any(block =>
                block.TenantId == tenantId
                && block.Kind == CommunityBlockKind.Block
                && ((block.ActorUserId == viewerId && block.TargetUserId == comment.UserId)
                    || (block.ActorUserId == comment.UserId && block.TargetUserId == viewerId))));
        if (CommunityCursor.TryParse(cursor, out var createdAt, out var id))
        {
            query = query.Where(comment => CommunitySql.OlderThan(comment.CreatedAt, comment.Id, createdAt, id));
        }

        var rows = await query.OrderByDescending(comment => comment.CreatedAt).ThenByDescending(comment => comment.Id).Take(size + 1).ToListAsync(cancellationToken).ConfigureAwait(false);
        var page = rows.Take(size).ToArray();
        var authorIds = page.Select(comment => comment.UserId).Distinct().ToArray();
        var authors = await _db.Users.AsNoTracking().Where(user => authorIds.Contains(user.Id)).Select(user => new { user.Id, user.FirstName, user.LastName, user.PhotoStorageKey }).ToListAsync(cancellationToken).ConfigureAwait(false);
        var items = page.Select(comment =>
        {
            var author = authors.FirstOrDefault(item => item.Id == comment.UserId);
            return new CommunityCommentItem(comment.Id, comment.PostId, comment.UserId, DisplayName(author?.FirstName, author?.LastName), !string.IsNullOrWhiteSpace(author?.PhotoStorageKey), comment.Content, comment.CreatedAt);
        }).ToArray();
        var next = rows.Count > size ? CommunityCursor.Format(page[^1].CreatedAt, page[^1].Id) : null;
        return new CommunityCommentPage(items, next);
    }

    public Task<CommunityPostComment?> FindCommentAsync(Guid tenantId, Guid commentId, CancellationToken cancellationToken) =>
        _db.CommunityPostComments.FirstOrDefaultAsync(comment => comment.TenantId == tenantId && comment.Id == commentId, cancellationToken);

    public Task AddCommentAsync(CommunityPostComment comment, CancellationToken cancellationToken) =>
        _db.CommunityPostComments.AddAsync(comment, cancellationToken).AsTask();

    public async Task<bool> ToggleLikeAsync(Guid tenantId, Guid userId, Guid postId, CancellationToken cancellationToken)
    {
        var existing = await _db.CommunityPostLikes.FirstOrDefaultAsync(like => like.TenantId == tenantId && like.PostId == postId && like.UserId == userId, cancellationToken).ConfigureAwait(false);
        if (existing is not null)
        {
            existing.SoftDelete(DateTime.UtcNow);
            return false;
        }

        await _db.CommunityPostLikes.AddAsync(CommunityPostLike.Create(Guid.NewGuid(), tenantId, postId, userId), cancellationToken).ConfigureAwait(false);
        return true;
    }

    public Task<bool> FollowsAsync(Guid tenantId, Guid followerId, Guid followingId, CancellationToken cancellationToken) =>
        _db.CommunityFollows.AnyAsync(follow => follow.TenantId == tenantId && follow.FollowerUserId == followerId && follow.FollowingUserId == followingId, cancellationToken);

    public Task AddFollowAsync(CommunityFollow follow, CancellationToken cancellationToken) =>
        _db.CommunityFollows.AddAsync(follow, cancellationToken).AsTask();

    public async Task<bool> RemoveFollowAsync(Guid tenantId, Guid followerId, Guid followingId, CancellationToken cancellationToken)
    {
        var follow = await _db.CommunityFollows.FirstOrDefaultAsync(item => item.TenantId == tenantId && item.FollowerUserId == followerId && item.FollowingUserId == followingId, cancellationToken).ConfigureAwait(false);
        if (follow is null)
        {
            return false;
        }

        follow.SoftDelete(DateTime.UtcNow);
        return true;
    }

    public Task<bool> IsBlockedAsync(Guid tenantId, Guid leftUserId, Guid rightUserId, CancellationToken cancellationToken) =>
        _db.CommunityBlocks.AnyAsync(block => block.TenantId == tenantId && block.Kind == CommunityBlockKind.Block && ((block.ActorUserId == leftUserId && block.TargetUserId == rightUserId) || (block.ActorUserId == rightUserId && block.TargetUserId == leftUserId)), cancellationToken);

    public Task SetBlockAsync(CommunityBlock block, CancellationToken cancellationToken) =>
        _db.CommunityBlocks.AddAsync(block, cancellationToken).AsTask();

    public async Task<bool> ClearBlockAsync(Guid tenantId, Guid actorId, Guid targetId, CommunityBlockKind kind, CancellationToken cancellationToken)
    {
        var blocks = await _db.CommunityBlocks.Where(block => block.TenantId == tenantId && block.ActorUserId == actorId && block.TargetUserId == targetId && block.Kind == kind).ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var block in blocks)
        {
            block.SoftDelete(DateTime.UtcNow);
        }

        return blocks.Count > 0;
    }

    public Task<CommunityReport?> OpenReportAsync(Guid tenantId, Guid reporterId, CommunityReportTarget targetType, Guid targetId, CancellationToken cancellationToken) =>
        _db.CommunityReports.FirstOrDefaultAsync(report => report.TenantId == tenantId && report.ReporterUserId == reporterId && report.TargetType == targetType && report.TargetId == targetId && report.Status == CommunityReportStatus.Open, cancellationToken);

    public Task AddReportAsync(CommunityReport report, CancellationToken cancellationToken) =>
        _db.CommunityReports.AddAsync(report, cancellationToken).AsTask();

    public async Task<IReadOnlyList<CommunityReportItem>> ListOpenReportsAsync(Guid tenantId, int take, CancellationToken cancellationToken)
    {
        var reports = await _db.CommunityReports.AsNoTracking()
            .Where(report => report.TenantId == tenantId && report.Status == CommunityReportStatus.Open)
            .OrderByDescending(report => report.CreatedAt)
            .Take(Math.Clamp(take, 1, 50))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return reports.Select(report => new CommunityReportItem(report.Id, report.TargetType.ToString(), report.TargetId, report.Reason.ToString(), report.Description, report.Status.ToString(), report.CreatedAt, report.ReporterUserId)).ToArray();
    }

    public Task<CommunityReport?> FindReportAsync(Guid tenantId, Guid reportId, CancellationToken cancellationToken) =>
        _db.CommunityReports.FirstOrDefaultAsync(report => report.TenantId == tenantId && report.Id == reportId, cancellationToken);

    public async Task<bool> NotifyAsync(Notification notification, CancellationToken cancellationToken)
    {
        if (notification.DedupKey is not null && await _db.Notifications.AnyAsync(item => item.TenantId == notification.TenantId && item.UserId == notification.UserId && item.DedupKey == notification.DedupKey, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await _db.Notifications.AddAsync(notification, cancellationToken).ConfigureAwait(false);
        return true;
    }

    public async Task<CommunityNotificationPage> NotificationsAsync(Guid tenantId, Guid userId, string? cursor, int take, CancellationToken cancellationToken)
    {
        var size = Math.Clamp(take, 1, 30);
        var query = _db.Notifications.AsNoTracking().Where(item => item.TenantId == tenantId && item.UserId == userId && CommunityNotificationTypes.Contains(item.Type));
        if (CommunityCursor.TryParse(cursor, out var createdAt, out var id))
        {
            query = query.Where(item => CommunitySql.OlderThan(item.CreatedAt, item.Id, createdAt, id));
        }

        var rows = await query.OrderByDescending(item => item.CreatedAt).ThenByDescending(item => item.Id).Take(size + 1).ToListAsync(cancellationToken).ConfigureAwait(false);
        var visible = UserVisibilityQuery.Visible(_db, userId).Select(user => user.Id);
        var page = new List<CommunityNotificationItem>(rows.Count);
        foreach (var item in rows.Take(size))
        {
            var referenceId = item.ReferenceId;
            if (item.ReferenceType == "CommunityMember" && referenceId is Guid actorId && actorId != userId)
            {
                var allowed = await visible.ContainsAsync(actorId, cancellationToken).ConfigureAwait(false)
                    && !await IsBlockedAsync(tenantId, userId, actorId, cancellationToken).ConfigureAwait(false);
                if (!allowed)
                {
                    referenceId = null;
                }
            }

            page.Add(new CommunityNotificationItem(item.Id, item.Type.ToString(), item.Title, item.Message, item.IsRead, item.CreatedAt, item.ReferenceType, referenceId));
        }
        var next = rows.Count > size ? CommunityCursor.Format(page[^1].CreatedAt, page[^1].Id) : null;
        return new CommunityNotificationPage(page, next, await UnreadCountAsync(tenantId, userId, cancellationToken).ConfigureAwait(false));
    }

    public async Task MarkCommunityReadAsync(Guid tenantId, Guid userId, DateTime utcNow, CancellationToken cancellationToken)
    {
        for (var batch = 0; batch < 5; batch++)
        {
            var unread = await _db.Notifications.Where(item => item.TenantId == tenantId && item.UserId == userId && !item.IsRead && CommunityNotificationTypes.Contains(item.Type)).Take(200).ToListAsync(cancellationToken).ConfigureAwait(false);
            if (unread.Count == 0)
            {
                return;
            }

            foreach (var item in unread)
            {
                item.MarkRead(utcNow);
            }

            if (unread.Count < 200)
            {
                return;
            }
        }
    }

    public Task<int> UnreadCountAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken) =>
        _db.Notifications.CountAsync(item => item.TenantId == tenantId && item.UserId == userId && !item.IsRead && CommunityNotificationTypes.Contains(item.Type), cancellationToken);
}
