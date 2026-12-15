import type { WorkoutReview, WorkoutReviewAnalysis, WorkoutReviewFacts } from '../types';

export const facts: WorkoutReviewFacts = {
  workoutName: 'Upper Body Strength',
  startedAt: '2026-10-02T10:00:00Z',
  completedAt: '2026-10-02T10:45:00Z',
  durationMinutes: 45,
  muscleGroups: ['Chest', 'Back'],
  exercisesCompleted: 5,
  exercisesLogged: 5,
  setsCompleted: 15,
  setsLogged: 16,
  averageRpe: 7.5,
  intensity: 'Moderate',
  previousComparison: null,
};

export const analysis: WorkoutReviewAnalysis = {
  summary: 'A steady session with consistent working sets.',
  strengths: ['You completed every planned exercise.'],
  improvements: ['Rest periods varied between sets.'],
  insights: ['Volume was spread evenly across the session.'],
  recommendations: [
    { category: 'Progression', title: 'Add a small load', description: 'Try 2.5 kg more on your first lift next time.' },
    { category: 'FocusArea', title: 'Add back work', description: 'Include one extra pulling set.' },
  ],
};

export function review(overrides: Partial<WorkoutReview> = {}): WorkoutReview {
  return {
    workoutSessionId: 'session-1',
    status: 'Generated',
    failureCode: null,
    generatedAt: '2026-10-02T11:00:00Z',
    facts,
    analysis,
    ...overrides,
  };
}
