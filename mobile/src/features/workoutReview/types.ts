export type WorkoutReviewStatus = 'NotGenerated' | 'Generating' | 'Generated' | 'Failed';

export type WorkoutIntensity = 'Light' | 'Moderate' | 'High';

/** Measurements recorded in the workout, or derived from them by the backend. */
export type WorkoutReviewFacts = {
  workoutName: string | null;
  startedAt: string | null;
  completedAt: string | null;
  durationMinutes: number | null;
  muscleGroups: string[];
  exercisesCompleted: number;
  exercisesLogged: number;
  setsCompleted: number;
  setsLogged: number;
  averageRpe: number | null;
  intensity: WorkoutIntensity | null;
  previousComparison: {
    previousSessionId: string;
    previousCompletedAt: string | null;
    currentVolume: number;
    previousVolume: number;
    changePercent: number;
  } | null;
};

export type WorkoutReviewRecommendation = {
  category: string;
  title: string;
  description: string;
};

/** AI observations and suggestions. These are opinions, not recorded data. */
export type WorkoutReviewAnalysis = {
  summary: string;
  strengths: string[];
  improvements: string[];
  insights: string[];
  recommendations: WorkoutReviewRecommendation[];
  /** Only shown when a validated score and its explanation are supplied. The current backend does not produce one. */
  score?: number | null;
  scoreExplanation?: string | null;
};

export type WorkoutReview = {
  workoutSessionId: string;
  status: WorkoutReviewStatus;
  failureCode: string | null;
  generatedAt: string | null;
  facts: WorkoutReviewFacts;
  analysis: WorkoutReviewAnalysis | null;
};
