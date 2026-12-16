import { beforeEach, describe, expect, it, jest } from '@jest/globals';
import { fireEvent, waitFor } from '@testing-library/react-native';
import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import type { BottomTabScreenProps } from '@react-navigation/bottom-tabs';
import type { CompositeScreenProps } from '@react-navigation/native';
import type { AppStackParamList, MemberTabParamList } from '../../../app/navigation/types';
import { renderWithProviders } from '../../../test/render';
import { useSessionStore } from '../../../store/sessionStore';
import { listFeatureFlags } from '../../licensing/api/licenses.api';
import { getCommunityFeed, listCommunityFollowing, toggleCommunityLike } from '../api/community.api';
import { CommunityFeedScreen } from './CommunityFeedScreen';

jest.mock('../../licensing/api/licenses.api', () => ({ listFeatureFlags: jest.fn() }));
jest.mock('../api/community.api', () => ({
  getCommunityFeed: jest.fn(),
  listCommunityFollowing: jest.fn(),
  toggleCommunityLike: jest.fn(),
  deleteCommunityPost: jest.fn(),
  reportCommunity: jest.fn(),
  setCommunityBlock: jest.fn(),
}));

const navigation = { navigate: jest.fn() } as unknown as CompositeScreenProps<BottomTabScreenProps<MemberTabParamList, 'Community'>, NativeStackScreenProps<AppStackParamList>>['navigation'];
const post = {
  id: 'post-1', postType: 'Workout', caption: 'Stronger', publishedAt: new Date().toISOString(), authorUserId: 'user-2', authorName: 'Ben North', authorHasPhoto: false, gymName: 'North Gym', likeCount: 1, commentCount: 0, likedByMe: false, mediaId: null, mediaContentType: null,
  workout: { name: 'Upper Body', durationSeconds: 2700, exerciseCount: 6, setCount: 18, muscles: 'Chest', completedAt: new Date().toISOString() },
  achievement: null,
};

describe('CommunityFeedScreen', () => {
  beforeEach(() => {
    jest.clearAllMocks();
    useSessionStore.setState({
      status: 'authenticated', accessToken: 'token', refreshToken: 'refresh', expiresAt: '2099-01-01T00:00:00Z',
      user: { id: 'user-1', email: 'ada@example.com', firstName: 'Ada', lastName: 'Lovelace' },
      currentTenant: { id: 'tenant-a', name: 'North Gym', type: 'Gym', status: 'Active' },
    });
    jest.mocked(listFeatureFlags).mockResolvedValue([{ featureCode: 'COMMUNITY', enabled: true }]);
    jest.mocked(getCommunityFeed).mockResolvedValue({ items: [post], nextCursor: null, unreadCount: 2 });
    jest.mocked(listCommunityFollowing).mockResolvedValue({ items: [], total: 0 });
  });

  it('shows the gym feed and rolls a like back when the request fails', async () => {
    let fail: (error: Error) => void = () => undefined;
    jest.mocked(toggleCommunityLike).mockImplementation(() => new Promise((_, reject) => { fail = reject; }));
    const view = await renderWithProviders(<CommunityFeedScreen navigation={navigation} route={{ key: 'community', name: 'Community', params: undefined }} />);
    expect(await view.findByText('Ben North')).toBeTruthy();
    expect(view.getByText('Upper Body')).toBeTruthy();
    fireEvent.press(view.getByRole('button', { name: 'Like 1' }));
    expect(await view.findByRole('button', { name: 'Like 2' })).toBeTruthy();
    fail(new Error('offline'));
    await waitFor(() => expect(view.getByRole('button', { name: 'Like 1' })).toBeTruthy());
  });

  it('shows the following empty state', async () => {
    jest.mocked(getCommunityFeed).mockResolvedValue({ items: [], nextCursor: null, unreadCount: 0 });
    const view = await renderWithProviders(<CommunityFeedScreen navigation={navigation} route={{ key: 'community', name: 'Community', params: undefined }} />);
    fireEvent.press(await view.findByText('Following'));
    expect(await view.findByText(/not following anyone/)).toBeTruthy();
  });
});
