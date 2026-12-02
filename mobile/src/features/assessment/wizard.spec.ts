import { emptyDraft } from './draft';
import { lengthToDisplay, lengthToStored, weightToDisplay, weightToStored } from './units';
import { issuesFor, storedStepForFlow } from './wizard';

describe('assessment wizard flows', () => {
  it('maps workout and nutrition progress onto server steps', () => {
    expect(storedStepForFlow('workout', 0, false)).toBe(1);
    expect(storedStepForFlow('workout', 4, true)).toBe(8);
    expect(storedStepForFlow('nutrition', 0, false)).toBe(4);
    expect(storedStepForFlow('nutrition', 4, true)).toBe(8);
  });

  it('validates workout goals without requiring diet', () => {
    const draft = emptyDraft();
    expect(issuesFor('workout', 'goals', draft).map((issue) => issue.field)).toEqual(['primaryGoal', 'fitnessLevel']);
    expect(issuesFor('workout', 'submit', draft).some((issue) => issue.field === 'dietType')).toBe(false);
  });

  it('validates nutrition diet without requiring fitness level', () => {
    const draft = emptyDraft();
    expect(issuesFor('nutrition', 'diet', draft).some((issue) => issue.field === 'dietType')).toBe(true);
    expect(issuesFor('nutrition', 'submit', draft).some((issue) => issue.field === 'fitnessLevel')).toBe(false);
  });

  it('keeps centimetres and kilograms as the stored values', () => {
    expect(lengthToStored('70', 'Imperial')).toBe('177.8');
    expect(lengthToDisplay('177.8', 'Imperial')).toBe('70');
    expect(weightToStored('154', 'Imperial')).toBe('69.9');
    expect(weightToDisplay('69.9', 'Imperial')).toBe('154.1');
  });
});
