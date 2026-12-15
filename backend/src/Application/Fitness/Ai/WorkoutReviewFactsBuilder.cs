using System.Text.Json;
using LifeFitAI.Domain.Fitness;

namespace LifeFitAI.Application.Fitness.Ai;

public sealed record ReviewExerciseInfo(string Name, string MuscleGroup);

/// <summary>
/// Turns a completed session into recorded facts and into the minimal JSON the model may reason from.
/// Only values stored for the session are used; nothing is estimated here.
/// </summary>
public static class WorkoutReviewFactsBuilder
{
    private const int MaxExercises = 25;
    private const int MaxSets = 20;

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = false };

    public static WorkoutReviewFacts Build(SessionResponse session, SessionResponse? previous, string? workoutName, IReadOnlyDictionary<Guid, ReviewExerciseInfo> exercises)
    {
        var completedExercises = session.Exercises.Where(item => item.Sets.Any(set => set.Completed)).ToArray();
        var completedSets = session.Exercises.SelectMany(item => item.Sets).Where(set => set.Completed).ToArray();
        var rpes = completedSets.Where(set => set.Rpe is not null).Select(set => set.Rpe!.Value).ToArray();
        decimal? averageRpe = rpes.Length == 0 ? null : Math.Round(rpes.Average(), 1);
        var groups = completedExercises
            .Select(item => exercises.TryGetValue(item.ExerciseId, out var info) ? info.MuscleGroup : null)
            .Where(group => !string.IsNullOrWhiteSpace(group))
            .Select(group => group!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return new WorkoutReviewFacts(
            string.IsNullOrWhiteSpace(workoutName) ? null : workoutName.Trim(),
            session.StartedAt,
            session.CompletedAt,
            session.DurationSeconds is int seconds ? Math.Max(1, (int)Math.Round(seconds / 60m)) : null,
            groups,
            completedExercises.Length,
            session.Exercises.Count,
            completedSets.Length,
            session.Exercises.Sum(item => item.Sets.Count),
            averageRpe,
            Intensity(averageRpe),
            Compare(session, previous));
    }

    public static string? Intensity(decimal? averageRpe) => averageRpe switch
    {
        null => null,
        < 6m => "Light",
        <= 7.5m => "Moderate",
        _ => "High",
    };

    public static decimal Volume(SessionResponse session) =>
        session.Exercises.SelectMany(item => item.Sets).Where(set => set.Completed && set.Reps is > 0 && set.Weight is > 0).Sum(set => set.Reps!.Value * set.Weight!.Value);

    public static string BuildAiInput(
        WorkoutReviewFacts facts,
        SessionResponse session,
        SessionResponse? previous,
        ProgramDayResponse? plannedDay,
        IReadOnlyDictionary<Guid, ReviewExerciseInfo> exercises,
        string goal,
        string fitnessLevel,
        string unitSystem)
    {
        var payload = new
        {
            workout = new { name = facts.WorkoutName, durationMinutes = facts.DurationMinutes, completedOn = facts.CompletedAt?.ToString("yyyy-MM-dd") },
            user = new { goal, fitnessLevel, units = unitSystem },
            recorded = new { facts.ExercisesCompleted, facts.ExercisesLogged, facts.SetsCompleted, facts.SetsLogged, facts.AverageRpe, facts.Intensity, totalVolume = Volume(session) },
            exercises = session.Exercises.Take(MaxExercises).Select(item => Describe(item, exercises, plannedDay)).ToArray(),
            previousComparableWorkout = previous is null || facts.PreviousComparison is null
                ? null
                : new
                {
                    completedOn = previous.CompletedAt?.ToString("yyyy-MM-dd"),
                    facts.PreviousComparison.PreviousVolume,
                    facts.PreviousComparison.CurrentVolume,
                    facts.PreviousComparison.ChangePercent,
                    exercises = previous.Exercises.Take(MaxExercises).Select(item => Describe(item, exercises, null)).ToArray(),
                },
            notRecorded = new[] { "calories burned", "rest periods", "movement form", "heart rate" },
        };
        return JsonSerializer.Serialize(payload, JsonOptions);
    }

    private static WorkoutVolumeComparison? Compare(SessionResponse session, SessionResponse? previous)
    {
        if (previous is null)
        {
            return null;
        }

        var current = Volume(session);
        var before = Volume(previous);
        if (current <= 0 || before <= 0)
        {
            return null;
        }

        return new WorkoutVolumeComparison(previous.Id, previous.CompletedAt, current, before, Math.Round((current - before) / before * 100m, 1));
    }

    private static object Describe(SessionExerciseResponse item, IReadOnlyDictionary<Guid, ReviewExerciseInfo> exercises, ProgramDayResponse? plannedDay)
    {
        var info = exercises.TryGetValue(item.ExerciseId, out var found) ? found : null;
        var planned = plannedDay?.Exercises.FirstOrDefault(exercise => exercise.ExerciseId == item.ExerciseId);
        return new
        {
            name = info?.Name ?? "Unknown exercise",
            muscleGroup = info?.MuscleGroup,
            planned = planned is null ? null : new { planned.Sets, planned.TargetReps, planned.TargetWeight, planned.TargetDurationSeconds, planned.RestSeconds },
            sets = item.Sets.Take(MaxSets).Select(set => new { set = set.SetNumber, set.Reps, set.Weight, set.DurationSeconds, set.Rpe, set.Completed }).ToArray(),
        };
    }
}
