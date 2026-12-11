import { beforeEach, describe, expect, it, jest } from '@jest/globals';
import { fireEvent } from '@testing-library/react-native';
import { ApiError } from '../../../services/api/problem';
import { useSessionStore } from '../../../store/sessionStore';
import { renderWithProviders } from '../../../test/render';
import { listFeatureFlags } from '../../licensing/api/licenses.api';
import { getNutritionDashboard } from '../api/nutrition.api';
import { NutritionScreen } from './NutritionScreen';

jest.mock('../api/nutrition.api', () => ({ getNutritionDashboard: jest.fn() }));
jest.mock('../../licensing/api/licenses.api', () => ({ listFeatureFlags: jest.fn() }));
jest.mock('../../notifications/api/queries', () => ({
  useNotificationSummary: () => ({ data: { unreadCount: 0 } }),
}));
const mockNavigate = jest.fn();
jest.mock('@react-navigation/native', () => {
  const actual = jest.requireActual<typeof import('@react-navigation/native')>('@react-navigation/native');
  return {
    ...actual,
    useNavigation: () => ({ navigate: mockNavigate, dispatch: jest.fn() }),
  };
});

const emptyDashboard = {
  date: '2026-10-03',
  summary: {
    date: '2026-10-03',
    calories: 0,
    protein: 0,
    carbohydrates: 0,
    fat: 0,
    calorieTarget: 2000,
    proteinTarget: 120,
    carbTarget: 180,
    fatTarget: 50,
    caloriesRemaining: 2000,
    caloriesExceeded: 0,
    proteinRemaining: 120,
    carbRemaining: 180,
    fatRemaining: 50,
    progressPercent: 0,
  },
  water: { consumedMl: 0, targetMl: 3000, remainingMl: 3000, entries: [] },
  meals: [],
  habits: [],
  insights: [],
  activePlan: null,
};

function signIn() {
  useSessionStore.setState({
    status: 'authenticated', accessToken: 'token', refreshToken: 'refresh', expiresAt: '2099-01-01T00:00:00Z',
    user: { id: 'user-1', email: 'ada@example.com', firstName: 'Ada', lastName: 'Lovelace' },
    currentTenant: { id: 'tenant-a', name: 'Ada Personal', type: 'Personal', status: 'Active' },
  });
}

describe('NutritionScreen', () => {
  beforeEach(() => {
    signIn();
    jest.mocked(listFeatureFlags).mockResolvedValue([{ featureCode: 'NUTRITION', enabled: true }, { featureCode: 'AI_NUTRITION', enabled: true }]);
    jest.mocked(getNutritionDashboard).mockResolvedValue(emptyDashboard);
    mockNavigate.mockClear();
  });

  it('shows an empty day without invented meals', async () => {
    const view = await renderWithProviders(<NutritionScreen />);
    expect(await view.findByText('No meals logged for this day.')).toBeTruthy();
    expect(view.getByText('Fuel your goals with the right nutrition.')).toBeTruthy();
  });

  it('opens nutrition goals from the date-nav CTA even when AI nutrition is disabled', async () => {
    jest.mocked(listFeatureFlags).mockResolvedValue([{ featureCode: 'NUTRITION', enabled: true }, { featureCode: 'AI_NUTRITION', enabled: false }]);
    const view = await renderWithProviders(<NutritionScreen />);
    await fireEvent.press(await view.findByLabelText('Set nutrition goals'));
    expect(mockNavigate).toHaveBeenCalledWith('NutritionProfile');
  });

  it('shows the server summary and opens logging', async () => {
    jest.mocked(getNutritionDashboard).mockResolvedValue({
      ...emptyDashboard,
      summary: {
        ...emptyDashboard.summary,
        calories: 500,
        calorieTarget: 2000,
        protein: 30,
        proteinTarget: 120,
        carbohydrates: 40,
        carbTarget: 180,
        fat: 10,
        fatTarget: 50,
        caloriesRemaining: 1500,
        proteinRemaining: 90,
        carbRemaining: 140,
        fatRemaining: 40,
        progressPercent: 25,
      },
      meals: [{
        mealType: 'Breakfast',
        loggedCalories: 300,
        plannedCalories: null,
        loggedItemCount: 1,
        hasPlan: false,
        logs: [{ id: 'log-1', logDate: '2026-10-03', mealType: 'Breakfast', foodName: 'Oats', quantity: 1, unit: 'bowl', calories: 300, protein: 10, carbohydrates: 40, fat: 6, source: 'QuickAdd', notes: null }],
      }],
      insights: [{ code: 'protein-remaining', message: 'You have 90 g of protein remaining.' }],
    });
    const view = await renderWithProviders(<NutritionScreen />);
    expect(await view.findByText('Oats')).toBeTruthy();
    expect(await view.findByText(/protein remaining/i)).toBeTruthy();
    await fireEvent.press(view.getByLabelText('Log Food'));
    expect(mockNavigate).toHaveBeenCalledWith('LogMeal', { date: expect.any(String) });

    mockNavigate.mockClear();
    await fireEvent.press(view.getByLabelText('Breakfast, completed'));
    await fireEvent.press(view.getByLabelText('Oats, 300 kcal'));
    expect(mockNavigate).toHaveBeenCalledWith('LogMeal', expect.objectContaining({
      mealType: 'Breakfast',
      logId: 'log-1',
      foodName: 'Oats',
      calories: 300,
      quantity: 1,
      unit: 'bowl',
    }));
  });

  it('shows an error and retry', async () => {
    jest.mocked(getNutritionDashboard).mockRejectedValue(new ApiError('Network request failed', 0, null, true));
    const view = await renderWithProviders(<NutritionScreen />);
    expect(await view.findByText('You appear to be offline.')).toBeTruthy();
    expect(view.getByRole('button', { name: 'Try again' })).toBeTruthy();
  });

  it('blocks the screen when nutrition is disabled', async () => {
    jest.mocked(listFeatureFlags).mockResolvedValue([{ featureCode: 'NUTRITION', enabled: false }]);
    const view = await renderWithProviders(<NutritionScreen />);
    expect(await view.findByText('This feature is not enabled for the current workspace.')).toBeTruthy();
  });
});
