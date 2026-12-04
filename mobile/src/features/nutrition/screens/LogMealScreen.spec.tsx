import { beforeEach, describe, expect, it, jest } from '@jest/globals';
import { fireEvent, waitFor } from '@testing-library/react-native';
import { ApiError } from '../../../services/api/problem';
import { useSessionStore } from '../../../store/sessionStore';
import { renderWithProviders } from '../../../test/render';
import { listFeatureFlags } from '../../licensing/api/licenses.api';
import { createNutritionLog } from '../api/nutrition.api';
import type { NutritionLog } from '../types';
import { LogMealScreen } from './LogMealScreen';

jest.mock('../api/nutrition.api', () => ({ createNutritionLog: jest.fn(), updateNutritionLog: jest.fn() }));
jest.mock('../../licensing/api/licenses.api', () => ({ listFeatureFlags: jest.fn() }));
jest.mock('@react-navigation/native', () => {
  const actual = jest.requireActual<typeof import('@react-navigation/native')>('@react-navigation/native');
  return {
    ...actual,
    useNavigation: () => ({ navigate: jest.fn(), goBack: jest.fn(), setOptions: jest.fn() }),
    useRoute: () => ({ params: undefined }),
  };
});

const saved: NutritionLog = {
  id: 'log-1',
  logDate: '2026-10-03',
  mealType: 'Breakfast',
  foodName: 'Rice',
  quantity: 1,
  unit: 'plate',
  calories: 250,
  protein: 5,
  carbohydrates: 45,
  fat: 2,
  source: 'QuickAdd',
  notes: null,
};

function fillMacros(view: Awaited<ReturnType<typeof renderWithProviders>>, food: string) {
  fireEvent.changeText(view.getByLabelText('Food'), food);
  fireEvent.changeText(view.getByLabelText('Unit'), 'plate');
  fireEvent.changeText(view.getByLabelText('Calories'), food === 'Rice' ? '250' : '0');
  fireEvent.changeText(view.getByLabelText('Protein'), food === 'Rice' ? '5' : '0');
  fireEvent.changeText(view.getByLabelText('Carbohydrates'), food === 'Rice' ? '45' : '0');
  fireEvent.changeText(view.getByLabelText('Fat'), food === 'Rice' ? '2' : '0');
}

describe('LogMealScreen', () => {
  beforeEach(() => {
    useSessionStore.setState({
      status: 'authenticated', accessToken: 'token', refreshToken: 'refresh', expiresAt: '2099-01-01T00:00:00Z',
      user: { id: 'user-1', email: 'ada@example.com', firstName: 'Ada', lastName: 'Lovelace' },
      currentTenant: { id: 'tenant-a', name: 'Ada Personal', type: 'Personal', status: 'Active' },
    });
    jest.mocked(listFeatureFlags).mockResolvedValue([{ featureCode: 'NUTRITION', enabled: true }]);
    jest.mocked(createNutritionLog).mockReset();
  });

  it('validates, saves once, and surfaces server errors', async () => {
    const view = await renderWithProviders(<LogMealScreen />);
    expect(await view.findByText('Find food, log it, and track your nutrition.')).toBeTruthy();

    fireEvent.press(view.getByLabelText('Save and Log Food'));
    expect(await view.findByText('Enter a food name')).toBeTruthy();
    expect(createNutritionLog).not.toHaveBeenCalled();

    let resolveSave: (value: typeof saved) => void = () => undefined;
    jest.mocked(createNutritionLog).mockImplementationOnce(() => new Promise((resolve) => { resolveSave = resolve; }));
    fillMacros(view, 'Rice');
    fireEvent.press(view.getByLabelText('Save and Log Food'));
    await waitFor(() => expect(createNutritionLog).toHaveBeenCalledWith(expect.objectContaining({
      foodName: 'Rice',
      mealType: 'Breakfast',
      calories: 250,
      source: 'QuickAdd',
    })));
    fireEvent.press(view.getByLabelText('Save and Log Food'));
    expect(createNutritionLog).toHaveBeenCalledTimes(1);
    resolveSave(saved);
    expect(await view.findByText('Saved')).toBeTruthy();

    jest.mocked(createNutritionLog).mockRejectedValueOnce(new ApiError('Network request failed', 0, null, true));
    fillMacros(view, 'Oats');
    fireEvent.press(view.getByLabelText('Save and Log Food'));
    expect(await view.findByText('You appear to be offline.')).toBeTruthy();
  });
});
