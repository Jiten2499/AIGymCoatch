import { applyWorkspaceBasics, toAssessmentGender, toAssessmentGoal } from './workspaceBasics';
import { emptyDraft } from './draft';
import type { WorkspaceProfile } from '../profile/workspaceProfile.api';

const profile: WorkspaceProfile = {
  firstName: 'Ada',
  lastName: 'Lovelace',
  email: 'ada@gym.test',
  phone: '+15550001111',
  dateOfBirth: '1992-04-12',
  gender: 'NonBinary',
  address: '12 Lake Road',
  city: 'Pune',
  state: 'MH',
  postalCode: '411001',
  country: 'India',
  fitnessGoal: 'FatLoss',
};

describe('applyWorkspaceBasics', () => {
  it('fills empty assessment fields from the Growventur workspace profile', () => {
    const draft = applyWorkspaceBasics(emptyDraft(), profile);
    expect(draft.dateOfBirth).toBe('1992-04-12');
    expect(draft.gender).toBe('Other');
    expect(draft.country).toBe('India');
    expect(draft.primaryGoal).toBe('WeightLoss');
  });

  it('keeps values the member already saved on the assessment', () => {
    const draft = applyWorkspaceBasics({
      ...emptyDraft(),
      dateOfBirth: '1990-01-01',
      gender: 'Female',
      country: 'Nepal',
      primaryGoal: 'Strength',
    }, profile);
    expect(draft.dateOfBirth).toBe('1990-01-01');
    expect(draft.gender).toBe('Female');
    expect(draft.country).toBe('Nepal');
    expect(draft.primaryGoal).toBe('Strength');
  });

  it('maps gym gender and goal labels onto assessment choices', () => {
    expect(toAssessmentGender('Female')).toBe('Female');
    expect(toAssessmentGender('NonBinary')).toBe('Other');
    expect(toAssessmentGoal('Strength')).toBe('Strength');
    expect(toAssessmentGoal('Mobility')).toBe('');
  });
});
