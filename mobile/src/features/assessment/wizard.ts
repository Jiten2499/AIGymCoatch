import type { AssessmentDraft } from './types';

export const workoutStepIds = ['goals', 'body', 'activity', 'training', 'review'] as const;
export const nutritionStepIds = ['diet', 'habits', 'restrictions', 'lifestyle', 'review'] as const;

export type WorkoutStepId = (typeof workoutStepIds)[number];
export type NutritionStepId = (typeof nutritionStepIds)[number];
export type FlowId = 'workout' | 'nutrition';

export type AssessmentIssue = { field: string; message: string };

export type DraftEditor = {
  draft: AssessmentDraft;
  issues: AssessmentIssue[];
  patch: (updater: (current: AssessmentDraft) => AssessmentDraft) => void;
};

export function issueMessage(issues: AssessmentIssue[], field: string) {
  return issues.find((issue) => issue.field === field)?.message;
}

export function stepIndex<T extends string>(steps: readonly T[], step: T) {
  return steps.indexOf(step);
}

export function storedStepForFlow(flow: FlowId, index: number, submit: boolean) {
  if (submit) {
    return 8;
  }
  if (flow === 'workout') {
    return Math.min(5, Math.max(1, index + 1));
  }
  return Math.min(8, Math.max(4, index + 4));
}

export function issuesFor(flow: FlowId, step: string | 'submit', draft: AssessmentDraft): AssessmentIssue[] {
  if (flow === 'workout') {
    return workoutIssues(step, draft);
  }
  return nutritionIssues(step, draft);
}

export function stepForIssue(flow: FlowId, field: string): string {
  if (flow === 'workout') {
    return workoutIssueStep[field] ?? 'review';
  }
  return nutritionIssueStep[field] ?? 'review';
}

const workoutIssueStep: Record<string, WorkoutStepId> = {
  primaryGoal: 'goals',
  fitnessLevel: 'goals',
  customGoalTimelineDays: 'goals',
  dateOfBirth: 'body',
  heightCm: 'body',
  currentWeightKg: 'body',
  targetWeightKg: 'body',
  bodyFatPercentage: 'body',
  measurementBodyFat: 'body',
  daysPerWeek: 'training',
};

const nutritionIssueStep: Record<string, NutritionStepId> = {
  dateOfBirth: 'lifestyle',
  heightCm: 'lifestyle',
  currentWeightKg: 'lifestyle',
  dietType: 'diet',
  mealsPerDay: 'habits',
};

function workoutIssues(step: string | 'submit', draft: AssessmentDraft): AssessmentIssue[] {
  const issues: AssessmentIssue[] = [];
  const include = (id: WorkoutStepId) => step === 'submit' || step === id;
  if (include('goals')) {
    issues.push(
      ...([
        !draft.primaryGoal ? issue('primaryGoal', 'assessment.errors.goal') : null,
        !draft.fitnessLevel ? issue('fitnessLevel', 'assessment.errors.level') : null,
        draft.goalTimeline === 'Custom' && !inRange(int(draft.customGoalTimelineDays), 1, 730) ? issue('customGoalTimelineDays', 'assessment.errors.customDays') : null,
      ].filter(Boolean) as AssessmentIssue[]),
    );
  }
  if (include('body')) {
    issues.push(
      ...([
        dateIssue(draft.dateOfBirth),
        rangeIssue(draft.heightCm, 50, 300, 'heightCm', 'assessment.errors.height', true),
        rangeIssue(draft.currentWeightKg, 20, 500, 'currentWeightKg', 'assessment.errors.weight', true),
        draft.targetWeightKg && !inRange(num(draft.targetWeightKg), 20, 500) ? issue('targetWeightKg', 'assessment.errors.target') : null,
        draft.bodyFatPercentage && !inRange(num(draft.bodyFatPercentage), 1, 70) ? issue('bodyFatPercentage', 'assessment.errors.bodyFat') : null,
        draft.measurements.bodyFatPercentage != null && !inRange(draft.measurements.bodyFatPercentage, 1, 70) ? issue('measurementBodyFat', 'assessment.errors.bodyFat') : null,
      ].filter(Boolean) as AssessmentIssue[]),
    );
  }
  if (include('training')) {
    const days = draft.workout.daysPerWeek;
    if (days != null && !inRange(days, 1, 7)) {
      issues.push(issue('daysPerWeek', 'assessment.errors.days'));
    }
  }
  return issues;
}

function nutritionIssues(step: string | 'submit', draft: AssessmentDraft): AssessmentIssue[] {
  const issues: AssessmentIssue[] = [];
  const include = (id: NutritionStepId) => step === 'submit' || step === id;
  if (include('diet')) {
    issues.push(
      ...([
        !draft.diet.dietType ? issue('dietType', 'assessment.errors.diet') : null,
        draft.diet.dietType === 'Vegan' && (draft.diet.eggsAllowed === true || draft.diet.dairyConsumption === 'Yes') ? issue('dietType', 'assessment.errors.vegan') : null,
      ].filter(Boolean) as AssessmentIssue[]),
    );
  }
  if (include('habits')) {
    const meals = draft.diet.mealsPerDay;
    if (meals != null && !inRange(meals, 2, 8)) {
      issues.push(issue('mealsPerDay', 'assessment.errors.meals'));
    }
  }
  if (include('lifestyle') || step === 'submit') {
    issues.push(
      ...([
        dateIssue(draft.dateOfBirth),
        rangeIssue(draft.heightCm, 50, 300, 'heightCm', 'assessment.errors.height', true),
        rangeIssue(draft.currentWeightKg, 20, 500, 'currentWeightKg', 'assessment.errors.weight', true),
      ].filter(Boolean) as AssessmentIssue[]),
    );
  }
  return issues;
}

function dateIssue(value: string): AssessmentIssue | null {
  if (!value || !/^\d{4}-\d{2}-\d{2}$/.test(value)) {
    return issue('dateOfBirth', 'assessment.errors.dob');
  }
  const birth = new Date(`${value}T00:00:00Z`);
  if (Number.isNaN(birth.getTime())) {
    return issue('dateOfBirth', 'assessment.errors.dob');
  }
  const today = new Date();
  const oldest = new Date(Date.UTC(today.getUTCFullYear() - 120, today.getUTCMonth(), today.getUTCDate()));
  if (birth >= new Date(Date.UTC(today.getUTCFullYear(), today.getUTCMonth(), today.getUTCDate())) || birth <= oldest) {
    return issue('dateOfBirth', 'assessment.errors.dobRange');
  }
  return null;
}

function rangeIssue(value: string, min: number, max: number, field: string, message: string, required: boolean) {
  if (!value.trim()) {
    return required ? issue(field, message) : null;
  }
  return inRange(num(value), min, max) ? null : issue(field, message);
}

function issue(field: string, message: string): AssessmentIssue {
  return { field, message };
}

function inRange(value: number | null, min: number, max: number) {
  return value != null && value >= min && value <= max;
}

function num(value: string) {
  const parsed = Number.parseFloat(value);
  return Number.isFinite(parsed) ? parsed : null;
}

function int(value: string) {
  const parsed = Number.parseInt(value, 10);
  return Number.isFinite(parsed) ? parsed : null;
}
