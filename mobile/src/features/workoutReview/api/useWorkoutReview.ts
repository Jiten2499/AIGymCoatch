import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useCallback, useEffect, useRef } from 'react';
import { isNotFound } from '../../../services/api/problem';
import { tenantKey } from '../../fitness/api/keys';
import { useTenantId } from '../../fitness/api/queries';
import type { WorkoutReview } from '../types';
import { generateWorkoutReview, getLatestWorkoutReview, getWorkoutReview } from './workoutReview.api';

export type WorkoutReviewView = 'loading' | 'noWorkout' | 'error' | 'generating' | 'failed' | 'notGenerated' | 'ready';

const pollMs = 3000;

/**
 * Loads the stored review for a session (or for the latest completed session when no id is given) and exposes one
 * guarded generate action. The stored review is always read first; a model call happens only when the user asks for
 * one (or arrived through an explicit "review my workout" action) and never while another call is in flight.
 */
export function useWorkoutReviewController(sessionId: string | undefined, autoGenerate: boolean) {
  const tenantId = useTenantId();
  const client = useQueryClient();
  const key = tenantKey(tenantId, 'workoutReview', sessionId ?? 'latest');
  const review = useQuery({
    queryKey: key,
    enabled: Boolean(tenantId),
    retry: (count, error) => !isNotFound(error) && count < 1,
    queryFn: ({ signal }) => (sessionId ? getWorkoutReview(sessionId, signal) : getLatestWorkoutReview(signal)),
    refetchInterval: (query) => (query.state.data?.status === 'Generating' ? pollMs : false),
  });
  const targetId = sessionId ?? review.data?.workoutSessionId;
  const inFlight = useRef(false);
  const autoStarted = useRef<string | null>(null);

  const generate = useMutation({
    mutationFn: ({ regenerate }: { regenerate: boolean }) => generateWorkoutReview(targetId ?? '', regenerate),
    onSuccess: (result: WorkoutReview) => {
      client.setQueryData(key, result);
      client.setQueryData(tenantKey(tenantId, 'workoutReview', result.workoutSessionId), result);
      if (sessionId) {
        void client.invalidateQueries({ queryKey: tenantKey(tenantId, 'workoutReview', 'latest') });
      }
    },
    onSettled: () => {
      inFlight.current = false;
    },
  });

  const start = useCallback(
    (regenerate = false) => {
      if (inFlight.current || !targetId) {
        return;
      }
      inFlight.current = true;
      generate.mutate({ regenerate });
    },
    [generate, targetId],
  );

  const status = review.data?.status;
  useEffect(() => {
    if (autoGenerate && status === 'NotGenerated' && targetId && autoStarted.current !== targetId) {
      autoStarted.current = targetId;
      start(false);
    }
  }, [autoGenerate, start, status, targetId]);

  const hasAnalysis = review.data?.analysis != null;
  let view: WorkoutReviewView;
  if (review.isLoading) {
    view = 'loading';
  } else if (review.isError) {
    view = !sessionId && isNotFound(review.error) ? 'noWorkout' : 'error';
  } else if (generate.isPending || status === 'Generating') {
    view = 'generating';
  } else if (generate.isError && !hasAnalysis) {
    view = 'failed';
  } else if (status === 'Failed') {
    view = 'failed';
  } else if (status === 'NotGenerated') {
    view = autoGenerate && !generate.isError ? 'generating' : 'notGenerated';
  } else {
    view = review.data ? 'ready' : 'loading';
  }

  return {
    view,
    review: review.data,
    queryError: review.error,
    refetch: () => void review.refetch(),
    generate: start,
    regenerateFailed: generate.isError && hasAnalysis,
  };
}
