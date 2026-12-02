using FluentValidation;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;

// IUnitOfWork lives in Application.Identity; IDateTimeProvider in SharedKernel.Abstractions.

namespace LifeFitAI.Application.Fitness.ExerciseMedia;

public sealed record UpdateExerciseMediaCommand(Guid MediaId, int? DurationSeconds, int DisplayOrder) : IRequest<Result<ExerciseMediaResponse>>;

public sealed class UpdateExerciseMediaCommandValidator : AbstractValidator<UpdateExerciseMediaCommand>
{
    public UpdateExerciseMediaCommandValidator()
    {
        RuleFor(command => command.MediaId).NotEmpty();
        RuleFor(command => command.DisplayOrder).GreaterThanOrEqualTo(0);
        RuleFor(command => command.DurationSeconds).GreaterThanOrEqualTo(0).When(command => command.DurationSeconds.HasValue);
    }
}

public sealed class UpdateExerciseMediaCommandHandler : IRequestHandler<UpdateExerciseMediaCommand, Result<ExerciseMediaResponse>>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly IFitnessRepository _fitness;
    private readonly IExerciseMediaRepository _media;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateExerciseMediaCommandHandler(
        IOperationGuard guard,
        ICurrentActor actor,
        IFitnessRepository fitness,
        IExerciseMediaRepository media,
        IUnitOfWork unitOfWork)
    {
        _guard = guard;
        _actor = actor;
        _fitness = fitness;
        _media = media;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<ExerciseMediaResponse>> Handle(UpdateExerciseMediaCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.ExerciseManage, FeatureCodes.WorkoutPlans, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<ExerciseMediaResponse>(scope.Error);
        }

        var media = await _media.GetAsync(request.MediaId, cancellationToken).ConfigureAwait(false);
        if (media is null || await _fitness.GetExerciseAsync(scope.Value.TenantId, media.ExerciseId, cancellationToken).ConfigureAwait(false) is null)
        {
            return Result.Failure<ExerciseMediaResponse>(FitnessErrors.NotFound);
        }

        media.UpdateMetadata(request.DurationSeconds, request.DisplayOrder);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(ExerciseMediaLimits.ToResponse(media));
    }
}

public sealed record PublishExerciseMediaCommand(Guid MediaId) : IRequest<Result<ExerciseMediaResponse>>;

public sealed class PublishExerciseMediaCommandHandler : IRequestHandler<PublishExerciseMediaCommand, Result<ExerciseMediaResponse>>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly IFitnessRepository _fitness;
    private readonly IExerciseMediaRepository _media;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public PublishExerciseMediaCommandHandler(
        IOperationGuard guard,
        ICurrentActor actor,
        IFitnessRepository fitness,
        IExerciseMediaRepository media,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock)
    {
        _guard = guard;
        _actor = actor;
        _fitness = fitness;
        _media = media;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<Result<ExerciseMediaResponse>> Handle(PublishExerciseMediaCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.ExerciseManage, FeatureCodes.WorkoutPlans, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<ExerciseMediaResponse>(scope.Error);
        }

        var media = await _media.GetAsync(request.MediaId, cancellationToken).ConfigureAwait(false);
        if (media is null || await _fitness.GetExerciseAsync(scope.Value.TenantId, media.ExerciseId, cancellationToken).ConfigureAwait(false) is null)
        {
            return Result.Failure<ExerciseMediaResponse>(FitnessErrors.NotFound);
        }

        if (media.Status == ExerciseMediaStatus.Archived)
        {
            return Result.Failure<ExerciseMediaResponse>(FitnessErrors.InvalidState);
        }

        var previous = await _media.ListPrimaryCandidatesAsync(media.ExerciseId, media.MediaType, cancellationToken).ConfigureAwait(false);
        foreach (var item in previous.Where(item => item.Id != media.Id))
        {
            item.ClearPrimary();
            item.Archive();
            item.SoftDelete(_clock.UtcNow);
        }

        media.Publish();
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(ExerciseMediaLimits.ToResponse(media));
    }
}

public sealed record ArchiveExerciseMediaCommand(Guid MediaId) : IRequest<Result>;

public sealed class ArchiveExerciseMediaCommandHandler : IRequestHandler<ArchiveExerciseMediaCommand, Result>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly IFitnessRepository _fitness;
    private readonly IExerciseMediaRepository _media;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public ArchiveExerciseMediaCommandHandler(
        IOperationGuard guard,
        ICurrentActor actor,
        IFitnessRepository fitness,
        IExerciseMediaRepository media,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock)
    {
        _guard = guard;
        _actor = actor;
        _fitness = fitness;
        _media = media;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<Result> Handle(ArchiveExerciseMediaCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.ExerciseManage, FeatureCodes.WorkoutPlans, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure(scope.Error);
        }

        var media = await _media.GetAsync(request.MediaId, cancellationToken).ConfigureAwait(false);
        if (media is null || await _fitness.GetExerciseAsync(scope.Value.TenantId, media.ExerciseId, cancellationToken).ConfigureAwait(false) is null)
        {
            return Result.Failure(FitnessErrors.NotFound);
        }

        media.Archive();
        media.SoftDelete(_clock.UtcNow);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

public sealed record ResolveExerciseMediaStreamQuery(Guid MediaId, bool RequirePublished) : IRequest<Result<Domain.Fitness.ExerciseMedia>>;

public sealed class ResolveExerciseMediaStreamQueryHandler : IRequestHandler<ResolveExerciseMediaStreamQuery, Result<Domain.Fitness.ExerciseMedia>>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly IFitnessRepository _fitness;
    private readonly IExerciseMediaRepository _media;

    public ResolveExerciseMediaStreamQueryHandler(
        IOperationGuard guard,
        ICurrentActor actor,
        IFitnessRepository fitness,
        IExerciseMediaRepository media)
    {
        _guard = guard;
        _actor = actor;
        _fitness = fitness;
        _media = media;
    }

    public async Task<Result<Domain.Fitness.ExerciseMedia>> Handle(ResolveExerciseMediaStreamQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.ExerciseRead, FeatureCodes.WorkoutPlans, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<Domain.Fitness.ExerciseMedia>(scope.Error);
        }

        var media = await _media.GetAsync(request.MediaId, cancellationToken).ConfigureAwait(false);
        if (media is null || await _fitness.GetExerciseAsync(scope.Value.TenantId, media.ExerciseId, cancellationToken).ConfigureAwait(false) is null)
        {
            return Result.Failure<Domain.Fitness.ExerciseMedia>(FitnessErrors.NotFound);
        }

        if (request.RequirePublished && media.Status != ExerciseMediaStatus.Published)
        {
            var manage = await Scope.Open(_guard, _actor, PermissionCodes.ExerciseManage, FeatureCodes.WorkoutPlans, cancellationToken).ConfigureAwait(false);
            if (manage.IsFailure)
            {
                return Result.Failure<Domain.Fitness.ExerciseMedia>(FitnessErrors.MediaNotPublished);
            }
        }

        return Result.Success(media);
    }
}
