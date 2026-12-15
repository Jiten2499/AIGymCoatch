import { apiClient } from '../../../services/api/client';
import type { FitnessGoalType, FitnessLevel } from '../../fitness/types';

const aiTimeout = 60_000;

export type MuscleMatchExercise = {
  exerciseId: string;
  name: string;
  muscleGroup: string;
  equipment: string | null;
  difficulty: string;
  primaryMatch: boolean;
  matchedMuscles: string[];
};

export type MuscleMatchResult = {
  equipment: string[];
  primary: MuscleMatchExercise[];
  secondary: MuscleMatchExercise[];
  unsupportedMuscles: string[];
};

export type MuscleWorkoutExercise = {
  exerciseId: string;
  name: string;
  muscleGroup: string;
  sets: number;
  reps: number | null;
  durationSeconds: number | null;
  restSeconds: number;
  notes: string | null;
  primaryMatch: boolean;
};

export type MuscleWorkoutPreview = {
  title: string;
  description: string;
  warning: string | null;
  goal: string;
  level: string;
  durationMinutes: number;
  targetMuscles: string[];
  exercises: MuscleWorkoutExercise[];
};

export type MuscleWorkoutRequest = {
  targetMuscleGroupIds: string[];
  fitnessGoal: FitnessGoalType;
  experienceLevel: FitnessLevel;
  durationMinutes: number;
  equipment: string[];
};

export async function matchMuscleExercises(request: Pick<MuscleWorkoutRequest, 'targetMuscleGroupIds' | 'experienceLevel' | 'equipment'>, signal?: AbortSignal): Promise<MuscleMatchResult> {
  const response = await apiClient.post<MuscleMatchResult>('/ai/workouts/by-muscle/matches', request, { signal });
  return response.data;
}

export async function generateMuscleWorkout(request: MuscleWorkoutRequest, signal?: AbortSignal): Promise<MuscleWorkoutPreview> {
  const response = await apiClient.post<MuscleWorkoutPreview>('/ai/workouts/by-muscle', request, { timeout: aiTimeout, signal });
  return response.data;
}
