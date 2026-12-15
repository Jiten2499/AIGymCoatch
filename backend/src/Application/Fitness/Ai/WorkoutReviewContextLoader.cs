using LifeFitAI.Application.Gym;
using LifeFitAI.Domain.Fitness;

namespace LifeFitAI.Application.Fitness.Ai;

public sealed record WorkoutReviewInput(WorkoutReviewFacts Facts, string AiJson);

/// <summary>Collects the recorded data for one completed session. Everything is read with the caller's tenant and user.</summary>
public sealed class WorkoutReviewContextLoader
{
    private readonly IWorkoutRepository _workouts;
    private readonly IFitnessRepository _fitness;

    public WorkoutReviewContextLoader(IWorkoutRepository workouts, IFitnessRepository fitness)
    {
        _workouts = workouts;
        _fitness = fitness;
    }

    public async Task<WorkoutReviewInput> LoadAsync(Guid tenantId, Guid userId, SessionResponse session, CancellationToken cancellationToken)
    {
        var program = session.WorkoutProgramId is Guid programId
            ? await _workouts.GetProgramAsync(tenantId, userId, programId, cancellationToken).ConfigureAwait(false)
            : null;
        var day = program?.Days.FirstOrDefault(item => item.Id == session.WorkoutProgramDayId);
        var previous = await PreviousComparableAsync(tenantId, userId, session, cancellationToken).ConfigureAwait(false);
        var exercises = await ExerciseInfoAsync(tenantId, session, previous, cancellationToken).ConfigureAwait(false);
        var profile = await _fitness.GetProfileAsync(tenantId, userId, cancellationToken).ConfigureAwait(false);
        var facts = WorkoutReviewFactsBuilder.Build(session, previous, day?.Name ?? program?.Name, exercises);
        var json = WorkoutReviewFactsBuilder.BuildAiInput(
            facts,
            session,
            previous,
            day,
            exercises,
            profile?.PrimaryGoal.ToString() ?? FitnessGoalType.GeneralFitness.ToString(),
            profile?.FitnessLevel.ToString() ?? FitnessLevel.Beginner.ToString(),
            profile?.UnitSystem.ToString() ?? UnitSystem.Metric.ToString());
        return new WorkoutReviewInput(facts, json);
    }

    private async Task<SessionResponse?> PreviousComparableAsync(Guid tenantId, Guid userId, SessionResponse session, CancellationToken cancellationToken)
    {
        if (session.WorkoutProgramDayId is not Guid dayId || session.CompletedAt is not DateTime completedAt)
        {
            return null;
        }

        var page = await _workouts.ListSessionsAsync(tenantId, userId, SessionStatus.Completed, new PageQuery(1, 50), cancellationToken).ConfigureAwait(false);
        var candidate = page.Items
            .Where(item => item.Id != session.Id && item.WorkoutProgramDayId == dayId && item.CompletedAt is not null && item.CompletedAt < completedAt)
            .OrderByDescending(item => item.CompletedAt)
            .FirstOrDefault();
        return candidate is null ? null : await _workouts.GetSessionAsync(tenantId, userId, candidate.Id, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyDictionary<Guid, ReviewExerciseInfo>> ExerciseInfoAsync(Guid tenantId, SessionResponse session, SessionResponse? previous, CancellationToken cancellationToken)
    {
        var ids = session.Exercises.Concat(previous?.Exercises ?? []).Select(item => item.ExerciseId).Distinct().ToArray();
        var map = new Dictionary<Guid, ReviewExerciseInfo>();
        foreach (var id in ids)
        {
            var exercise = await _fitness.GetExerciseAsync(tenantId, id, cancellationToken).ConfigureAwait(false);
            if (exercise is not null)
            {
                map[id] = new ReviewExerciseInfo(exercise.Name, exercise.MuscleGroup.ToString());
            }
        }

        return map;
    }
}
