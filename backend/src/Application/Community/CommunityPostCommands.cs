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

public sealed record CreateCommunityPostCommand(string PostType, string? Caption, Guid? WorkoutSessionId, Guid? ExerciseId, string? AchievementKey, bool ShareName, bool ShareDuration, bool ShareExercises, bool ShareSets, bool ShareMuscles, string? ClientRequestId) : IRequest<Result<CommunityPostCard>>;

public sealed record UpdateCommunityPostCommand(Guid PostId, string? Caption) : IRequest<Result<CommunityPostCard>>;

public sealed record DeleteCommunityPostCommand(Guid PostId) : IRequest<Result>;

public sealed record AttachCommunityMediaCommand(Guid PostId, string FileName, string ContentType, byte[] Content) : IRequest<Result<CommunityPostCard>>;

public sealed record RemoveCommunityMediaCommand(Guid PostId) : IRequest<Result<CommunityPostCard>>;

public sealed class CommunityPostHandler :
    IRequestHandler<CreateCommunityPostCommand, Result<CommunityPostCard>>,
    IRequestHandler<UpdateCommunityPostCommand, Result<CommunityPostCard>>,
    IRequestHandler<DeleteCommunityPostCommand, Result>,
    IRequestHandler<AttachCommunityMediaCommand, Result<CommunityPostCard>>,
    IRequestHandler<RemoveCommunityMediaCommand, Result<CommunityPostCard>>
{
    public const int MaxImageBytes = 8 * 1024 * 1024;

    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly ICommunityStore _store;
    private readonly CommunityMediaFiles _media;
    private readonly IDateTimeProvider _clock;

    public CommunityPostHandler(IOperationGuard guard, ICurrentActor actor, ICommunityStore store, IFileStorageService files, IFileStorage local, IDateTimeProvider clock)
    {
        _guard = guard;
        _actor = actor;
        _store = store;
        _media = new CommunityMediaFiles(files, local);
        _clock = clock;
    }

    public async Task<Result<CommunityPostCard>> Handle(CreateCommunityPostCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.CommunityPost, FeatureCodes.Community, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<CommunityPostCard>(scope.Error);
        }

        if (!Enum.TryParse<CommunityPostType>(request.PostType, out var postType))
        {
            return Result.Failure<CommunityPostCard>(CommunityErrors.EmptyPost);
        }

        var requestId = CommunityText.RequestId(request.ClientRequestId);
        if (!string.IsNullOrWhiteSpace(request.ClientRequestId) && requestId is null)
        {
            return Result.Failure<CommunityPostCard>(CommunityErrors.InvalidCaption);
        }

        if (requestId is not null)
        {
            var existing = await _store.FindByRequestAsync(scope.Value.TenantId, scope.Value.UserId, requestId, cancellationToken).ConfigureAwait(false);
            if (existing is not null)
            {
                return await RequireCard(scope.Value.TenantId, scope.Value.UserId, existing.Id, cancellationToken).ConfigureAwait(false);
            }
        }

        if (!CommunityText.TryClean(request.Caption, CommunityText.CaptionLimit, postType == CommunityPostType.General, out var caption))
        {
            return Result.Failure<CommunityPostCard>(CommunityErrors.InvalidCaption);
        }

        var built = await BuildAsync(scope.Value.TenantId, scope.Value.UserId, postType, caption, request, cancellationToken).ConfigureAwait(false);
        if (built.IsFailure)
        {
            return Result.Failure<CommunityPostCard>(built.Error);
        }

        await _store.AddPostAsync(built.Value, cancellationToken).ConfigureAwait(false);
        await _store.SaveAsync(cancellationToken).ConfigureAwait(false);
        return await RequireCard(scope.Value.TenantId, scope.Value.UserId, built.Value.Id, cancellationToken).ConfigureAwait(false);
    }

    public async Task<Result<CommunityPostCard>> Handle(UpdateCommunityPostCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.CommunityPost, FeatureCodes.Community, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<CommunityPostCard>(scope.Error);
        }

        var post = await _store.FindPostAsync(scope.Value.TenantId, request.PostId, cancellationToken).ConfigureAwait(false);
        if (post is null)
        {
            return Result.Failure<CommunityPostCard>(CommunityErrors.NotFound);
        }

        var required = post.PostType == CommunityPostType.General && post.WorkoutSessionId is null && post.AchievementTitle is null;
        if (!CommunityText.TryClean(request.Caption, CommunityText.CaptionLimit, required, out var caption) || !post.EditCaption(scope.Value.UserId, caption))
        {
            return Result.Failure<CommunityPostCard>(post.AuthorUserId == scope.Value.UserId ? CommunityErrors.InvalidCaption : CommunityErrors.Forbidden);
        }

        await _store.SaveAsync(cancellationToken).ConfigureAwait(false);
        return await RequireCard(scope.Value.TenantId, scope.Value.UserId, post.Id, cancellationToken).ConfigureAwait(false);
    }

    public async Task<Result> Handle(DeleteCommunityPostCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.CommunityPost, FeatureCodes.Community, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure(scope.Error);
        }

        var post = await _store.FindPostAsync(scope.Value.TenantId, request.PostId, cancellationToken).ConfigureAwait(false);
        if (post is null)
        {
            return Result.Failure(CommunityErrors.NotFound);
        }

        if (post.AuthorUserId != scope.Value.UserId && (await _guard.AllowAsync(PermissionCodes.CommunityModerate, FeatureCodes.Community, cancellationToken).ConfigureAwait(false)).IsFailure)
        {
            return Result.Failure(CommunityErrors.Forbidden);
        }

        post.Remove(_clock.UtcNow);
        await RemoveStoredMediaAsync(scope.Value.TenantId, scope.Value.UserId, post.Id, cancellationToken).ConfigureAwait(false);
        await _store.SaveAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    public async Task<Result<CommunityPostCard>> Handle(AttachCommunityMediaCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.CommunityPost, FeatureCodes.Community, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<CommunityPostCard>(scope.Error);
        }

        var post = await _store.FindPostAsync(scope.Value.TenantId, request.PostId, cancellationToken).ConfigureAwait(false);
        if (post is null || post.Status != CommunityPostStatus.Published)
        {
            return Result.Failure<CommunityPostCard>(CommunityErrors.NotFound);
        }

        if (post.AuthorUserId != scope.Value.UserId)
        {
            return Result.Failure<CommunityPostCard>(CommunityErrors.Forbidden);
        }

        if (!CommunityText.IsImage(request.ContentType) || request.Content.Length is 0 or > MaxImageBytes)
        {
            return Result.Failure<CommunityPostCard>(CommunityErrors.InvalidMedia);
        }

        await RemoveStoredMediaAsync(scope.Value.TenantId, scope.Value.UserId, post.Id, cancellationToken).ConfigureAwait(false);
        var saved = await _media.SaveAsync(scope.Value.TenantId, scope.Value.UserId, post.Id, request.FileName, request.ContentType, request.Content, cancellationToken).ConfigureAwait(false);
        if (saved.IsFailure)
        {
            return Result.Failure<CommunityPostCard>(saved.Error);
        }

        await _store.AddMediaAsync(saved.Value, cancellationToken).ConfigureAwait(false);
        await _store.SaveAsync(cancellationToken).ConfigureAwait(false);
        return await RequireCard(scope.Value.TenantId, scope.Value.UserId, post.Id, cancellationToken).ConfigureAwait(false);
    }

    public async Task<Result<CommunityPostCard>> Handle(RemoveCommunityMediaCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.CommunityPost, FeatureCodes.Community, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<CommunityPostCard>(scope.Error);
        }

        var post = await _store.FindPostAsync(scope.Value.TenantId, request.PostId, cancellationToken).ConfigureAwait(false);
        if (post is null || post.AuthorUserId != scope.Value.UserId)
        {
            return Result.Failure<CommunityPostCard>(post is null ? CommunityErrors.NotFound : CommunityErrors.Forbidden);
        }

        await RemoveStoredMediaAsync(scope.Value.TenantId, scope.Value.UserId, post.Id, cancellationToken).ConfigureAwait(false);
        await _store.SaveAsync(cancellationToken).ConfigureAwait(false);
        return await RequireCard(scope.Value.TenantId, scope.Value.UserId, post.Id, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<CommunityPost>> BuildAsync(Guid tenantId, Guid userId, CommunityPostType postType, string caption, CreateCommunityPostCommand request, CancellationToken cancellationToken)
    {
        Guid? sessionId = null;
        string? shareName = null;
        int? duration = null;
        int? exercises = null;
        int? sets = null;
        string? muscles = null;
        DateTime? completedAt = null;
        string? achievementKey = null;
        string? title = null;
        string? description = null;
        DateTime? achievedAt = null;

        if (postType == CommunityPostType.Workout)
        {
            if (request.WorkoutSessionId is not Guid workoutId)
            {
                return Result.Failure<CommunityPost>(CommunityErrors.InvalidWorkout);
            }

            var facts = await _store.WorkoutFactsAsync(tenantId, workoutId, cancellationToken).ConfigureAwait(false);
            if (facts is null || facts.OwnerUserId != userId || !facts.Completed)
            {
                return Result.Failure<CommunityPost>(CommunityErrors.InvalidWorkout);
            }

            if (!request.ShareName && !request.ShareDuration && !request.ShareExercises && !request.ShareSets && !request.ShareMuscles && caption.Length == 0)
            {
                return Result.Failure<CommunityPost>(CommunityErrors.EmptyPost);
            }

            sessionId = facts.SessionId;
            shareName = request.ShareName ? facts.Name : null;
            duration = request.ShareDuration ? facts.DurationSeconds : null;
            exercises = request.ShareExercises ? facts.ExerciseCount : null;
            sets = request.ShareSets ? facts.SetCount : null;
            muscles = request.ShareMuscles ? facts.Muscles : null;
            completedAt = facts.CompletedAt;
        }
        else if (postType == CommunityPostType.PersonalRecord)
        {
            if (request.ExerciseId is not Guid exerciseId)
            {
                return Result.Failure<CommunityPost>(CommunityErrors.InvalidRecord);
            }

            var record = await _store.RecordFactsAsync(tenantId, userId, exerciseId, cancellationToken).ConfigureAwait(false);
            if (record is null)
            {
                return Result.Failure<CommunityPost>(CommunityErrors.InvalidRecord);
            }

            achievementKey = $"record:{record.ExerciseId:D}";
            title = "New Personal Record";
            description = CommunityText.RecordDescription(record.ExerciseName, record.Weight, record.Reps);
            achievedAt = record.AchievedAt;
        }
        else if (postType == CommunityPostType.Achievement)
        {
            var match = (await _store.AchievementsAsync(tenantId, userId, _clock.UtcNow, cancellationToken).ConfigureAwait(false)).FirstOrDefault(item => item.Key == request.AchievementKey);
            if (match is null)
            {
                return Result.Failure<CommunityPost>(CommunityErrors.InvalidAchievement);
            }

            achievementKey = match.Key;
            title = match.Title;
            description = match.Description;
            achievedAt = match.AchievedAt;
        }
        else if (caption.Length == 0)
        {
            return Result.Failure<CommunityPost>(CommunityErrors.EmptyPost);
        }

        var post = CommunityPost.Publish(Guid.NewGuid(), tenantId, userId, postType, caption, CommunityText.RequestId(request.ClientRequestId), _clock.UtcNow, sessionId, shareName, duration, exercises, sets, muscles, completedAt, achievementKey, title, description, achievedAt);
        return Result.Success(post);
    }

    private async Task RemoveStoredMediaAsync(Guid tenantId, Guid userId, Guid postId, CancellationToken cancellationToken)
    {
        var media = await _store.ActiveMediaAsync(tenantId, postId, cancellationToken).ConfigureAwait(false);
        if (media is null)
        {
            return;
        }

        media.SoftDelete(_clock.UtcNow);
        await _media.DeleteAsync(tenantId, userId, media, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<CommunityPostCard>> RequireCard(Guid tenantId, Guid userId, Guid postId, CancellationToken cancellationToken)
    {
        var card = await _store.CardAsync(tenantId, userId, postId, cancellationToken).ConfigureAwait(false);
        return card is null ? Result.Failure<CommunityPostCard>(CommunityErrors.NotFound) : Result.Success(card);
    }

}
