using LifeFitAI.Domain.Community;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.SharedKernel.Results;

namespace LifeFitAI.Application.Community;

public sealed partial class CommunitySocialHandler
{
    private async Task<bool> TargetExists(Guid tenantId, Guid userId, CommunityReportTarget targetType, Guid targetId, CancellationToken cancellationToken)
    {
        if (targetType == CommunityReportTarget.Post)
        {
            var post = await _store.FindPostAsync(tenantId, targetId, cancellationToken).ConfigureAwait(false);
            return post is not null
                && post.AuthorUserId != userId
                && post.Status == CommunityPostStatus.Published
                && await _store.CanSeeMemberAsync(userId, post.AuthorUserId, cancellationToken).ConfigureAwait(false);
        }

        var comment = await _store.FindCommentAsync(tenantId, targetId, cancellationToken).ConfigureAwait(false);
        return comment is not null && comment.UserId != userId;
    }

    private async Task<Result<CommunityPost>> VisiblePost(Guid tenantId, Guid userId, Guid postId, CancellationToken cancellationToken)
    {
        var post = await _store.FindPostAsync(tenantId, postId, cancellationToken).ConfigureAwait(false);
        if (post is null || post.Status != CommunityPostStatus.Published || (post.AuthorUserId != userId && !await _store.CanSeeMemberAsync(userId, post.AuthorUserId, cancellationToken).ConfigureAwait(false)))
        {
            return Result.Failure<CommunityPost>(CommunityErrors.NotFound);
        }

        if (post.AuthorUserId != userId && await _store.IsBlockedAsync(tenantId, userId, post.AuthorUserId, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure<CommunityPost>(CommunityErrors.Blocked);
        }

        return Result.Success(post);
    }

    private async Task Notify(Guid tenantId, Guid userId, NotificationType type, string title, string message, string referenceType, Guid referenceId, string dedupKey, CancellationToken cancellationToken)
    {
        var notice = Notification.Create(Guid.NewGuid(), userId, tenantId, type, title, message, _clock.UtcNow);
        notice.Bind(referenceType, referenceId, dedupKey);
        await _store.NotifyAsync(notice, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<CommunityProfile>> Profile(Guid tenantId, Guid viewerId, Guid memberId, CancellationToken cancellationToken)
    {
        var profile = await _store.ProfileAsync(tenantId, viewerId, memberId, cancellationToken).ConfigureAwait(false);
        return profile is null ? Result.Failure<CommunityProfile>(CommunityErrors.NotFound) : Result.Success(profile);
    }

    private static CommunityReportItem ToItem(CommunityReport report) =>
        new(report.Id, report.TargetType.ToString(), report.TargetId, report.Reason.ToString(), report.Description, report.Status.ToString(), report.CreatedAt, report.ReporterUserId);
}
