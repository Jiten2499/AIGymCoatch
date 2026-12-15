import { describe, expect, it } from '@jest/globals';
import { muscleOrder, ordered, snapDuration, toggleMuscle, toggleQuick } from './selection';

describe('muscle workout selection', () => {
  it('selects and deselects a muscle without duplicates', () => {
    const once = toggleMuscle([], 'chest');
    expect(once).toEqual(['chest']);
    expect(toggleMuscle(once, 'chest')).toEqual([]);
    expect(ordered(['calves', 'chest', 'chest'])).toEqual(['chest', 'calves']);
  });

  it('keeps muscles from both views in a stable order', () => {
    const selected = toggleMuscle(toggleMuscle([], 'chest'), 'triceps');
    expect(toggleMuscle(selected, 'shoulders')).toEqual(['shoulders', 'chest', 'triceps']);
  });

  it('toggles a quick category and full body', () => {
    expect(toggleQuick([], ['biceps', 'triceps', 'forearms'])).toEqual(['biceps', 'forearms', 'triceps']);
    const arms = toggleQuick([], ['biceps', 'triceps', 'forearms']);
    expect(toggleQuick(arms, ['biceps', 'triceps', 'forearms'])).toEqual([]);
    const full = toggleQuick([], muscleOrder);
    expect(full).toEqual([...muscleOrder]);
    expect(full).toHaveLength(18);
    expect(snapDuration(50)).toBe(45);
    expect(snapDuration(undefined)).toBe(45);
  });
});
