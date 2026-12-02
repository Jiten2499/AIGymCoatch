import type { ProgramExercise } from '../fitness/types';

/** Under 2 minutes → "N sec"; 2+ minutes → "N min". */
export function formatSecondsLabel(totalSeconds: number): string {
  const seconds = Math.max(0, Math.round(totalSeconds));
  if (seconds <= 0) {
    return '';
  }
  if (seconds < 120) {
    return `${seconds} sec`;
  }
  return `${Math.round(seconds / 60)} min`;
}

export function formatDurationLabel(totalSeconds: number): string {
  return formatSecondsLabel(totalSeconds);
}

export function formatRestLabel(seconds: number | null | undefined): string | null {
  if (seconds == null || seconds <= 0) {
    return null;
  }
  return formatSecondsLabel(seconds);
}

export function formatSetsLabel(count: number | null | undefined): string | null {
  if (count == null || count <= 0) {
    return null;
  }
  return count === 1 ? '1 set' : `${count} sets`;
}

export function formatRepsLabel(count: number | null | undefined): string | null {
  if (count == null || count <= 0) {
    return null;
  }
  return count === 1 ? '1 rep' : `${count} reps`;
}

function cleanTip(value: string | null | undefined): string | null {
  if (!value) {
    return null;
  }
  const cleaned = value
    .replace(/^[\s·\-–—:.,;]+/, '')
    .replace(/[\s·\-–—:.,;]+$/, '')
    .replace(/\s{2,}/g, ' ')
    .trim();
  return cleaned.length > 0 ? cleaned : null;
}

export function parseExerciseNote(notes: string | null | undefined): { rpe: string | null; tip: string | null } {
  if (!notes?.trim()) {
    return { rpe: null, tip: null };
  }
  const trimmed = notes.trim();
  const match = trimmed.match(/^RPE\s*(\d+(?:\.\d+)?)\s*[-–—:]?\s*(.*)$/i);
  if (match) {
    return { rpe: `RPE ${match[1]}`, tip: cleanTip(match[2]) };
  }
  return { rpe: null, tip: cleanTip(trimmed) };
}

export function formatNoteLine(rpe: string | null, tip: string | null): string | null {
  const parts = [rpe, tip].filter((part): part is string => Boolean(part && part.trim()));
  return parts.length > 0 ? parts.join(' · ') : null;
}

export function estimateDayMinutes(exercises: ProgramExercise[]): number {
  if (exercises.length === 0) {
    return 0;
  }
  const seconds = exercises.reduce((sum, exercise) => {
    const sets = Math.max(exercise.sets ?? 1, 1);
    const work = exercise.targetDurationSeconds ?? sets * 40;
    const rest = (exercise.restSeconds ?? 0) * Math.max(sets - 1, 0);
    return sum + work + rest;
  }, 0);
  return Math.max(1, Math.round(seconds / 60));
}

export function focusFromDayName(name: string): string {
  const match = name.match(/\b(upper|lower|full|push|pull|legs|core|cardio|mobility|strength)\b/i);
  return (match?.[1] ?? 'Workout').toUpperCase();
}
