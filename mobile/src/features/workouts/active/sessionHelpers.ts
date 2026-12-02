import type { ProgramExercise, SessionExercise, WorkoutProgram, WorkoutSession } from '../../fitness/types';

export function resolveTarget(session: WorkoutSession | undefined, program: WorkoutProgram | undefined, exerciseId: string | undefined): ProgramExercise | null {
  if (!session || !program || !exerciseId) {
    return null;
  }
  const day = program.days.find((item) => item.id === session.workoutProgramDayId);
  return day?.exercises.find((item) => item.exerciseId === exerciseId) ?? null;
}

export function dayLabel(program: WorkoutProgram | undefined, session: WorkoutSession | undefined): string {
  const day = program?.days.find((item) => item.id === session?.workoutProgramDayId);
  if (!day) {
    return program?.name ?? 'Workout';
  }
  return `DAY ${day.dayNumber} · ${day.name}`.toUpperCase();
}

export function workoutProgress(exercises: SessionExercise[], index: number, targetSetsByExercise: Map<string, number>): number {
  if (exercises.length === 0) {
    return 0;
  }
  let done = 0;
  let total = 0;
  exercises.forEach((exercise, exerciseIndex) => {
    const target = Math.max(targetSetsByExercise.get(exercise.exerciseId) ?? 1, 1);
    total += target;
    if (exerciseIndex < index) {
      done += target;
      return;
    }
    if (exerciseIndex === index) {
      done += Math.min(exercise.sets.length, target);
    }
  });
  return total > 0 ? Math.min(1, done / total) : 0;
}

export function optionalInt(value: string): number | null | 'invalid' {
  const trimmed = value.trim();
  if (!trimmed) return null;
  if (!/^\d+$/.test(trimmed)) return 'invalid';
  return Number(trimmed);
}

export function optionalDecimal(value: string): number | null | 'invalid' {
  const trimmed = value.trim();
  if (!trimmed) return null;
  const parsed = Number(trimmed);
  if (!Number.isFinite(parsed) || parsed < 0) return 'invalid';
  return parsed;
}
