import { beforeEach, describe, expect, it, jest } from '@jest/globals';
import { fireEvent } from '@testing-library/react-native';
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
jest.mock('../licensing/api/featureQuery', () => ({
  useWorkspaceFeatures: () => ({ data: { AI_COACH: false } }),
}));
jest.mock('../approvals/api/approvals.api', () => ({
  getApprovalCount: jest.fn(async () => ({ pendingCount: 0 })),
}));

describe('MoreScreen AI coach gate', () => {
  beforeEach(() => {
    mockNavigate.mockClear();
    useSessionStore.setState({
      status: 'authenticated', accessToken: 'token', refreshToken: 'refresh', expiresAt: '2099-01-01T00:00:00Z',
      user: { id: 'user-1', email: 'ada@example.com', firstName: 'Ada', lastName: 'Lovelace' },
      currentTenant: { id: 'tenant-a', name: 'Ada Personal', type: 'Personal', status: 'Active' },
    });
    useWorkspaceStore.setState({ workspaces: [{ id: 'tenant-a', name: 'Ada Personal', type: 'Personal', status: 'Active', roles: ['PersonalOwner'] }] });
  });

  it('shows a subscription dialog instead of opening the AI coach without a plan', async () => {
    const view = await renderWithProviders(<MoreScreen />);
    fireEvent.press(view.getByRole('button', { name: 'AI coach' }));
    expect(mockNavigate).not.toHaveBeenCalled();
    fireEvent.press(await view.findByText('Buy GrowFit plan'));
    expect(mockNavigate).toHaveBeenCalledWith('PersonalPlans');
  });
});
