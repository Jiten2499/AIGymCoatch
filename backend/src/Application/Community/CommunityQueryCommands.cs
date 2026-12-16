using LifeFitAI.Application.Fitness;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Application.Platform;
using LifeFitAI.Application.Storage;
using LifeFitAI.Domain.Community;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Community;

public sealed record GetCommunityFeedQuery(string Kind, string? Cursor, int Take) : IRequest<Result<CommunityFeedPage>>;

public sealed record GetCommunityPostQuery(Guid PostId) : IRequest<Result<CommunityPostCard>>;

public sealed record ListCommunityCommentsQuery(Guid PostId, string? Cursor, int Take) : IRequest<Result<CommunityCommentPage>>;

public sealed record GetCommunityProfileQuery(Guid MemberId) : IRequest<Result<CommunityProfile>>;

public sealed record ListCommunityMemberPostsQuery(Guid MemberId, bool AchievementsOnly, string? Cursor, int Take) : IRequest<Result<CommunityFeedPage>>;

public sealed record SearchCommunityMembersQuery(string? Term) : IRequest<Result<IReadOnlyList<CommunityMemberItem>>>;

public sealed record GetCommunityShareOptionsQuery : IRequest<Result<CommunityShareOptions>>;

public sealed record GetCommunityMediaQuery(Guid MediaId) : IRequest<Result<FileContentResult>>;

public sealed record ListCommunityNotificationsQuery(string? Cursor, int Take) : IRequest<Result<CommunityNotificationPage>>;

public sealed record MarkCommunityNotificationsReadCommand : IRequest<Result>;

public sealed record ListCommunityReportsQuery : IRequest<Result<IReadOnlyList<CommunityReportItem>>>;

public sealed record ResolveCommunityReportCommand(Guid ReportId, string Action) : IRequest<Result>;

public sealed class CommunityQueryHandler :
    IRequestHandler<GetCommunityFeedQuery, Result<CommunityFeedPage>>,
    IRequestHandler<GetCommunityPostQuery, Result<CommunityPostCard>>,
    IRequestHandler<ListCommunityCommentsQuery, Result<CommunityCommentPage>>,
    IRequestHandler<GetCommunityProfileQuery, Result<CommunityProfile>>,
    IRequestHandler<ListCommunityMemberPostsQuery, Result<CommunityFeedPage>>,
    IRequestHandler<SearchCommunityMembersQuery, Result<IReadOnlyList<CommunityMemberItem>>>,
    IRequestHandler<GetCommunityShareOptionsQuery, Result<CommunityShareOptions>>,
    IRequestHandler<GetCommunityMediaQuery, Result<FileContentResult>>,
    IRequestHandler<ListCommunityNotificationsQuery, Result<CommunityNotificationPage>>,
    IRequestHandler<MarkCommunityNotificationsReadCommand, Result>,
    IRequestHandler<ListCommunityReportsQuery, Result<IReadOnlyList<CommunityReportItem>>>,
    IRequestHandler<ResolveCommunityReportCommand, Result>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly ICommunityStore _store;
    private readonly CommunityMediaFiles _media;
    private readonly IAuditLogRepository _audit;
    private readonly IClientContext _client;
    private readonly IDateTimeProvider _clock;

    public CommunityQueryHandler(IOperationGuard guard, ICurrentActor actor, ICommunityStore store, IFileStorageService files, IFileStorage local, IAuditLogRepository audit, IClientContext client, IDateTimeProvider clock)
    {
        _guard = guard;
        _actor = actor;
        _store = store;
        _media = new CommunityMediaFiles(files, local);
        _audit = audit;
        _client = client;
        _clock = clock;
    }

    public async Task<Result<CommunityFeedPage>> Handle(GetCommunityFeedQuery request, CancellationToken cancellationToken)
    {
        var scope = await Open(PermissionCodes.CommunityRead, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<CommunityFeedPage>(scope.Error);
        }

        var kind = CommunityKinds.Known(request.Kind) ? request.Kind : CommunityKinds.ForYou;
        return Result.Success(await _store.FeedAsync(scope.Value.TenantId, scope.Value.UserId, kind, request.Cursor, request.Take, cancellationToken).ConfigureAwait(false));
    }

    public async Task<Result<CommunityPostCard>> Handle(GetCommunityPostQuery request, CancellationToken cancellationToken)
    {
        var scope = await Open(PermissionCodes.CommunityRead, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<CommunityPostCard>(scope.Error);
        }

        var post = await _store.FindPostAsync(scope.Value.TenantId, request.PostId, cancellationToken).ConfigureAwait(false);
        if (post is null || !await CanView(scope.Value.TenantId, scope.Value.UserId, post, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure<CommunityPostCard>(CommunityErrors.NotFound);
        }

        var card = await _store.CardAsync(scope.Value.TenantId, scope.Value.UserId, post.Id, cancellationToken).ConfigureAwait(false);
        return card is null ? Result.Failure<CommunityPostCard>(CommunityErrors.NotFound) : Result.Success(card);
    }

    public async Task<Result<CommunityCommentPage>> Handle(ListCommunityCommentsQuery request, CancellationToken cancellationToken)
    {
        var scope = await Open(PermissionCodes.CommunityRead, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<CommunityCommentPage>(scope.Error);
        }

        var post = await _store.FindPostAsync(scope.Value.TenantId, request.PostId, cancellationToken).ConfigureAwait(false);
        if (post is null || !await CanView(scope.Value.TenantId, scope.Value.UserId, post, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure<CommunityCommentPage>(CommunityErrors.NotFound);
        }

        return Result.Success(await _store.CommentsAsync(scope.Value.TenantId, scope.Value.UserId, post.Id, request.Cursor, request.Take, cancellationToken).ConfigureAwait(false));
    }

    public async Task<Result<CommunityProfile>> Handle(GetCommunityProfileQuery request, CancellationToken cancellationToken)
    {
        var scope = await Open(PermissionCodes.CommunityRead, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<CommunityProfile>(scope.Error);
        }

        var profile = await _store.ProfileAsync(scope.Value.TenantId, scope.Value.UserId, request.MemberId, cancellationToken).ConfigureAwait(false);
        return profile is null ? Result.Failure<CommunityProfile>(CommunityErrors.NotFound) : Result.Success(profile);
    }

    public async Task<Result<CommunityFeedPage>> Handle(ListCommunityMemberPostsQuery request, CancellationToken cancellationToken)
    {
        var scope = await Open(PermissionCodes.CommunityRead, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<CommunityFeedPage>(scope.Error);
        }

        if (await _store.ProfileAsync(scope.Value.TenantId, scope.Value.UserId, request.MemberId, cancellationToken).ConfigureAwait(false) is null)
        {
            return Result.Failure<CommunityFeedPage>(CommunityErrors.NotFound);
        }

        return Result.Success(await _store.MemberPostsAsync(scope.Value.TenantId, scope.Value.UserId, request.MemberId, request.AchievementsOnly, request.Cursor, request.Take, cancellationToken).ConfigureAwait(false));
    }

    public async Task<Result<IReadOnlyList<CommunityMemberItem>>> Handle(SearchCommunityMembersQuery request, CancellationToken cancellationToken)
    {
        var scope = await Open(PermissionCodes.CommunityRead, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<IReadOnlyList<CommunityMemberItem>>(scope.Error);
        }

        return Result.Success(await _store.MembersAsync(scope.Value.TenantId, scope.Value.UserId, request.Term, cancellationToken).ConfigureAwait(false));
    }

    public async Task<Result<CommunityShareOptions>> Handle(GetCommunityShareOptionsQuery request, CancellationToken cancellationToken)
    {
        var scope = await Open(PermissionCodes.CommunityPost, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<CommunityShareOptions>(scope.Error);
        }

        return Result.Success(await _store.ShareOptionsAsync(scope.Value.TenantId, scope.Value.UserId, _clock.UtcNow, cancellationToken).ConfigureAwait(false));
    }

    public async Task<Result<FileContentResult>> Handle(GetCommunityMediaQuery request, CancellationToken cancellationToken)
    {
        var scope = await Open(PermissionCodes.CommunityRead, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<FileContentResult>(scope.Error);
        }

        var media = await _store.FindMediaAsync(scope.Value.TenantId, request.MediaId, cancellationToken).ConfigureAwait(false);
        var post = media is null ? null : await _store.FindPostAsync(scope.Value.TenantId, media.PostId, cancellationToken).ConfigureAwait(false);
        if (media is null || post is null || !await CanView(scope.Value.TenantId, scope.Value.UserId, post, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure<FileContentResult>(CommunityErrors.NotFound);
        }

        return await _media.ReadAsync(scope.Value.TenantId, media, cancellationToken).ConfigureAwait(false);
    }

    public async Task<Result<CommunityNotificationPage>> Handle(ListCommunityNotificationsQuery request, CancellationToken cancellationToken)
    {
        var scope = await Open(PermissionCodes.CommunityRead, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<CommunityNotificationPage>(scope.Error);
        }

        return Result.Success(await _store.NotificationsAsync(scope.Value.TenantId, scope.Value.UserId, request.Cursor, request.Take, cancellationToken).ConfigureAwait(false));
    }

    public async Task<Result> Handle(MarkCommunityNotificationsReadCommand request, CancellationToken cancellationToken)
    {
        var scope = await Open(PermissionCodes.CommunityRead, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure(scope.Error);
        }

        await _store.MarkCommunityReadAsync(scope.Value.TenantId, scope.Value.UserId, _clock.UtcNow, cancellationToken).ConfigureAwait(false);
        await _store.SaveAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    public async Task<Result<IReadOnlyList<CommunityReportItem>>> Handle(ListCommunityReportsQuery request, CancellationToken cancellationToken)
    {
        var scope = await Open(PermissionCodes.CommunityModerate, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<IReadOnlyList<CommunityReportItem>>(scope.Error);
        }

        return Result.Success(await _store.ListOpenReportsAsync(scope.Value.TenantId, 50, cancellationToken).ConfigureAwait(false));
    }

    public async Task<Result> Handle(ResolveCommunityReportCommand request, CancellationToken cancellationToken)
    {
        var scope = await Open(PermissionCodes.CommunityModerate, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure(scope.Error);
        }

        var report = await _store.FindReportAsync(scope.Value.TenantId, request.ReportId, cancellationToken).ConfigureAwait(false);
        if (report is null || report.Status != CommunityReportStatus.Open)
        {
            return Result.Failure(CommunityErrors.NotFound);
        }

        if (request.Action is "HidePost" or "RemovePost" && report.TargetType == CommunityReportTarget.Post)
        {
            var post = await _store.FindPostAsync(scope.Value.TenantId, report.TargetId, cancellationToken).ConfigureAwait(false);
            if (post is not null && request.Action == "HidePost")
            {
                post.Hide();
            }
            else if (post is not null)
            {
                post.Remove(_clock.UtcNow);
            }
        }
        else if (request.Action == "RemoveComment" && report.TargetType == CommunityReportTarget.Comment)
        {
            var comment = await _store.FindCommentAsync(scope.Value.TenantId, report.TargetId, cancellationToken).ConfigureAwait(false);
            comment?.SoftDelete(_clock.UtcNow);
        }
        else if (request.Action != "Dismiss")
        {
            return Result.Failure(CommunityErrors.Forbidden);
        }

        report.Resolve(scope.Value.UserId, request.Action, _clock.UtcNow);
        await _audit.AddAsync(AuditLog.Create(Guid.NewGuid(), scope.Value.TenantId, scope.Value.UserId, "CommunityReportResolved", "CommunityReport", report.Id, null, request.Action, _client.IpAddress, _client.UserAgent, _clock.UtcNow), cancellationToken).ConfigureAwait(false);
        await _store.SaveAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private async Task<bool> CanView(Guid tenantId, Guid userId, CommunityPost post, CancellationToken cancellationToken)
    {
        if (post.Status == CommunityPostStatus.Published)
        {
            if (post.AuthorUserId != userId && !await _store.CanSeeMemberAsync(userId, post.AuthorUserId, cancellationToken).ConfigureAwait(false))
            {
                return false;
            }

            return post.AuthorUserId == userId || !await _store.IsBlockedAsync(tenantId, userId, post.AuthorUserId, cancellationToken).ConfigureAwait(false);
        }

        if (post.AuthorUserId == userId)
        {
            return true;
        }

        var moderator = await _guard.AllowAsync(PermissionCodes.CommunityModerate, FeatureCodes.Community, cancellationToken).ConfigureAwait(false);
        return moderator.IsSuccess;
    }

    private Task<Result<(Guid UserId, Guid TenantId)>> Open(string permission, CancellationToken cancellationToken) =>
        Scope.Open(_guard, _actor, permission, FeatureCodes.Community, cancellationToken);
}
