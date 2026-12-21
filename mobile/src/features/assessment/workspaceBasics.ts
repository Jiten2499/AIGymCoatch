import type { WorkspaceProfile } from '../profile/workspaceProfile.api';
import { assessmentGoals } from './types';
import type { AssessmentDraft } from './types';

const assessmentGenders = new Set(['Male', 'Female', 'Other', 'PreferNotToSay']);
const goals = new Set<string>(assessmentGoals);

export function toAssessmentGender(gender: string | null | undefined) {
  const value = gender?.trim() ?? '';
  if (value === 'NonBinary') {
    return 'Other';
  }
  return assessmentGenders.has(value) ? value : '';
}

export function toAssessmentGoal(goal: string | null | undefined) {
  const value = goal?.trim() ?? '';
  if (value === 'FatLoss') {
    return 'WeightLoss';
  }
  return goals.has(value) ? value : '';
}

export function applyWorkspaceBasics(draft: AssessmentDraft, profile: WorkspaceProfile | null | undefined): AssessmentDraft {
  if (!profile) {
    return draft;
  }

  const dateOfBirth = draft.dateOfBirth || profile.dateOfBirth?.slice(0, 10) || '';
  const gender = draft.gender || toAssessmentGender(profile.gender);
  const country = draft.country || profile.country?.trim() || '';
  const primaryGoal = draft.primaryGoal || toAssessmentGoal(profile.fitnessGoal);
  if (dateOfBirth === draft.dateOfBirth && gender === draft.gender && country === draft.country && primaryGoal === draft.primaryGoal) {
    return draft;
  }

  return { ...draft, dateOfBirth, gender, country, primaryGoal };
}
