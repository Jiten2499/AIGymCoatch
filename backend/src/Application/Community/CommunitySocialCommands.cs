using LifeFitAI.Application.Fitness;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Community;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Community;

public sealed record ToggleCommunityLikeCommand(Guid PostId) : IRequest<Result<CommunityPostCard>>;

public sealed record AddCommunityCommentCommand(Guid PostId, string Content) : IRequest<Result<CommunityCommentItem>>;

public sealed record DeleteCommunityCommentCommand(Guid CommentId) : IRequest<Result>;

public sealed record FollowCommunityMemberCommand(Guid MemberId) : IRequest<Result<CommunityProfile>>;

public sealed record UnfollowCommunityMemberCommand(Guid MemberId) : IRequest<Result<CommunityProfile>>;

public sealed record SetCommunityBlockCommand(Guid MemberId, string Kind, bool Enabled) : IRequest<Result>;

public sealed record CreateCommunityReportCommand(string TargetType, Guid TargetId, string Reason, string? Description) : IRequest<Result<CommunityReportItem>>;

public sealed partial class CommunitySocialHandler :
    IRequestHandler<ToggleCommunityLikeCommand, Result<CommunityPostCard>>,
    IRequestHandler<AddCommunityCommentCommand, Result<CommunityCommentItem>>,
    IRequestHandler<DeleteCommunityCommentCommand, Result>,
    IRequestHandler<FollowCommunityMemberCommand, Result<CommunityProfile>>,
    IRequestHandler<UnfollowCommunityMemberCommand, Result<CommunityProfile>>,
    IRequestHandler<SetCommunityBlockCommand, Result>,
    IRequestHandler<CreateCommunityReportCommand, Result<CommunityReportItem>>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly ICommunityStore _store;
    private readonly IDateTimeProvider _clock;

    public CommunitySocialHandler(IOperationGuard guard, ICurrentActor actor, ICommunityStore store, IDateTimeProvider clock)
    {
        _guard = guard;
        _actor = actor;
        _store = store;
        _clock = clock;
    }

    public async Task<Result<CommunityPostCard>> Handle(ToggleCommunityLikeCommand request, CancellationToken cancellationToken)
    {
        var scope = await Open(PermissionCodes.CommunityPost, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<CommunityPostCard>(scope.Error);
        }

        var post = await VisiblePost(scope.Value.TenantId, scope.Value.UserId, request.PostId, cancellationToken).ConfigureAwait(false);
        if (post.IsFailure)
        {
            return Result.Failure<CommunityPostCard>(post.Error);
        }

        var liked = await _store.ToggleLikeAsync(scope.Value.TenantId, scope.Value.UserId, post.Value.Id, cancellationToken).ConfigureAwait(false);
        if (liked && post.Value.AuthorUserId != scope.Value.UserId)
        {
            await Notify(scope.Value.TenantId, post.Value.AuthorUserId, NotificationType.CommunityLike, "New like", "Someone liked your post.", "CommunityPost", post.Value.Id, $"community:like:{post.Value.Id:N}:{scope.Value.UserId:N}", cancellationToken).ConfigureAwait(false);
        }

        await _store.SaveAsync(cancellationToken).ConfigureAwait(false);
        var card = await _store.CardAsync(scope.Value.TenantId, scope.Value.UserId, post.Value.Id, cancellationToken).ConfigureAwait(false);
        return card is null ? Result.Failure<CommunityPostCard>(CommunityErrors.NotFound) : Result.Success(card);
    }

    public async Task<Result<CommunityCommentItem>> Handle(AddCommunityCommentCommand request, CancellationToken cancellationToken)
    {
        var scope = await Open(PermissionCodes.CommunityPost, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<CommunityCommentItem>(scope.Error);
        }

        if (!CommunityText.TryClean(request.Content, CommunityText.CommentLimit, true, out var content))
        {
            return Result.Failure<CommunityCommentItem>(CommunityErrors.InvalidComment);
        }

        var post = await VisiblePost(scope.Value.TenantId, scope.Value.UserId, request.PostId, cancellationToken).ConfigureAwait(false);
        if (post.IsFailure)
        {
            return Result.Failure<CommunityCommentItem>(post.Error);
        }

        var comment = CommunityPostComment.Create(Guid.NewGuid(), scope.Value.TenantId, post.Value.Id, scope.Value.UserId, content);
        await _store.AddCommentAsync(comment, cancellationToken).ConfigureAwait(false);
        if (post.Value.AuthorUserId != scope.Value.UserId)
        {
            var preview = content.Length <= 180 ? content : content[..180];
            await Notify(scope.Value.TenantId, post.Value.AuthorUserId, NotificationType.CommunityComment, "New comment", preview, "CommunityPost", post.Value.Id, $"community:comment:{comment.Id:N}", cancellationToken).ConfigureAwait(false);
        }

        await _store.SaveAsync(cancellationToken).ConfigureAwait(false);
        var page = await _store.CommentsAsync(scope.Value.TenantId, scope.Value.UserId, post.Value.Id, null, 30, cancellationToken).ConfigureAwait(false);
        var item = page.Items.FirstOrDefault(entry => entry.Id == comment.Id);
        return item is null ? Result.Failure<CommunityCommentItem>(CommunityErrors.NotFound) : Result.Success(item);
    }

    public async Task<Result> Handle(DeleteCommunityCommentCommand request, CancellationToken cancellationToken)
    {
        var scope = await Open(PermissionCodes.CommunityPost, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure(scope.Error);
        }

        var comment = await _store.FindCommentAsync(scope.Value.TenantId, request.CommentId, cancellationToken).ConfigureAwait(false);
        var post = comment is null ? null : await _store.FindPostAsync(scope.Value.TenantId, comment.PostId, cancellationToken).ConfigureAwait(false);
        if (comment is null || post is null)
        {
            return Result.Failure(CommunityErrors.NotFound);
        }

        var moderator = await _guard.AllowAsync(PermissionCodes.CommunityModerate, FeatureCodes.Community, cancellationToken).ConfigureAwait(false);
        if (comment.UserId != scope.Value.UserId && post.AuthorUserId != scope.Value.UserId && moderator.IsFailure)
        {
            return Result.Failure(CommunityErrors.Forbidden);
        }

        comment.SoftDelete(_clock.UtcNow);
        await _store.SaveAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    public async Task<Result<CommunityProfile>> Handle(FollowCommunityMemberCommand request, CancellationToken cancellationToken)
    {
        var scope = await Open(PermissionCodes.CommunityPost, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<CommunityProfile>(scope.Error);
        }

        if (request.MemberId == scope.Value.UserId)
        {
            return Result.Failure<CommunityProfile>(CommunityErrors.SelfFollow);
        }

        if (!await _store.CanSeeMemberAsync(scope.Value.UserId, request.MemberId, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure<CommunityProfile>(CommunityErrors.NotFound);
        }

        if (!await _store.IsActiveMemberAsync(scope.Value.TenantId, request.MemberId, cancellationToken).ConfigureAwait(false) || await _store.IsBlockedAsync(scope.Value.TenantId, scope.Value.UserId, request.MemberId, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure<CommunityProfile>(CommunityErrors.Blocked);
        }

        if (!await _store.FollowsAsync(scope.Value.TenantId, scope.Value.UserId, request.MemberId, cancellationToken).ConfigureAwait(false))
        {
            var follow = CommunityFollow.Create(Guid.NewGuid(), scope.Value.TenantId, scope.Value.UserId, request.MemberId);
            if (follow is null)
            {
                return Result.Failure<CommunityProfile>(CommunityErrors.SelfFollow);
            }

            await _store.AddFollowAsync(follow, cancellationToken).ConfigureAwait(false);
            if (await _store.CanSeeMemberAsync(request.MemberId, scope.Value.UserId, cancellationToken).ConfigureAwait(false))
            {
                await Notify(scope.Value.TenantId, request.MemberId, NotificationType.CommunityFollow, "New follower", "Someone started following you.", "CommunityMember", scope.Value.UserId, $"community:follow:{scope.Value.UserId:N}:{request.MemberId:N}", cancellationToken).ConfigureAwait(false);
            }
            await _store.SaveAsync(cancellationToken).ConfigureAwait(false);
        }

        return await Profile(scope.Value.TenantId, scope.Value.UserId, request.MemberId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<Result<CommunityProfile>> Handle(UnfollowCommunityMemberCommand request, CancellationToken cancellationToken)
    {
        var scope = await Open(PermissionCodes.CommunityPost, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<CommunityProfile>(scope.Error);
        }

        await _store.RemoveFollowAsync(scope.Value.TenantId, scope.Value.UserId, request.MemberId, cancellationToken).ConfigureAwait(false);
        await _store.SaveAsync(cancellationToken).ConfigureAwait(false);
        return await Profile(scope.Value.TenantId, scope.Value.UserId, request.MemberId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<Result> Handle(SetCommunityBlockCommand request, CancellationToken cancellationToken)
    {
        var scope = await Open(PermissionCodes.CommunityPost, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure(scope.Error);
        }

        if (!Enum.TryParse<CommunityBlockKind>(request.Kind, out var kind) || request.MemberId == scope.Value.UserId)
        {
            return Result.Failure(CommunityErrors.Blocked);
        }

        if (request.Enabled)
        {
            await _store.ClearBlockAsync(scope.Value.TenantId, scope.Value.UserId, request.MemberId, kind, cancellationToken).ConfigureAwait(false);
            var block = CommunityBlock.Create(Guid.NewGuid(), scope.Value.TenantId, scope.Value.UserId, request.MemberId, kind);
            if (block is null)
            {
                return Result.Failure(CommunityErrors.Blocked);
            }

            await _store.SetBlockAsync(block, cancellationToken).ConfigureAwait(false);
            if (kind == CommunityBlockKind.Block)
            {
                await _store.RemoveFollowAsync(scope.Value.TenantId, scope.Value.UserId, request.MemberId, cancellationToken).ConfigureAwait(false);
                await _store.RemoveFollowAsync(scope.Value.TenantId, request.MemberId, scope.Value.UserId, cancellationToken).ConfigureAwait(false);
            }
        }
        else
        {
            await _store.ClearBlockAsync(scope.Value.TenantId, scope.Value.UserId, request.MemberId, kind, cancellationToken).ConfigureAwait(false);
        }

        await _store.SaveAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    public async Task<Result<CommunityReportItem>> Handle(CreateCommunityReportCommand request, CancellationToken cancellationToken)
    {
        var scope = await Open(PermissionCodes.CommunityPost, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<CommunityReportItem>(scope.Error);
        }

        if (!Enum.TryParse<CommunityReportTarget>(request.TargetType, out var targetType) || !Enum.TryParse<CommunityReportReason>(request.Reason, out var reason))
        {
            return Result.Failure<CommunityReportItem>(CommunityErrors.InvalidReport);
        }

        if (!CommunityText.TryClean(request.Description, CommunityText.ReportLimit, false, out var description))
        {
            return Result.Failure<CommunityReportItem>(CommunityErrors.InvalidReport);
        }

        var open = await _store.OpenReportAsync(scope.Value.TenantId, scope.Value.UserId, targetType, request.TargetId, cancellationToken).ConfigureAwait(false);
        if (open is not null)
        {
            return Result.Success(ToItem(open));
        }

        if (!await TargetExists(scope.Value.TenantId, scope.Value.UserId, targetType, request.TargetId, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure<CommunityReportItem>(CommunityErrors.NotFound);
        }

        var report = CommunityReport.Open(Guid.NewGuid(), scope.Value.TenantId, scope.Value.UserId, targetType, request.TargetId, reason, string.IsNullOrWhiteSpace(description) ? null : description);
        await _store.AddReportAsync(report, cancellationToken).ConfigureAwait(false);
        await _store.SaveAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(ToItem(report));
    }

    private Task<Result<(Guid UserId, Guid TenantId)>> Open(string permission, CancellationToken cancellationToken) =>
        Scope.Open(_guard, _actor, permission, FeatureCodes.Community, cancellationToken);
}
