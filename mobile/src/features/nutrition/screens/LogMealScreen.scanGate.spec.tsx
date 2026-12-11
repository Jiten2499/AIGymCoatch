import { beforeEach, describe, expect, it, jest } from '@jest/globals';
import { fireEvent } from '@testing-library/react-native';
import { useSessionStore } from '../../../store/sessionStore';
import { renderWithProviders } from '../../../test/render';
import { listFeatureFlags } from '../../licensing/api/licenses.api';
import { LogMealScreen } from './LogMealScreen';

jest.mock('../api/nutrition.api', () => ({ createNutritionLog: jest.fn(), updateNutritionLog: jest.fn() }));
jest.mock('../../licensing/api/licenses.api', () => ({ listFeatureFlags: jest.fn() }));

const mockNavigate = jest.fn();

jest.mock('@react-navigation/native', () => {
  const actual = jest.requireActual<typeof import('@react-navigation/native')>('@react-navigation/native');
  return {
    ...actual,
    useNavigation: () => ({ navigate: mockNavigate, goBack: jest.fn(), setOptions: jest.fn() }),
    useRoute: () => ({ params: undefined }),
  };
});

describe('LogMealScreen AI food scan gate', () => {
  beforeEach(() => {
    useSessionStore.setState({
      status: 'authenticated',
      accessToken: 'token',
      refreshToken: 'refresh',
      expiresAt: '2099-01-01T00:00:00Z',
      user: { id: 'user-1', email: 'ada@example.com', firstName: 'Ada', lastName: 'Lovelace' },
      currentTenant: { id: 'tenant-a', name: 'Ada Personal', type: 'Personal', status: 'Active' },
    });
    jest.mocked(listFeatureFlags).mockReset();
    jest.mocked(listFeatureFlags).mockResolvedValue([{ featureCode: 'NUTRITION', enabled: true }]);
    mockNavigate.mockReset();
  });

  it('opens GrowFit upgrade dialog when AI nutrition is disabled', async () => {
    const view = await renderWithProviders(<LogMealScreen />);
    fireEvent.press(await view.findByLabelText('AI Food Scan'));

    expect(await view.findByText(/part of GrowFit subscription/i)).toBeTruthy();
    expect(mockNavigate).not.toHaveBeenCalled();

    fireEvent.press(view.getByLabelText('Buy GrowFit plan'));
    expect(mockNavigate).toHaveBeenCalledWith('PersonalPlans');
  });
});
