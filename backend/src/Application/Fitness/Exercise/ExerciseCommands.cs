using FluentValidation;
using LifeFitAI.Application.Fitness.ExerciseMedia;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Fitness.Exercises;

public sealed record ListExercisesQuery(string? Search, int Page, int PageSize) : IRequest<Result<PageResult<ExerciseResponse>>>;

public sealed class ListExercisesQueryHandler : IRequestHandler<ListExercisesQuery, Result<PageResult<ExerciseResponse>>>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly IFitnessRepository _fitness;
    private readonly IExerciseMediaRepository _media;

    public ListExercisesQueryHandler(IOperationGuard guard, ICurrentActor actor, IFitnessRepository fitness, IExerciseMediaRepository media)
    {
        _guard = guard;
        _actor = actor;
        _fitness = fitness;
        _media = media;
    }

    public async Task<Result<PageResult<ExerciseResponse>>> Handle(ListExercisesQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.ExerciseRead, FeatureCodes.WorkoutPlans, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<PageResult<ExerciseResponse>>(scope.Error);
        }

        var page = await _fitness.ListExercisesAsync(scope.Value.TenantId, request.Search, new PageQuery(request.Page, request.PageSize), cancellationToken).ConfigureAwait(false);
        var mediaRows = await _media.ListPublishedForExercisesAsync(page.Items.Select(item => item.Id).ToArray(), cancellationToken).ConfigureAwait(false);
        var mediaByExercise = mediaRows.GroupBy(item => item.ExerciseId)
            .ToDictionary(group => group.Key, group => ExerciseMediaLimits.ToSummary(group.ToArray()));
        return Result.Success(new PageResult<ExerciseResponse>(
            page.Items.Select(item => FitnessMaps.ToResponse(item, mediaByExercise.GetValueOrDefault(item.Id))).ToArray(),
            page.Page,
            page.PageSize,
            page.TotalCount));
    }
}

public sealed record GetExerciseQuery(Guid Id) : IRequest<Result<ExerciseResponse>>;

public sealed class GetExerciseQueryHandler : IRequestHandler<GetExerciseQuery, Result<ExerciseResponse>>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly IFitnessRepository _fitness;
    private readonly IExerciseMediaRepository _media;

    public GetExerciseQueryHandler(IOperationGuard guard, ICurrentActor actor, IFitnessRepository fitness, IExerciseMediaRepository media)
    {
        _guard = guard;
        _actor = actor;
        _fitness = fitness;
        _media = media;
    }

    public async Task<Result<ExerciseResponse>> Handle(GetExerciseQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.ExerciseRead, FeatureCodes.WorkoutPlans, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<ExerciseResponse>(scope.Error);
        }

        var exercise = await _fitness.GetExerciseAsync(scope.Value.TenantId, request.Id, cancellationToken).ConfigureAwait(false);
        if (exercise is null)
        {
            return Result.Failure<ExerciseResponse>(FitnessErrors.NotFound);
        }

        var mediaRows = await _media.ListPublishedForExercisesAsync([exercise.Id], cancellationToken).ConfigureAwait(false);
        return Result.Success(FitnessMaps.ToResponse(exercise, ExerciseMediaLimits.ToSummary(mediaRows)));
    }
}

public sealed record CreateExerciseCommand(string Name, string? Description, string? Instructions, MuscleGroup MuscleGroup, string? Equipment, ExerciseType ExerciseType, WorkoutDifficulty Difficulty) : IRequest<Result<ExerciseResponse>>;

public sealed class CreateExerciseCommandValidator : AbstractValidator<CreateExerciseCommand>
{
    public CreateExerciseCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(200);
        RuleFor(command => command.Description).MaximumLength(1000);
        RuleFor(command => command.Instructions).MaximumLength(2000);
        RuleFor(command => command.Equipment).MaximumLength(100);
    }
}

public sealed class CreateExerciseCommandHandler : IRequestHandler<CreateExerciseCommand, Result<ExerciseResponse>>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly IFitnessRepository _fitness;
    private readonly IUnitOfWork _unitOfWork;

    public CreateExerciseCommandHandler(IOperationGuard guard, ICurrentActor actor, IFitnessRepository fitness, IUnitOfWork unitOfWork)
    {
        _guard = guard;
        _actor = actor;
        _fitness = fitness;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<ExerciseResponse>> Handle(CreateExerciseCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.ExerciseManage, FeatureCodes.WorkoutPlans, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<ExerciseResponse>(scope.Error);
        }

        var exercise = Domain.Fitness.Exercise.CreateCustom(Guid.NewGuid(), scope.Value.TenantId, request.Name, request.Description, request.Instructions, request.MuscleGroup, request.Equipment, request.ExerciseType, request.Difficulty);
        await _fitness.AddExerciseAsync(exercise, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(FitnessMaps.ToResponse(exercise));
    }
}

public sealed record UpdateExerciseCommand(Guid Id, string Name, string? Description, string? Instructions, MuscleGroup MuscleGroup, string? Equipment, ExerciseType ExerciseType, WorkoutDifficulty Difficulty) : IRequest<Result<ExerciseResponse>>;

public sealed class UpdateExerciseCommandValidator : AbstractValidator<UpdateExerciseCommand>
{
    public UpdateExerciseCommandValidator()
    {
        RuleFor(command => command.Id).NotEmpty();
        RuleFor(command => command.Name).NotEmpty().MaximumLength(200);
        RuleFor(command => command.Description).MaximumLength(1000);
        RuleFor(command => command.Instructions).MaximumLength(2000);
        RuleFor(command => command.Equipment).MaximumLength(100);
    }
}

public sealed class UpdateExerciseCommandHandler : IRequestHandler<UpdateExerciseCommand, Result<ExerciseResponse>>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly IFitnessRepository _fitness;
    private readonly IExerciseMediaRepository _media;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateExerciseCommandHandler(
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

    public async Task<Result<ExerciseResponse>> Handle(UpdateExerciseCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.ExerciseManage, FeatureCodes.WorkoutPlans, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<ExerciseResponse>(scope.Error);
        }

        var exercise = await _fitness.GetExerciseAsync(scope.Value.TenantId, request.Id, cancellationToken).ConfigureAwait(false);
        if (exercise is null)
        {
            return Result.Failure<ExerciseResponse>(FitnessErrors.NotFound);
        }

        exercise.Update(request.Name, request.Description, request.Instructions, request.MuscleGroup, request.Equipment, request.ExerciseType, request.Difficulty);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        var mediaRows = await _media.ListPublishedForExercisesAsync([exercise.Id], cancellationToken).ConfigureAwait(false);
        return Result.Success(FitnessMaps.ToResponse(exercise, ExerciseMediaLimits.ToSummary(mediaRows)));
    }
}
