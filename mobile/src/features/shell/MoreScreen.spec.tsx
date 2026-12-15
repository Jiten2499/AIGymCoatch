import { beforeEach, describe, expect, it, jest } from '@jest/globals';
import { fireEvent } from '@testing-library/react-native';
import { endSession } from '../../services/auth/session';
import { useSessionStore } from '../../store/sessionStore';
import { useWorkspaceStore } from '../../store/workspaceStore';
import { renderWithProviders } from '../../test/render';
import { MoreScreen } from './MoreScreen';

const mockNavigate = jest.fn();
jest.mock('@react-navigation/native', () => {
  const actual = jest.requireActual<typeof import('@react-navigation/native')>('@react-navigation/native');
  return { ...actual, useNavigation: () => ({ navigate: mockNavigate }) };
});
jest.mock('../../services/auth/session', () => ({ endSession: jest.fn(async () => undefined) }));
const mockFeatures: { data: Record<string, boolean> } = { data: { AI_COACH: true } };
jest.mock('../licensing/api/featureQuery', () => ({
  useWorkspaceFeatures: () => mockFeatures,
}));
jest.mock('../approvals/api/approvals.api', () => ({
  getApprovalCount: jest.fn(async () => ({ pendingCount: 0 })),
}));

describe('MoreScreen', () => {
  beforeEach(() => {
    mockNavigate.mockClear();
    jest.mocked(endSession).mockClear();
    useSessionStore.setState({
      status: 'authenticated', accessToken: 'token', refreshToken: 'refresh', expiresAt: '2099-01-01T00:00:00Z',
      user: { id: 'user-1', email: 'ada@example.com', firstName: 'Ada', lastName: 'Lovelace' },
      currentTenant: { id: 'tenant-a', name: 'Ada Personal', type: 'Personal', status: 'Active' },
    });
    useWorkspaceStore.setState({ workspaces: [{ id: 'tenant-a', name: 'Ada Personal', type: 'Personal', status: 'Active', roles: ['PersonalOwner'] }] });
  });

  it('logs out from the More tab', async () => {
    const view = await renderWithProviders(<MoreScreen />);
    fireEvent.press(view.getByLabelText('Log out'));
    expect(endSession).toHaveBeenCalledTimes(1);
  });

  it('opens coach, challenges, settings, and GrowFit subscription for a personal workspace', async () => {
    const view = await renderWithProviders(<MoreScreen />);
    fireEvent.press(view.getByRole('button', { name: 'AI coach' }));
    fireEvent.press(view.getByRole('button', { name: 'Challenges' }));
    fireEvent.press(view.getByRole('button', { name: 'Settings' }));
    fireEvent.press(view.getByRole('button', { name: 'GrowFit subscription' }));
    expect(mockNavigate).toHaveBeenNthCalledWith(1, 'AiCoach');
    expect(mockNavigate).toHaveBeenNthCalledWith(2, 'Challenges');
    expect(mockNavigate).toHaveBeenNthCalledWith(3, 'Settings');
    expect(mockNavigate).toHaveBeenNthCalledWith(4, 'PersonalPlans');
    expect(view.queryByRole('button', { name: 'Notifications' })).toBeNull();
    expect(view.queryByRole('button', { name: 'Communications' })).toBeNull();
    expect(view.queryByRole('button', { name: 'Circulars' })).toBeNull();
    expect(view.queryByRole('button', { name: 'Business' })).toBeNull();
    expect(view.queryByRole('button', { name: 'Staff' })).toBeNull();
    expect(view.queryByRole('button', { name: 'Licenses' })).toBeNull();
    expect(view.queryByText('You do not have access to this area.')).toBeNull();
  });

  it('hides GrowFit subscription on a gym workspace', async () => {
    useSessionStore.setState({
      currentTenant: { id: 'gym-1', name: 'North Gym', type: 'Gym', status: 'Active' },
    });
    useWorkspaceStore.setState({
      workspaces: [{ id: 'gym-1', name: 'North Gym', type: 'Gym', status: 'Active', roles: ['Owner'] }],
    });
    const view = await renderWithProviders(<MoreScreen />);
    expect(view.queryByRole('button', { name: 'GrowFit subscription' })).toBeNull();
    expect(view.queryByRole('button', { name: 'Business' })).toBeNull();
    expect(view.queryByRole('button', { name: 'Licenses' })).toBeNull();
    expect(view.queryByText('You do not have access to this area.')).toBeNull();
  });
});