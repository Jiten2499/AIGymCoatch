import { describe, expect, it } from '@jest/globals';
import { backMuscles, frontMuscles, muscleOrder } from './selection';
import { anatomyOutline, anatomyRegions, canonicalMuscleId } from './muscleRegions';
import type { AnatomySex, AnatomyView } from './vendor/musclemap/diagrams';

const figures: readonly (readonly [AnatomySex, AnatomyView])[] = [
  ['male', 'front'],
  ['male', 'back'],
  ['female', 'front'],
  ['female', 'back'],
];

describe('MuscleMap region mapping', () => {
  it('maps every traced group to a catalogue id or an explicit non-selectable group', () => {
    for (const [sex, view] of figures) {
      const regions = anatomyRegions(sex, view);
      expect(regions.length).toBeGreaterThan(20);
      expect(anatomyOutline(sex, view).length).toBeGreaterThan(0);
      for (const region of regions) {
        expect(region.d.startsWith('M')).toBe(true);
        expect(region.d.length).toBeGreaterThan(40);
        expect(region.muscleId).not.toBeNull();
        expect(muscleOrder).toContain(region.muscleId);
      }
      const ids = [...new Set(regions.map((region) => region.muscleId).filter((id) => id !== null))];
      const expected = view === 'front' ? frontMuscles : backMuscles;
      expect(ids.sort()).toEqual([...expected].sort());
    }
  });

  it('shares one catalogue id across left and right', () => {
    const chest = anatomyRegions('male', 'front').filter((region) => region.muscleId === 'chest');
    const lats = anatomyRegions('male', 'back').filter((region) => region.muscleId === 'lats');
    expect(chest.map((region) => region.side).sort()).toEqual(['left', 'right']);
    expect(lats.map((region) => region.side).sort()).toEqual(['left', 'right']);
    expect(new Set(chest.map((region) => region.d)).size).toBe(2);
    expect(canonicalMuscleId('ADDUCTORS')).toBe('adductors');
    expect(canonicalMuscleId('ABDUCTORS')).toBe('abductors');
    expect(canonicalMuscleId('HIP_FLEXORS')).toBe('hip_flexors');
    expect(canonicalMuscleId('BACK_UPPER')).toBe('upper_back');
    expect(canonicalMuscleId('RHOMBOIDS')).toBe('middle_back');
    const adductors = anatomyRegions('male', 'front').filter((region) => region.muscleId === 'adductors');
    expect(adductors.map((region) => region.side).sort()).toEqual(['left', 'right']);
  });
});
