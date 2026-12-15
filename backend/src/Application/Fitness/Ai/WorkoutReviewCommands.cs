using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Fitness.Ai;

public sealed record GenerateWorkoutReviewCommand(Guid SessionId, bool Regenerate = false) : IRequest<Result<WorkoutReviewResponse>>;

public sealed record GetWorkoutReviewQuery(Guid SessionId) : IRequest<Result<WorkoutReviewResponse>>;

public sealed record GetLatestWorkoutReviewQuery : IRequest<Result<WorkoutReviewResponse>>;

/// <summary>
/// Generates, stores, and returns the AI review of a completed workout. The stored row is the single source of truth:
/// an existing review is returned without a model call, a review already being generated is never started twice, and a
/// failed attempt only marks the review (never the workout) so it can be retried.
/// </summary>
public sealed class WorkoutReviewHandler :
    IRequestHandler<GenerateWorkoutReviewCommand, Result<WorkoutReviewResponse>>,
    IRequestHandler<GetWorkoutReviewQuery, Result<WorkoutReviewResponse>>,
    IRequestHandler<GetLatestWorkoutReviewQuery, Result<WorkoutReviewResponse>>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly IAiProvider _provider;
    private readonly IAiLimits _limits;
    private readonly IAiQuotaService _quota;
    private readonly IAiRepository _ai;
    private readonly IWorkoutRepository _workouts;
    private readonly IWorkoutReviewRepository _reviews;
    private readonly WorkoutReviewContextLoader _loader;
    private readonly IAuditLogRepository _audit;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IClientContext _client;

    public WorkoutReviewHandler(IOperationGuard guard, ICurrentActor actor, IAiProvider provider, IAiLimits limits, IAiQuotaService quota, IAiRepository ai, IWorkoutRepository workouts, IWorkoutReviewRepository reviews, WorkoutReviewContextLoader loader, IAuditLogRepository audit, IUnitOfWork unitOfWork, IDateTimeProvider clock, IClientContext client)
    {
        _guard = guard;
        _actor = actor;
        _provider = provider;
        _limits = limits;
        _quota = quota;
        _ai = ai;
        _workouts = workouts;
        _reviews = reviews;
        _loader = loader;
        _audit = audit;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _client = client;
    }

    public async Task<Result<WorkoutReviewResponse>> Handle(GetWorkoutReviewQuery request, CancellationToken cancellationToken)
    {
        var scope = await OpenAsync(cancellationToken).ConfigureAwait(false);
        return scope.IsFailure ? Result.Failure<WorkoutReviewResponse>(scope.Error) : await ReadAsync(scope.Value, request.SessionId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<Result<WorkoutReviewResponse>> Handle(GetLatestWorkoutReviewQuery request, CancellationToken cancellationToken)
    {
        var scope = await OpenAsync(cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<WorkoutReviewResponse>(scope.Error);
        }

        var latest = await _workouts.ListSessionsAsync(scope.Value.TenantId, scope.Value.UserId, SessionStatus.Completed, new PageQuery(1, 1), cancellationToken).ConfigureAwait(false);
        var first = latest.Items.FirstOrDefault();
        return first is null ? Result.Failure<WorkoutReviewResponse>(WorkoutReviewErrors.NoCompletedWorkout) : await ReadAsync(scope.Value, first.Id, cancellationToken).ConfigureAwait(false);
    }

    public async Task<Result<WorkoutReviewResponse>> Handle(GenerateWorkoutReviewCommand request, CancellationToken cancellationToken)
    {
        var scope = await OpenAsync(cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<WorkoutReviewResponse>(scope.Error);
        }

        var (userId, tenantId) = (scope.Value.UserId, scope.Value.TenantId);
        var session = await LoadCompletedAsync(tenantId, userId, request.SessionId, cancellationToken).ConfigureAwait(false);
        if (session.IsFailure)
        {
            return Result.Failure<WorkoutReviewResponse>(session.Error);
        }

        var now = _clock.UtcNow;
        var existing = await _reviews.GetBySessionAsync(tenantId, userId, request.SessionId, cancellationToken).ConfigureAwait(false);
        if (existing is not null && ((existing.Status == WorkoutReviewStatus.Generated && !request.Regenerate) || existing.IsInProgress(now)))
        {
            return Result.Success(await RespondAsync(existing, tenantId, userId, session.Value, cancellationToken).ConfigureAwait(false));
        }

        var quota = await _quota.AllowAsync(userId, tenantId, cancellationToken).ConfigureAwait(false);
        if (quota.IsFailure)
        {
            return Result.Failure<WorkoutReviewResponse>(quota.Error);
        }

        var hadResult = existing?.ReviewJson is not null;
        var review = existing ?? WorkoutReview.Begin(Guid.NewGuid(), userId, tenantId, request.SessionId, now);
        var claimed = await ClaimAsync(review, existing is null, now, cancellationToken).ConfigureAwait(false);
        if (!claimed)
        {
            var current = await _reviews.GetSnapshotBySessionAsync(tenantId, userId, request.SessionId, cancellationToken).ConfigureAwait(false);
            return current is null
                ? Result.Failure<WorkoutReviewResponse>(AiErrors.Unavailable)
                : Result.Success(await RespondAsync(current, tenantId, userId, session.Value, cancellationToken).ConfigureAwait(false));
        }

        try
        {
            return await GenerateAsync(review, tenantId, userId, session.Value, hadResult, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception)
        {
            await FailAsync(review, "ai.unavailable", hadResult, CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private async Task<Result<WorkoutReviewResponse>> GenerateAsync(WorkoutReview review, Guid tenantId, Guid userId, SessionResponse session, bool keepPrevious, CancellationToken cancellationToken)
    {
        var input = await _loader.LoadAsync(tenantId, userId, session, cancellationToken).ConfigureAwait(false);
        var messages = new List<AiPromptMessage> { new("system", FitnessPrompts.WorkoutReview()), new("user", input.AiJson) };
        var completion = await _provider.CompleteAsync(new AiCompletionRequest(_limits.Model, messages, _limits.MaxTokens, JsonObjectResponse: true), cancellationToken).ConfigureAwait(false);
        if (!completion.Succeeded || string.IsNullOrWhiteSpace(completion.Content))
        {
            var error = completion.FailureCode switch { "quota" => AiErrors.Quota, "invalid" => AiErrors.InvalidOutput, _ => AiErrors.Unavailable };
            await FailAsync(review, error.Code, keepPrevious, cancellationToken).ConfigureAwait(false);
            return Result.Failure<WorkoutReviewResponse>(error);
        }

        var now = _clock.UtcNow;
        await _ai.AddUsageAsync(AiUsageRecord.Create(Guid.NewGuid(), userId, tenantId, completion.Provider ?? _limits.Provider, completion.Model ?? _limits.Model, AiRequestType.ProgressInsight, completion.InputTokens, completion.OutputTokens, _limits.CostPerThousandTokens, now), cancellationToken).ConfigureAwait(false);
        var analysis = WorkoutReviewParser.Parse(completion.Content);
        if (analysis.IsFailure)
        {
            await FailAsync(review, analysis.Error.Code, keepPrevious, cancellationToken).ConfigureAwait(false);
            return Result.Failure<WorkoutReviewResponse>(analysis.Error);
        }

        review.Complete(WorkoutReviewParser.Serialize(analysis.Value), FitnessPrompts.WorkoutReviewVersion, completion.Provider ?? _limits.Provider, completion.Model ?? _limits.Model, completion.InputTokens, completion.OutputTokens, now);
        await _audit.AddAsync(AuditLog.Create(Guid.NewGuid(), tenantId, userId, "ai.WorkoutReview", "WorkoutReview", review.Id, null, null, _client.IpAddress, _client.UserAgent, now), cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(new WorkoutReviewResponse(review.WorkoutSessionId, review.Status.ToString(), null, review.GeneratedAt, input.Facts, analysis.Value));
    }

    /// <summary>Saves the Generating row. Returns false when another request won the unique-session race or rowversion check.</summary>
    private async Task<bool> ClaimAsync(WorkoutReview review, bool isNew, DateTime now, CancellationToken cancellationToken)
    {
        if (isNew)
        {
            await _reviews.AddAsync(review, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            review.Restart(now);
        }

        try
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return false;
        }
    }

    private async Task FailAsync(WorkoutReview review, string code, bool keepPrevious, CancellationToken cancellationToken)
    {
        if (keepPrevious)
        {
            review.KeepPreviousResult(_clock.UtcNow);
        }
        else
        {
            review.Fail(code, _clock.UtcNow);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<WorkoutReviewResponse>> ReadAsync((Guid UserId, Guid TenantId) scope, Guid sessionId, CancellationToken cancellationToken)
    {
        var session = await LoadCompletedAsync(scope.TenantId, scope.UserId, sessionId, cancellationToken).ConfigureAwait(false);
        if (session.IsFailure)
        {
            return Result.Failure<WorkoutReviewResponse>(session.Error);
        }

        var review = await _reviews.GetSnapshotBySessionAsync(scope.TenantId, scope.UserId, sessionId, cancellationToken).ConfigureAwait(false);
        return Result.Success(await RespondAsync(review, scope.TenantId, scope.UserId, session.Value, cancellationToken).ConfigureAwait(false));
    }

    private async Task<WorkoutReviewResponse> RespondAsync(WorkoutReview? review, Guid tenantId, Guid userId, SessionResponse session, CancellationToken cancellationToken)
    {
        var input = await _loader.LoadAsync(tenantId, userId, session, cancellationToken).ConfigureAwait(false);
        if (review is null)
        {
            return new WorkoutReviewResponse(session.Id, WorkoutReviewStates.NotGenerated, null, null, input.Facts, null);
        }

        var analysis = review.Status == WorkoutReviewStatus.Generated ? WorkoutReviewParser.Deserialize(review.ReviewJson) : null;
        return new WorkoutReviewResponse(session.Id, review.Status.ToString(), review.FailureCode, review.GeneratedAt, input.Facts, analysis);
    }

    private async Task<Result<SessionResponse>> LoadCompletedAsync(Guid tenantId, Guid userId, Guid sessionId, CancellationToken cancellationToken)
    {
        var session = await _workouts.GetSessionAsync(tenantId, userId, sessionId, cancellationToken).ConfigureAwait(false);
        if (session is null)
        {
            return Result.Failure<SessionResponse>(FitnessErrors.NotFound);
        }

        return session.Status == SessionStatus.Completed ? Result.Success(session) : Result.Failure<SessionResponse>(WorkoutReviewErrors.NotEligible);
    }

    private Task<Result<(Guid UserId, Guid TenantId)>> OpenAsync(CancellationToken cancellationToken) =>
        Scope.Open(_guard, _actor, PermissionCodes.AiUse, FeatureCodes.AiProgressInsights, cancellationToken);
}
