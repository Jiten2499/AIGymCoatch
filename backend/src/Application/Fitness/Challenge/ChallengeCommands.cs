using FluentValidation;
using LifeFitAI.Application.Community;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Fitness.Challenges;

public sealed record ListChallengesQuery(int Page, int PageSize) : IRequest<Result<PageResult<ChallengeResponse>>>;

public sealed class ListChallengesQueryHandler : IRequestHandler<ListChallengesQuery, Result<PageResult<ChallengeResponse>>>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly IChallengeRepository _challenges;

    public ListChallengesQueryHandler(IOperationGuard guard, ICurrentActor actor, IChallengeRepository challenges)
    {
        _guard = guard;
        _actor = actor;
        _challenges = challenges;
    }

    public async Task<Result<PageResult<ChallengeResponse>>> Handle(ListChallengesQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.ChallengeRead, FeatureCodes.WorkoutPlans, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<PageResult<ChallengeResponse>>(scope.Error);
        }

        return Result.Success(await _challenges.ListAsync(scope.Value.TenantId, scope.Value.UserId, new PageQuery(request.Page, request.PageSize), cancellationToken).ConfigureAwait(false));
    }
}

public sealed record CreateChallengeCommand(string Name, string? Description, ChallengeType ChallengeType, DateOnly StartDate, DateOnly EndDate, decimal TargetValue) : IRequest<Result<ChallengeResponse>>;

public sealed class CreateChallengeCommandValidator : AbstractValidator<CreateChallengeCommand>
{
    public CreateChallengeCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(200);
        RuleFor(command => command.Description).MaximumLength(1000);
        RuleFor(command => command.TargetValue).GreaterThan(0);
        RuleFor(command => command.EndDate).GreaterThanOrEqualTo(command => command.StartDate);
    }
}

public sealed class CreateChallengeCommandHandler : IRequestHandler<CreateChallengeCommand, Result<ChallengeResponse>>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly IChallengeRepository _challenges;
    private readonly IUnitOfWork _unitOfWork;

    public CreateChallengeCommandHandler(IOperationGuard guard, ICurrentActor actor, IChallengeRepository challenges, IUnitOfWork unitOfWork)
    {
        _guard = guard;
        _actor = actor;
        _challenges = challenges;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<ChallengeResponse>> Handle(CreateChallengeCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.ChallengeManage, FeatureCodes.WorkoutPlans, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<ChallengeResponse>(scope.Error);
        }

        var challenge = Domain.Fitness.Challenge.Create(Guid.NewGuid(), scope.Value.TenantId, request.Name, request.Description, request.ChallengeType, request.StartDate, request.EndDate, request.TargetValue);
        await _challenges.AddAsync(challenge, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(new ChallengeResponse(challenge.Id, challenge.Name, challenge.Description, challenge.ChallengeType, challenge.StartDate, challenge.EndDate, challenge.TargetValue, challenge.Status, false, null, null));
    }
}

public sealed record JoinChallengeCommand(Guid Id) : IRequest<Result<ChallengeResponse>>;

public sealed record RecordChallengeProgressCommand(Guid Id, decimal Value) : IRequest<Result<ChallengeResponse>>;

public sealed class ChallengeProgressHandler :
    IRequestHandler<JoinChallengeCommand, Result<ChallengeResponse>>,
    IRequestHandler<RecordChallengeProgressCommand, Result<ChallengeResponse>>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly IChallengeRepository _challenges;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public ChallengeProgressHandler(IOperationGuard guard, ICurrentActor actor, IChallengeRepository challenges, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    {
        _guard = guard;
        _actor = actor;
        _challenges = challenges;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<Result<ChallengeResponse>> Handle(JoinChallengeCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.ChallengeRead, FeatureCodes.WorkoutPlans, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<ChallengeResponse>(scope.Error);
        }

        var challenge = await _challenges.GetVisibleAsync(scope.Value.TenantId, request.Id, cancellationToken).ConfigureAwait(false);
        if (challenge is null || challenge.Status != ChallengeStatus.Active)
        {
            return Result.Failure<ChallengeResponse>(FitnessErrors.NotFound);
        }

        if (await _challenges.GetParticipantAsync(challenge.Id, scope.Value.UserId, cancellationToken).ConfigureAwait(false) is not null)
        {
            return Result.Failure<ChallengeResponse>(FitnessErrors.InvalidState);
        }

        await _challenges.AddParticipantAsync(ChallengeParticipant.Join(Guid.NewGuid(), challenge.Id, scope.Value.UserId, scope.Value.TenantId, _clock.UtcNow), cancellationToken).ConfigureAwait(false);
        await _challenges.AddNotificationAsync(Notification.Create(Guid.NewGuid(), scope.Value.UserId, scope.Value.TenantId, NotificationType.ChallengeReminder, "Challenge joined", challenge.Name, _clock.UtcNow), cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(new ChallengeResponse(challenge.Id, challenge.Name, challenge.Description, challenge.ChallengeType, challenge.StartDate, challenge.EndDate, challenge.TargetValue, challenge.Status, challenge.IsSystem, 0, null));
    }

    public async Task<Result<ChallengeResponse>> Handle(RecordChallengeProgressCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.ChallengeRead, FeatureCodes.WorkoutPlans, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<ChallengeResponse>(scope.Error);
        }

        var challenge = await _challenges.GetVisibleAsync(scope.Value.TenantId, request.Id, cancellationToken).ConfigureAwait(false);
        var participant = challenge is null ? null : await _challenges.GetParticipantAsync(challenge.Id, scope.Value.UserId, cancellationToken).ConfigureAwait(false);
        if (challenge is null || participant is null || participant.TenantId != scope.Value.TenantId)
        {
            return Result.Failure<ChallengeResponse>(FitnessErrors.NotFound);
        }

        var wasComplete = participant.CompletedAt is not null;
        participant.Record(request.Value, challenge.TargetValue, _clock.UtcNow);
        if (!wasComplete && participant.CompletedAt is not null)
        {
            var milestone = Notification.Create(Guid.NewGuid(), scope.Value.UserId, scope.Value.TenantId, NotificationType.ProgressMilestone, "Progress milestone", challenge.Name, _clock.UtcNow);
            milestone.Bind("Challenge", challenge.Id, $"progress.milestone:{challenge.Id:D}:{scope.Value.UserId:D}");
            await _challenges.AddNotificationAsync(milestone, cancellationToken).ConfigureAwait(false);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(new ChallengeResponse(challenge.Id, challenge.Name, challenge.Description, challenge.ChallengeType, challenge.StartDate, challenge.EndDate, challenge.TargetValue, challenge.Status, challenge.IsSystem, participant.CurrentValue, participant.CompletedAt));
    }
}

public sealed record ListNotificationsQuery(int Page, int PageSize) : IRequest<Result<PageResult<NotificationResponse>>>;

public sealed record GetNotificationSummaryQuery : IRequest<Result<NotificationSummaryResponse>>;

public sealed record SyncNotificationsQuery(DateTime? SinceUtc, int Take) : IRequest<Result<NotificationSyncResponse>>;

public sealed record MarkNotificationReadCommand(Guid Id) : IRequest<Result<NotificationResponse>>;

public sealed class NotificationHandler :
    IRequestHandler<ListNotificationsQuery, Result<PageResult<NotificationResponse>>>,
    IRequestHandler<GetNotificationSummaryQuery, Result<NotificationSummaryResponse>>,
    IRequestHandler<SyncNotificationsQuery, Result<NotificationSyncResponse>>,
    IRequestHandler<MarkNotificationReadCommand, Result<NotificationResponse>>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly IChallengeRepository _challenges;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly ICommunityStore _community;

    public NotificationHandler(IOperationGuard guard, ICurrentActor actor, IChallengeRepository challenges, IUnitOfWork unitOfWork, IDateTimeProvider clock, ICommunityStore community)
    {
        _guard = guard;
        _actor = actor;
        _challenges = challenges;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _community = community;
    }

    public async Task<Result<PageResult<NotificationResponse>>> Handle(ListNotificationsQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NotificationRead, FeatureCodes.WorkoutPlans, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<PageResult<NotificationResponse>>(scope.Error);
        }

        var page = await _challenges.ListNotificationsAsync(scope.Value.TenantId, scope.Value.UserId, new PageQuery(request.Page, request.PageSize), cancellationToken).ConfigureAwait(false);
        var items = new List<NotificationResponse>(page.Items.Count);
        foreach (var item in page.Items)
        {
            items.Add(await MapAsync(item, scope.Value.UserId, scope.Value.TenantId, cancellationToken).ConfigureAwait(false));
        }

        return Result.Success(new PageResult<NotificationResponse>(items, page.Page, page.PageSize, page.TotalCount));
    }

    public async Task<Result<NotificationSummaryResponse>> Handle(GetNotificationSummaryQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NotificationRead, FeatureCodes.WorkoutPlans, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<NotificationSummaryResponse>(scope.Error);
        }

        var unread = await _challenges.CountUnreadNotificationsAsync(scope.Value.TenantId, scope.Value.UserId, cancellationToken).ConfigureAwait(false);
        var latest = await _challenges.LatestNotificationActivityAsync(scope.Value.TenantId, scope.Value.UserId, cancellationToken).ConfigureAwait(false);
        return Result.Success(new NotificationSummaryResponse(unread, latest, _clock.UtcNow));
    }

    public async Task<Result<NotificationSyncResponse>> Handle(SyncNotificationsQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NotificationRead, FeatureCodes.WorkoutPlans, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<NotificationSyncResponse>(scope.Error);
        }

        var since = request.SinceUtc ?? DateTime.MinValue;
        var take = request.Take <= 0 ? 50 : request.Take;
        var items = await _challenges.SyncNotificationsAsync(scope.Value.TenantId, scope.Value.UserId, since, take, cancellationToken).ConfigureAwait(false);
        var unread = await _challenges.CountUnreadNotificationsAsync(scope.Value.TenantId, scope.Value.UserId, cancellationToken).ConfigureAwait(false);
        var mapped = new List<NotificationResponse>(items.Count);
        foreach (var item in items)
        {
            mapped.Add(await MapAsync(item, scope.Value.UserId, scope.Value.TenantId, cancellationToken).ConfigureAwait(false));
        }

        return Result.Success(new NotificationSyncResponse(mapped, unread, _clock.UtcNow));
    }

    public async Task<Result<NotificationResponse>> Handle(MarkNotificationReadCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.NotificationRead, FeatureCodes.WorkoutPlans, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<NotificationResponse>(scope.Error);
        }

        var notification = await _challenges.GetNotificationAsync(scope.Value.TenantId, scope.Value.UserId, request.Id, cancellationToken).ConfigureAwait(false);
        if (notification is null)
        {
            return Result.Failure<NotificationResponse>(FitnessErrors.NotFound);
        }

        notification.MarkRead(_clock.UtcNow);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(await MapAsync(notification, scope.Value.UserId, scope.Value.TenantId, cancellationToken).ConfigureAwait(false));
    }

    private async Task<NotificationResponse> MapAsync(Domain.Fitness.Notification notification, Guid viewerId, Guid tenantId, CancellationToken cancellationToken)
    {
        var referenceId = notification.ReferenceId;
        if (notification.ReferenceType == "CommunityMember" && referenceId is Guid actorId && actorId != viewerId)
        {
            var hidden = !await _community.CanSeeMemberAsync(viewerId, actorId, cancellationToken).ConfigureAwait(false)
                || await _community.IsBlockedAsync(tenantId, viewerId, actorId, cancellationToken).ConfigureAwait(false);
            if (hidden)
            {
                referenceId = null;
            }
        }

        return new NotificationResponse(notification.Id, notification.Type, notification.Title, notification.Message, notification.IsRead, notification.CreatedAt, notification.ReferenceType, referenceId);
    }
}
