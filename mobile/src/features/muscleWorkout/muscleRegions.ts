import type { MuscleGroupId } from '../muscles/catalog';
import { anatomyViewBox, bodyDiagram, type AnatomySex, type AnatomyView } from './vendor/musclemap/diagrams';

/**
 * MuscleMap group → GrowFit catalogue id.
 * BACK_UPPER is the legacy upper-back group. This revision has no separate
 * path for it; the traced upper-back surface is trapezius (`upper_back`).
 * HIP_FLEXORS has no traced path. The front view still offers it as a label
 * because the exercise library names iliopsoas and hip flexors.
 */
export const muscleMapToCanonical = {
  CHEST: 'chest',
  SHOULDERS_FRONT: 'shoulders',
  SHOULDERS_SIDE: 'shoulders',
  SHOULDERS_REAR: 'shoulders',
  BICEPS: 'biceps',
  TRICEPS: 'triceps',
  FOREARMS: 'forearms',
  CORE: 'core_abs',
  OBLIQUES: 'obliques',
  QUADS: 'quadriceps',
  TRAPEZIUS: 'upper_back',
  RHOMBOIDS: 'middle_back',
  LATS: 'lats',
  BACK_LOWER: 'lower_back',
  GLUTES: 'glutes',
  HAMSTRINGS: 'hamstrings',
  CALVES: 'calves',
  ADDUCTORS: 'adductors',
  ABDUCTORS: 'abductors',
  HIP_FLEXORS: 'hip_flexors',
  BACK_UPPER: 'upper_back',
} as const satisfies Record<string, MuscleGroupId | null>;

export type MuscleMapGroup = keyof typeof muscleMapToCanonical;

export const unmappedMuscleMapGroups = [] as const;

export type AnatomySide = 'left' | 'right' | 'center';

export type AnatomyRegion = {
  key: string;
  testId: string;
  muscleId: MuscleGroupId | null;
  side: AnatomySide;
  partId: string | undefined;
  d: string;
};

const regionCache = new Map<string, AnatomyRegion[]>();

export function canonicalMuscleId(group: string): MuscleGroupId | null {
  if (!Object.prototype.hasOwnProperty.call(muscleMapToCanonical, group)) return null;
  return muscleMapToCanonical[group as MuscleMapGroup];
}

export function anatomyRegions(sex: AnatomySex, view: AnatomyView): AnatomyRegion[] {
  const cacheKey = `${sex}-${view}`;
  const cached = regionCache.get(cacheKey);
  if (cached) return cached;
  const diagram = bodyDiagram(sex, view);
  const seen = new Map<string, number>();
  const regions = diagram.muscles.map((muscle, index) => {
    const muscleId = canonicalMuscleId(muscle.group);
    const side = sideOf(muscle.id, muscle.d, diagram.centerX);
    const base = muscleId ? `muscle-${muscleId}-${side}` : `muscle-unmapped-${muscle.group.toLowerCase()}-${side}`;
    const count = seen.get(base) ?? 0;
    seen.set(base, count + 1);
    return {
      key: `${muscle.group}-${muscle.id ?? index}-${index}`,
      testId: count === 0 ? base : `${base}-${count}`,
      muscleId,
      side,
      partId: muscle.id,
      d: muscle.d,
    };
  });
  regionCache.set(cacheKey, regions);
  return regions;
}

export function anatomyOutline(sex: AnatomySex, view: AnatomyView): { d: string; mirrored: boolean }[] {
  const diagram = bodyDiagram(sex, view);
  return diagram.outline.map((part) => ({ d: part.d, mirrored: part.side === 'LEFT' }));
}

export function anatomyCenterX(sex: AnatomySex, view: AnatomyView): number {
  return bodyDiagram(sex, view).centerX;
}

export { anatomyViewBox };

function sideOf(id: string | undefined, d: string, centerX: number): AnatomySide {
  if (id?.endsWith('_LEFT')) return 'left';
  if (id?.endsWith('_RIGHT')) return 'right';
  const numbers = d.match(/-?\d+(?:\.\d+)?/g);
  if (!numbers) return 'center';
  let sum = 0;
  let count = 0;
  for (let index = 0; index + 1 < numbers.length; index += 2) {
    sum += Number(numbers[index]);
    count += 1;
  }
  if (count === 0) return 'center';
  return sum / count < centerX ? 'left' : 'right';
}
