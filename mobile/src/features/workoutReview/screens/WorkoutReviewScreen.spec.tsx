import { beforeEach, describe, expect, it, jest } from '@jest/globals';
import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { fireEvent, waitFor } from '@testing-library/react-native';
import type { AppStackParamList } from '../../../app/navigation/types';
import { ApiError } from '../../../services/api/problem';
import { useSessionStore } from '../../../store/sessionStore';
import { renderWithProviders } from '../../../test/render';
import { generateWorkoutReview, getLatestWorkoutReview, getWorkoutReview } from '../api/workoutReview.api';
import { analysis, facts, review } from '../test/fixtures';
import { WorkoutReviewScreen } from './WorkoutReviewScreen';

const mockOpenGenerate = jest.fn();
jest.mock('../../plan/useWorkoutGenerateGate', () => ({ useWorkoutGenerateGate: () => ({ openGenerate: mockOpenGenerate, dialog: null }) }));
jest.mock('../api/workoutReview.api', () => ({ getWorkoutReview: jest.fn(), getLatestWorkoutReview: jest.fn(), generateWorkoutReview: jest.fn() }));

type Props = NativeStackScreenProps<AppStackParamList, 'WorkoutReview'>;
const navigate = jest.fn();
const navigation = { navigate } as unknown as Props['navigation'];

function route(params?: Props['route']['params']): Props['route'] {
  return { key: 'review', name: 'WorkoutReview', params } as Props['route'];
}

describe('WorkoutReviewScreen', () => {
  beforeEach(() => {
    jest.clearAllMocks();
    useSessionStore.setState({
      status: 'authenticated', accessToken: 'token', refreshToken: 'refresh', expiresAt: '2099-01-01T00:00:00Z',
      user: { id: 'user-1', email: 'ada@example.com', firstName: 'Ada', lastName: 'Lovelace' },
      currentTenant: { id: 'tenant-a', name: 'Ada Personal', type: 'Personal', status: 'Active' },
    });
  });

  it('shows the stored review without calling the AI again', async () => {
    jest.mocked(getWorkoutReview).mockResolvedValue(review());
    const view = await renderWithProviders(<WorkoutReviewScreen navigation={navigation} route={route({ sessionId: 'session-1' })} />);
    expect(await view.findByText('Upper Body Strength')).toBeTruthy();
    expect(view.getByText('Workout Review')).toBeTruthy();
    expect(view.getByText('AI analysis of your latest workout.')).toBeTruthy();
    expect(view.getByText('AI REVIEW')).toBeTruthy();
    expect(view.getByText('A steady session with consistent working sets.')).toBeTruthy();
    expect(view.getByText('45 min')).toBeTruthy();
    expect(view.getByText('15')).toBeTruthy();
    expect(view.getByText('Moderate')).toBeTruthy();
    expect(view.getByText('What you did well')).toBeTruthy();
    expect(view.getByText('You completed every planned exercise.')).toBeTruthy();
    expect(view.getByText('Areas to improve')).toBeTruthy();
    expect(view.getByText('Key insights')).toBeTruthy();
    expect(view.getByText('AI Recommendations')).toBeTruthy();
    expect(view.getByText('Add a small load')).toBeTruthy();
    expect(generateWorkoutReview).not.toHaveBeenCalled();
  });

  it('shows no score, calories or comparison when none are supplied', async () => {
    jest.mocked(getWorkoutReview).mockResolvedValue(review());
    const view = await renderWithProviders(<WorkoutReviewScreen navigation={navigation} route={route({ sessionId: 'session-1' })} />);
    await view.findByText('Upper Body Strength');
    expect(view.queryByText('Workout score')).toBeNull();
    expect(view.queryByText(/calories/i)).toBeNull();
    expect(view.queryByText(/compared with your previous/i)).toBeNull();
  });

  it('shows a score only when it is valid and explained', async () => {
    jest.mocked(getWorkoutReview).mockResolvedValue(review({ analysis: { ...analysis, score: 82, scoreExplanation: 'Based on completion and volume.' } }));
    const view = await renderWithProviders(<WorkoutReviewScreen navigation={navigation} route={route({ sessionId: 'session-1' })} />);
    expect(await view.findByText('Workout score')).toBeTruthy();
    expect(view.getByText('Based on completion and volume.')).toBeTruthy();
  });

  it('hides the score when it is out of range', async () => {
    jest.mocked(getWorkoutReview).mockResolvedValue(review({ analysis: { ...analysis, score: 140, scoreExplanation: 'Too high.' } }));
    const view = await renderWithProviders(<WorkoutReviewScreen navigation={navigation} route={route({ sessionId: 'session-1' })} />);
    await view.findByText('Upper Body Strength');
    expect(view.queryByText('Workout score')).toBeNull();
  });

  it('shows the volume comparison only when the backend measured one', async () => {
    jest.mocked(getWorkoutReview).mockResolvedValue(review({
      facts: { ...facts, previousComparison: { previousSessionId: 'session-0', previousCompletedAt: '2026-09-25T10:00:00Z', currentVolume: 1100, previousVolume: 1000, changePercent: 10 } },
    }));
    const view = await renderWithProviders(<WorkoutReviewScreen navigation={navigation} route={route({ sessionId: 'session-1' })} />);
    expect(await view.findByText(/Total volume \+10%/)).toBeTruthy();
  });

  it('renders a partial AI response without empty cards', async () => {
    jest.mocked(getWorkoutReview).mockResolvedValue(review({
      analysis: { summary: 'Short review.', strengths: ['Good effort.'], improvements: [], insights: [], recommendations: [] },
    }));
    const view = await renderWithProviders(<WorkoutReviewScreen navigation={navigation} route={route({ sessionId: 'session-1' })} />);
    expect(await view.findByText('Good effort.')).toBeTruthy();
    expect(view.queryByText('Areas to improve')).toBeNull();
    expect(view.queryByText('Key insights')).toBeNull();
    expect(view.queryByText('AI Recommendations')).toBeNull();
  });

  it('generates a review when none exists and the user came from workout completion', async () => {
    jest.mocked(getWorkoutReview).mockResolvedValue(review({ status: 'NotGenerated', analysis: null, generatedAt: null }));
    jest.mocked(generateWorkoutReview).mockResolvedValue(review());
    const view = await renderWithProviders(<WorkoutReviewScreen navigation={navigation} route={route({ sessionId: 'session-1', autoGenerate: true })} />);
    expect(await view.findByText('A steady session with consistent working sets.')).toBeTruthy();
    expect(generateWorkoutReview).toHaveBeenCalledTimes(1);
    expect(generateWorkoutReview).toHaveBeenCalledWith('session-1', false);
  });

  it('waits for the user before generating when opened from history', async () => {
    jest.mocked(getWorkoutReview).mockResolvedValue(review({ status: 'NotGenerated', analysis: null, generatedAt: null }));
    jest.mocked(generateWorkoutReview).mockResolvedValue(review());
    const view = await renderWithProviders(<WorkoutReviewScreen navigation={navigation} route={route({ sessionId: 'session-1' })} />);
    expect(await view.findByText('No AI review yet')).toBeTruthy();
    expect(generateWorkoutReview).not.toHaveBeenCalled();
    fireEvent.press(view.getByRole('button', { name: 'Generate AI review' }));
    expect(await view.findByText('AI REVIEW')).toBeTruthy();
    expect(generateWorkoutReview).toHaveBeenCalledTimes(1);
  });

  it('shows the loading state while the review loads', async () => {
    jest.mocked(getWorkoutReview).mockReturnValue(new Promise(() => undefined));
    const view = await renderWithProviders(<WorkoutReviewScreen navigation={navigation} route={route({ sessionId: 'session-1' })} />);
    expect(await view.findByText('Loading workout details...')).toBeTruthy();
  });

  it('shows the generating state while the backend is generating', async () => {
    jest.mocked(getWorkoutReview).mockResolvedValue(review({ status: 'Generating', analysis: null, generatedAt: null }));
    const view = await renderWithProviders(<WorkoutReviewScreen navigation={navigation} route={route({ sessionId: 'session-1' })} />);
    expect(await view.findByText('Reviewing your workout...')).toBeTruthy();
    expect(view.getByText('Analyzing your training volume, exercise completion and progress.')).toBeTruthy();
    expect(view.getByText('Upper Body Strength')).toBeTruthy();
  });

  it('shows a failure message with retry and keeps the workout saved', async () => {
    jest.mocked(getWorkoutReview).mockResolvedValue(review({ status: 'Failed', failureCode: 'ai.unavailable', analysis: null, generatedAt: null }));
    jest.mocked(generateWorkoutReview).mockResolvedValue(review());
    const view = await renderWithProviders(<WorkoutReviewScreen navigation={navigation} route={route({ sessionId: 'session-1' })} />);
    expect(await view.findByText("We couldn't generate your workout review.")).toBeTruthy();
    expect(view.getByText('Your workout is saved. You can try again.')).toBeTruthy();
    fireEvent.press(view.getByRole('button', { name: 'Try again' }));
    expect(await view.findByText('AI REVIEW')).toBeTruthy();
    expect(generateWorkoutReview).toHaveBeenCalledWith('session-1', false);
  });

  it('shows the failure state when generation is rejected, then allows another attempt', async () => {
    jest.mocked(getWorkoutReview).mockResolvedValue(review({ status: 'NotGenerated', analysis: null, generatedAt: null }));
    jest.mocked(generateWorkoutReview).mockRejectedValueOnce(new ApiError('AI unavailable', 503, null)).mockResolvedValueOnce(review());
    const view = await renderWithProviders(<WorkoutReviewScreen navigation={navigation} route={route({ sessionId: 'session-1', autoGenerate: true })} />);
    expect(await view.findByText("We couldn't generate your workout review.")).toBeTruthy();
    fireEvent.press(view.getByRole('button', { name: 'Try again' }));
    expect(await view.findByText('AI REVIEW')).toBeTruthy();
    expect(generateWorkoutReview).toHaveBeenCalledTimes(2);
  });

  it('shows the empty state when there is no completed workout', async () => {
    jest.mocked(getLatestWorkoutReview).mockRejectedValue(new ApiError('none', 404, null));
    const view = await renderWithProviders(<WorkoutReviewScreen navigation={navigation} route={route()} />);
    expect(await view.findByText('No completed workout available yet.')).toBeTruthy();
    expect(view.getByText('Complete a workout to receive your personalized AI review.')).toBeTruthy();
    expect(generateWorkoutReview).not.toHaveBeenCalled();
  });

  it('reviews the latest completed workout when no session is given', async () => {
    jest.mocked(getLatestWorkoutReview).mockResolvedValue(review({ workoutSessionId: 'session-9' }));
    const view = await renderWithProviders(<WorkoutReviewScreen navigation={navigation} route={route({ autoGenerate: true })} />);
    expect(await view.findByText('Upper Body Strength')).toBeTruthy();
    expect(getWorkoutReview).not.toHaveBeenCalled();
    fireEvent.press(view.getByRole('button', { name: 'View Workout Details' }));
    expect(navigate).toHaveBeenCalledWith('SessionDetail', { sessionId: 'session-9' });
  });

  it('opens workout details and the existing planner without changing the plan', async () => {
    jest.mocked(getWorkoutReview).mockResolvedValue(review());
    const view = await renderWithProviders(<WorkoutReviewScreen navigation={navigation} route={route({ sessionId: 'session-1' })} />);
    await view.findByText('Upper Body Strength');
    fireEvent.press(view.getByRole('button', { name: 'View Workout Details' }));
    expect(navigate).toHaveBeenCalledWith('SessionDetail', { sessionId: 'session-1' });
    fireEvent.press(view.getByRole('button', { name: 'Plan Next Workout' }));
    expect(mockOpenGenerate).toHaveBeenCalledTimes(1);
  });
});
