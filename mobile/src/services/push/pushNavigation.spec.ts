import { describe, expect, it } from '@jest/globals';
import { destinationForPush } from './pushNavigation';

describe('destinationForPush', () => {
  it('opens the conversation for a chat alert', () => {
    expect(destinationForPush({ type: 'chat.message', conversationId: 'thread-1' })).toEqual({
      name: 'ChatThread',
      params: { conversationId: 'thread-1', title: 'Chat', role: 'Member' },
    });
  });

  it('opens the workout plan when a trainer publishes an update', () => {
    expect(destinationForPush({ type: 'workout.plan.updated', referenceId: 'plan-1' })).toEqual({
      name: 'WorkoutPlan',
      params: { programId: 'plan-1' },
    });
  });

  it('opens today\'s plan for a reminder and the summary after completion', () => {
    expect(destinationForPush({ type: 'workout.reminder', referenceId: 'plan-2' })?.name).toBe('WorkoutPlan');
    expect(destinationForPush({ type: 'workout.completed', referenceId: 'session-1' })).toEqual({
      name: 'WorkoutSummary',
      params: { sessionId: 'session-1' },
    });
  });

  it('opens the circular that was published', () => {
    expect(destinationForPush({ type: 'circular.published', communicationId: 'circular-1' })).toEqual({
      name: 'CommunicationDetail',
      params: { communicationId: 'circular-1' },
    });
  });

  it('keeps account and trainer alerts on existing screens', () => {
    expect(destinationForPush({ type: 'trainer.assigned' })?.name).toBe('Profile');
    expect(destinationForPush({ type: 'account.updated' })?.name).toBe('Notifications');
    expect(destinationForPush({ type: 'progress.milestone' })?.name).toBe('Challenges');
  });

  it('opens the community post or profile for a social alert', () => {
    expect(destinationForPush({ type: 'community.post', referenceId: 'post-1' })).toEqual({ name: 'CommunityPost', params: { postId: 'post-1' } });
    expect(destinationForPush({ type: 'community.follow', referenceId: 'user-2' })).toEqual({ name: 'CommunityProfile', params: { userId: 'user-2' } });
  });

  it('opens Water & Habits for a water reminder', () => {
    expect(destinationForPush({ type: 'water.reminder' })).toEqual({ name: 'NutritionWaterHabits' });
  });

  it('does not invent a route when the payload has no destination', () => {
    expect(destinationForPush({})).toBeNull();
  });
});
