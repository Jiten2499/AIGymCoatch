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

  it('keeps the earlier review visible when a regeneration fails', async () => {
    jest.mocked(getWorkoutReview).mockResolvedValue(review());
    jest.mocked(generateWorkoutReview).mockRejectedValue(new ApiError('AI unavailable', 503, null));
    const view = await renderWithProviders(<WorkoutReviewScreen navigation={navigation} route={route({ sessionId: 'session-1' })} />);
    fireEvent.press(await view.findByRole('button', { name: 'Regenerate review' }));
    await waitFor(() => expect(view.getByText("We couldn't refresh your review. Your earlier review is still saved.")).toBeTruthy());
    expect(view.getByText('A steady session with consistent working sets.')).toBeTruthy();
    expect(generateWorkoutReview).toHaveBeenCalledWith('session-1', true);
  });

  it('does not start a second generation while one is running', async () => {
    jest.mocked(getWorkoutReview).mockResolvedValue(review({ status: 'NotGenerated', analysis: null, generatedAt: null }));
    jest.mocked(generateWorkoutReview).mockReturnValue(new Promise(() => undefined));
    const view = await renderWithProviders(<WorkoutReviewScreen navigation={navigation} route={route({ sessionId: 'session-1', autoGenerate: true })} />);
    expect(await view.findByText('Reviewing your workout...')).toBeTruthy();
    expect(generateWorkoutReview).toHaveBeenCalledTimes(1);
    expect(view.queryByRole('button', { name: 'Generate AI review' })).toBeNull();
  });
});
