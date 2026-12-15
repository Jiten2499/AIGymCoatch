import type { MuscleGroupId } from '../muscles/catalog';

/** Canonical ids already used by the exercise catalogue. Left and right map regions share one id. */
export const muscleOrder = [
  'shoulders', 'chest', 'biceps', 'forearms', 'core_abs', 'obliques', 'quadriceps', 'hip_flexors', 'adductors', 'abductors',
  'upper_back', 'lats', 'middle_back', 'lower_back', 'triceps', 'glutes', 'hamstrings', 'calves',
] as const satisfies readonly MuscleGroupId[];

export const frontMuscles = ['upper_back', 'shoulders', 'chest', 'biceps', 'triceps', 'forearms', 'core_abs', 'obliques', 'quadriceps', 'adductors', 'abductors', 'calves'] as const satisfies readonly MuscleGroupId[];
export const backMuscles = ['upper_back', 'lats', 'middle_back', 'shoulders', 'triceps', 'forearms', 'lower_back', 'obliques', 'glutes', 'adductors', 'abductors', 'hamstrings', 'calves'] as const satisfies readonly MuscleGroupId[];

export const quickCategories = [
  { id: 'chest', muscles: ['chest'] },
  { id: 'arms', muscles: ['biceps', 'triceps', 'forearms'] },
  { id: 'shoulders', muscles: ['shoulders'] },
  { id: 'back', muscles: ['upper_back', 'lats', 'middle_back', 'lower_back'] },
  { id: 'abs', muscles: ['core_abs', 'obliques'] },
  { id: 'legs', muscles: ['quadriceps', 'hip_flexors', 'adductors', 'abductors', 'hamstrings', 'calves'] },
  { id: 'glutes', muscles: ['glutes'] },
  { id: 'fullBody', muscles: muscleOrder },
] as const;

export const durationOptions = [15, 30, 45, 60, 75, 90] as const;

export const goalOptions = ['MuscleGain', 'FatLoss', 'WeightMaintenance', 'Strength', 'GeneralFitness'] as const;

export function ordered(ids: readonly string[]): MuscleGroupId[] {
  const selected = new Set(ids);
  return muscleOrder.filter((id) => selected.has(id));
}

export function toggleMuscle(selected: readonly MuscleGroupId[], id: MuscleGroupId): MuscleGroupId[] {
  return ordered(selected.includes(id) ? selected.filter((item) => item !== id) : [...selected, id]);
}

/** Adds the category's muscles, or removes them when every one is already selected. */
export function toggleQuick(selected: readonly MuscleGroupId[], muscles: readonly MuscleGroupId[]): MuscleGroupId[] {
  const allSelected = muscles.every((id) => selected.includes(id));
  if (allSelected) {
    const remove = new Set<string>(muscles);
    return ordered(selected.filter((id) => !remove.has(id)));
  }
  return ordered([...selected, ...muscles]);
}

export function snapDuration(minutes: number | null | undefined): number {
  const value = minutes && minutes > 0 ? minutes : 45;
  return durationOptions.reduce((best, option) => (Math.abs(option - value) < Math.abs(best - value) ? option : best));
}
