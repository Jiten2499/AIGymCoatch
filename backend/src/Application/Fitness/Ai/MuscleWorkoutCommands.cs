using LifeFitAI.Application.Fitness.Assessment;
using LifeFitAI.Application.Gym;
using LifeFitAI.Application.Identity;
using LifeFitAI.Domain.Fitness;
using LifeFitAI.Domain.Identity;
using LifeFitAI.SharedKernel.Abstractions;
using LifeFitAI.SharedKernel.Results;
using MediatR;

namespace LifeFitAI.Application.Fitness.Ai;

public sealed record MuscleMatchResponse(IReadOnlyList<string> Equipment, IReadOnlyList<MuscleMatchExercise> Primary, IReadOnlyList<MuscleMatchExercise> Secondary, IReadOnlyList<string> UnsupportedMuscles);

public sealed record MuscleWorkoutExerciseResponse(Guid ExerciseId, string Name, string MuscleGroup, int Sets, int? Reps, int? DurationSeconds, int RestSeconds, string? Notes, bool PrimaryMatch);

public sealed record MuscleWorkoutPreviewResponse(string Title, string Description, string? Warning, string Goal, string Level, int DurationMinutes, IReadOnlyList<string> TargetMuscles, IReadOnlyList<MuscleWorkoutExerciseResponse> Exercises);

public sealed record MatchMuscleExercisesQuery(IReadOnlyList<string> TargetMuscleGroupIds, string? ExperienceLevel, IReadOnlyList<string> Equipment) : IRequest<Result<MuscleMatchResponse>>;

public sealed record GenerateMuscleWorkoutCommand(IReadOnlyList<string> TargetMuscleGroupIds, string FitnessGoal, string ExperienceLevel, int DurationMinutes, IReadOnlyList<string> Equipment) : IRequest<Result<MuscleWorkoutPreviewResponse>>;

public sealed class MuscleWorkoutHandler :
    IRequestHandler<MatchMuscleExercisesQuery, Result<MuscleMatchResponse>>,
    IRequestHandler<GenerateMuscleWorkoutCommand, Result<MuscleWorkoutPreviewResponse>>
{
    private readonly IOperationGuard _guard;
    private readonly ICurrentActor _actor;
    private readonly IFitnessRepository _fitness;
    private readonly IAiProvider _provider;
    private readonly IAiLimits _limits;
    private readonly IAiSafetyService _safety;
    private readonly IAiQuotaService _quota;
    private readonly IAiRepository _ai;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;

    public MuscleWorkoutHandler(IOperationGuard guard, ICurrentActor actor, IFitnessRepository fitness, IAiProvider provider, IAiLimits limits, IAiSafetyService safety, IAiQuotaService quota, IAiRepository ai, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    {
        _guard = guard;
        _actor = actor;
        _fitness = fitness;
        _provider = provider;
        _limits = limits;
        _safety = safety;
        _quota = quota;
        _ai = ai;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<Result<MuscleMatchResponse>> Handle(MatchMuscleExercisesQuery request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.ExerciseRead, FeatureCodes.MuscleWorkout, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<MuscleMatchResponse>(scope.Error);
        }

        var exercises = await _fitness.ListCatalogMuscleExercisesAsync(scope.Value.TenantId, cancellationToken).ConfigureAwait(false);
        var level = Enum.TryParse<FitnessLevel>(request.ExperienceLevel, out var parsed) ? parsed.ToString() : FitnessLevel.Intermediate.ToString();
        var match = MuscleWorkoutMatcher.Match(exercises, request.TargetMuscleGroupIds, request.Equipment, level, []);
        return Result.Success(new MuscleMatchResponse(match.Equipment, match.Primary, match.Secondary, match.UnsupportedMuscles));
    }

    public async Task<Result<MuscleWorkoutPreviewResponse>> Handle(GenerateMuscleWorkoutCommand request, CancellationToken cancellationToken)
    {
        var scope = await Scope.Open(_guard, _actor, PermissionCodes.AiUse, FeatureCodes.AiMuscleWorkout, cancellationToken).ConfigureAwait(false);
        if (scope.IsFailure)
        {
            return Result.Failure<MuscleWorkoutPreviewResponse>(scope.Error);
        }

        var muscles = request.TargetMuscleGroupIds.Where(MuscleRegionMap.IsSelectable).Distinct(StringComparer.Ordinal).ToArray();
        if (muscles.Length == 0)
        {
            return Result.Failure<MuscleWorkoutPreviewResponse>(AiErrors.MuscleSelection);
        }

        if (!Enum.TryParse<FitnessGoalType>(request.FitnessGoal, out var goal) || !Enum.TryParse<FitnessLevel>(request.ExperienceLevel, out var level) || !MuscleWorkoutMatcher.Durations.Contains(request.DurationMinutes))
        {
            return Result.Failure<MuscleWorkoutPreviewResponse>(AiErrors.InvalidOutput);
        }

        var assessment = await _fitness.GetAssessmentAsync(scope.Value.TenantId, scope.Value.UserId, cancellationToken).ConfigureAwait(false);
        var excluded = ExcludedNames(assessment);
        var exercises = await _fitness.ListCatalogMuscleExercisesAsync(scope.Value.TenantId, cancellationToken).ConfigureAwait(false);
        var match = MuscleWorkoutMatcher.Match(exercises, muscles, request.Equipment, level.ToString(), excluded);
        var candidates = match.Primary.Concat(match.Secondary).Take(40).ToArray();
        if (candidates.Length == 0)
        {
            return Result.Failure<MuscleWorkoutPreviewResponse>(AiErrors.NoMuscleExercises);
        }

        var warning = muscles.Length >= 6 || (request.DurationMinutes <= 30 && muscles.Length >= 4)
            ? "This selection is broad for the chosen duration. The workout uses the closest catalogue matches."
            : null;
        var allowed = new Dictionary<Guid, MuscleMatchExercise>();
        foreach (var item in candidates)
        {
            allowed.TryAdd(item.ExerciseId, item);
        }

        var draft = await TryAiAsync(scope.Value.UserId, scope.Value.TenantId, goal.ToString(), level.ToString(), request.DurationMinutes, muscles, candidates, allowed, warning, cancellationToken).ConfigureAwait(false)
            ?? MuscleWorkoutComposer.Compose(goal.ToString(), level.ToString(), request.DurationMinutes, muscles, candidates, warning);
        var responseExercises = draft.Exercises.Where(item => allowed.ContainsKey(item.ExerciseId)).Select(item =>
        {
            var source = allowed[item.ExerciseId];
            return new MuscleWorkoutExerciseResponse(item.ExerciseId, source.Name, source.MuscleGroup, item.Sets, item.Reps, item.DurationSeconds, item.RestSeconds, item.Notes, source.PrimaryMatch);
        }).ToArray();
        if (responseExercises.Length == 0)
        {
            return Result.Failure<MuscleWorkoutPreviewResponse>(AiErrors.NoMuscleExercises);
        }

        return Result.Success(new MuscleWorkoutPreviewResponse(draft.Title, draft.Description, draft.Warning ?? warning, goal.ToString(), level.ToString(), request.DurationMinutes, muscles, responseExercises));
    }

    private async Task<MuscleWorkoutDraft?> TryAiAsync(Guid userId, Guid tenantId, string goal, string level, int minutes, IReadOnlyList<string> muscles, IReadOnlyList<MuscleMatchExercise> candidates, IReadOnlyDictionary<Guid, MuscleMatchExercise> allowed, string? warning, CancellationToken cancellationToken)
    {
        var quota = await _quota.AllowAsync(userId, tenantId, cancellationToken).ConfigureAwait(false);
        if (quota.IsFailure)
        {
            return null;
        }

        var prompt = FitnessPrompts.MuscleWorkout(goal, level, minutes, muscles, candidates, warning);
        if (_safety.Screen(prompt).IsFailure)
        {
            return null;
        }

        AiCompletionResult completion;
        try
        {
            completion = await _provider.CompleteAsync(new AiCompletionRequest(_limits.Model, [new("system", prompt), new("user", "Generate the workout JSON from the catalogue in the system message.")], 2500, true), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is InvalidOperationException or KeyNotFoundException or System.Text.Json.JsonException)
        {
            return null;
        }

        if (!completion.Succeeded || string.IsNullOrWhiteSpace(completion.Content))
        {
            return null;
        }

        var names = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in candidates)
        {
            names.TryAdd(item.Name, item.ExerciseId);
        }

        Result<MuscleWorkoutDraft> parsed;
        try
        {
            parsed = MuscleWorkoutParser.Parse(completion.Content, allowed, names, MuscleWorkoutMatcher.MaxExercises(minutes));
        }
        catch (InvalidOperationException)
        {
            return null;
        }

        if (parsed.IsFailure)
        {
            return null;
        }

        try
        {
            await _ai.AddUsageAsync(AiUsageRecord.Create(Guid.NewGuid(), userId, tenantId, completion.Provider ?? _limits.Provider, completion.Model ?? _limits.Model, AiRequestType.WorkoutGeneration, completion.InputTokens, completion.OutputTokens, _limits.CostPerThousandTokens, _clock.UtcNow), cancellationToken).ConfigureAwait(false);
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception)
        {
            return parsed.Value;
        }

        return parsed.Value;
    }

    private static IReadOnlyCollection<string> ExcludedNames(FitnessAssessment? assessment)
    {
        var workout = AssessmentWorkoutBrief.Read<AssessmentWorkoutSection>(assessment?.WorkoutJson);
        if (string.IsNullOrWhiteSpace(workout?.ExercisesToAvoid))
        {
            return [];
        }

        return workout.ExercisesToAvoid.Split([',', '\n', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}
