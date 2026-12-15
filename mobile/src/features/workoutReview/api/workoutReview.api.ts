import { apiClient } from '../../../services/api/client';
import type { WorkoutReview } from '../types';

const aiTimeout = 60_000;

export async function getWorkoutReview(sessionId: string, signal?: AbortSignal): Promise<WorkoutReview> {
  const response = await apiClient.get<WorkoutReview>(`/ai/workouts/sessions/${sessionId}/review`, { signal });
  return response.data;
}

export async function getLatestWorkoutReview(signal?: AbortSignal): Promise<WorkoutReview> {
  const response = await apiClient.get<WorkoutReview>('/ai/workouts/reviews/latest', { signal });
  return response.data;
}

export async function generateWorkoutReview(sessionId: string, regenerate = false, signal?: AbortSignal): Promise<WorkoutReview> {
  const response = await apiClient.post<WorkoutReview>(`/ai/workouts/sessions/${sessionId}/review`, { regenerate }, { timeout: aiTimeout, signal });
  return response.data;
}
