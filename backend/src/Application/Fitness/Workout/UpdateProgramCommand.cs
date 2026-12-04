using FluentValidation;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Fitness.Workout;

public sealed record UpdateProgramCommand(
    Guid Id,
    string Name,
    string? Description,
    FitnessGoalType GoalType,
    WorkoutDifficulty Difficulty,
    int DurationWeeks,
    int FrequencyPerWeek,
    IReadOnlyList<ProgramDayInput> Days) : IRequest<Result<ProgramResponse>>;

public sealed class UpdateProgramCommandValidator : AbstractValidator<UpdateProgramCommand>
{
    public UpdateProgramCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(200);
        RuleFor(command => command.Description).MaximumLength(1000);
        RuleFor(command => command.DurationWeeks).InclusiveBetween(1, 52);
        RuleFor(command => command.FrequencyPerWeek).InclusiveBetween(1, 7);
        RuleFor(command => command.Days).NotEmpty();
        RuleForEach(command => command.Days).ChildRules(day =>
        {
            day.RuleFor(item => item.DayNumber).InclusiveBetween(1, 31);
            day.RuleFor(item => item.Name).NotEmpty().MaximumLength(200);
        });
    }
}

public sealed class UpdateProgramCommandHandler : IRequestHandler<UpdateProgramCommand, Result<ProgramResponse>>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly IFitnessRepository _fitness;
    private readonly IWorkoutRepository _workouts;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public UpdateProgramCommandHandler(
        IOperationGuard guard,
        ICurrentActor actor,
        IFitnessRepository fitness,
        IWorkoutRepository workouts,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock)
    {
        _guard = guard;
        _actor = actor;
        _fitness = fitness;
        _workouts = workouts;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<Result<ProgramResponse>> Handle(UpdateProgramCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.WorkoutManage, FeatureCodes.WorkoutPlans, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<ProgramResponse>(scope.Error);
        }

        foreach (var item in request.Days.SelectMany(day => day.RestDay ? [] : day.Exercises))
        {
            if (await _fitness.GetExerciseAsync(scope.Value.TenantId, item.ExerciseId, cancellationToken).ConfigureAwait(false) is null)
            {
                return Result.Failure<ProgramResponse>(FitnessErrors.NotFound);
            }
        }

        var entity = await _workouts.GetProgramEntityAsync(scope.Value.TenantId, scope.Value.UserId, request.Id, cancellationToken).ConfigureAwait(false);
        if (entity is null || entity.UserId != scope.Value.UserId)
        {
            return Result.Failure<ProgramResponse>(FitnessErrors.NotFound);
        }

        ProgramResponse? updated = null;
        await _unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            entity.Update(request.Name, request.Description, request.GoalType, request.Difficulty, request.DurationWeeks, request.FrequencyPerWeek);
            await _workouts.ReplaceProgramDaysAsync(entity.Id, _clock.UtcNow, token).ConfigureAwait(false);
            await _unitOfWork.SaveChangesAsync(token).ConfigureAwait(false);
            foreach (var dayInput in request.Days.OrderBy(day => day.DayNumber))
            {
                var day = WorkoutProgramDay.Create(Guid.NewGuid(), entity.Id, dayInput.DayNumber, dayInput.Name, dayInput.Description, dayInput.RestDay);
                await _workouts.AddDayAsync(day, token).ConfigureAwait(false);
                await _unitOfWork.SaveChangesAsync(token).ConfigureAwait(false);
                if (dayInput.RestDay)
                {
                    continue;
                }

                var sequence = 1;
                foreach (var item in dayInput.Exercises)
                {
                    await _workouts.AddProgramExerciseAsync(
                        WorkoutProgramExercise.Create(Guid.NewGuid(), day.Id, item.ExerciseId, sequence++, item.Sets, item.TargetReps, item.TargetDurationSeconds, item.TargetDistance, item.TargetWeight, item.RestSeconds, item.Notes),
                        token).ConfigureAwait(false);
                }
            }

            await _unitOfWork.SaveChangesAsync(token).ConfigureAwait(false);
            updated = await _workouts.GetProgramAsync(scope.Value.TenantId, scope.Value.UserId, entity.Id, token).ConfigureAwait(false);
        }, cancellationToken).ConfigureAwait(false);

        return updated is null ? Result.Failure<ProgramResponse>(FitnessErrors.NotFound) : Result.Success(updated);
    }
}
