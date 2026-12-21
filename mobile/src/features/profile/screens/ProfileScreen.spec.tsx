import { beforeEach, describe, expect, it, jest } from '@jest/globals';
import { useSessionStore } from '../../../store/sessionStore';
import { useWorkspaceStore } from '../../../store/workspaceStore';
import { renderWithProviders } from '../../../test/render';
import { ProfileScreen } from './ProfileScreen';

jest.mock('../../../services/auth/session', () => ({ endSession: jest.fn(async () => undefined) }));
jest.mock('../photo', () => ({
  useMyProfilePhoto: () => ({ data: null }),
  useUploadProfilePhoto: () => ({ mutateAsync: jest.fn(), isPending: false }),
  useRemoveProfilePhoto: () => ({ mutateAsync: jest.fn(), isPending: false }),
  pickProfilePhoto: jest.fn(),
}));
jest.mock('../workspaceProfile.api', () => ({
  workspaceProfileKey: (tenantId: string) => ['workspace-profile', tenantId],
  getWorkspaceProfile: jest.fn(async () => ({
    firstName: 'Ada', lastName: 'Lovelace', email: 'ada@example.com', phone: null, dateOfBirth: null, gender: null,
    address: null, city: null, state: null, postalCode: null, country: null, fitnessGoal: null,
  })),
}));

describe('ProfileScreen', () => {
  beforeEach(() => {
    useSessionStore.setState({
      status: 'authenticated', accessToken: 'token', refreshToken: 'refresh', expiresAt: '2099-01-01T00:00:00Z',
      user: { id: 'user-1', email: 'ada@example.com', firstName: 'Ada', lastName: 'Lovelace' },
      currentTenant: { id: 'tenant-a', name: 'Ada Personal', type: 'Personal', status: 'Active' },
    });
    useWorkspaceStore.setState({
      workspaces: [
        { id: 'tenant-a', name: 'Ada Personal', type: 'Personal', status: 'Active', roles: ['PersonalOwner'] },
        { id: 'gym-b', name: 'North Gym', type: 'Gym', status: 'Active', roles: ['Trainer'] },
      ],
    });
  });

  it('shows the signed-in person and current workspace', async () => {
    const view = await renderWithProviders(<ProfileScreen />);
    expect(view.getByText('Ada Lovelace')).toBeTruthy();
    expect(view.getByText('AL')).toBeTruthy();
    expect(view.getByText('ada@example.com')).toBeTruthy();
    expect(view.getByText('Ada Personal')).toBeTruthy();
  });

  it('keeps the session token off the profile and leaves sign-out on More', async () => {
    const view = await renderWithProviders(<ProfileScreen />);
    expect(view.queryByText('token')).toBeNull();
    expect(view.queryByRole('button', { name: 'Log out' })).toBeNull();
    expect(view.queryByRole('button', { name: 'Switch workspace' })).toBeNull();
  });
});