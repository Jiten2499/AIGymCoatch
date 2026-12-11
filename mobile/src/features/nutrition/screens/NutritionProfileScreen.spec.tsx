import { beforeEach, describe, expect, it, jest } from '@jest/globals';
import { fireEvent, waitFor } from '@testing-library/react-native';
import { ApiError } from '../../../services/api/problem';
import { useSessionStore } from '../../../store/sessionStore';
import { renderWithProviders } from '../../../test/render';
import { listFeatureFlags } from '../../licensing/api/licenses.api';
import { calculateNutritionGoals, getNutritionGoals, saveNutritionGoals } from '../api/nutrition.api';
import type { NutritionGoalPace } from '../types';
import { NutritionProfileScreen } from './NutritionProfileScreen';

jest.mock('../api/nutrition.api', () => ({
  getNutritionGoals: jest.fn(),
  calculateNutritionGoals: jest.fn(),
  saveNutritionGoals: jest.fn(),
  getNutritionProfile: jest.fn(),
  saveNutritionProfile: jest.fn(),
  syncNutritionAssessment: jest.fn(),
}));
jest.mock('../../licensing/api/licenses.api', () => ({ listFeatureFlags: jest.fn() }));

const mockNavigate = jest.fn();
const mockGoBack = jest.fn();

jest.mock('@react-navigation/native', () => {
  const actual = jest.requireActual<typeof import('@react-navigation/native')>('@react-navigation/native');
  return {
    ...actual,
    useNavigation: () => ({ navigate: mockNavigate, goBack: mockGoBack, setOptions: jest.fn() }),
    useFocusEffect: () => undefined,
  };
});

const goalsFixture = {
  assessment: {
    assessmentExists: true,
    isCompleted: true,
    ageYears: 28,
    gender: 'Female',
    heightCm: 165,
    weightKg: 70,
    targetWeightKg: 65,
    activityLevel: 'Moderate',
    primaryGoal: 'WeightLoss',
    dietaryPreference: 'Vegetarian' as const,
    mealsPerDay: 3,
    missingFields: [] as string[],
    canCalculateAutomatic: true,
    blocksAggressiveGoals: false,
    safetyFlags: [] as string[],
  },
  profile: {
    id: 'profile-1',
    dailyCalorieTarget: 1850,
    proteinTarget: 112,
    carbTarget: 190,
    fatTarget: 57,
    dietaryPreference: 'Vegetarian' as const,
    mealFrequency: 3,
    waterTargetMl: 2500,
  },
  calculationMode: 'Automatic' as const,
  nutritionGoal: 'LoseFat' as const,
  goalPace: 'Gentle' as const,
  bmr: 1430,
  tdee: 2217,
  calorieAdjustment: -222,
  recommendedCalories: 1995,
  recommendedProteinGrams: 112,
  recommendedCarbGrams: 190,
  recommendedFatGrams: 57,
  recommendedWaterMl: 2500,
  calculationAlgorithmVersion: 'ai-nutrition-goals-v1',
  explanation: null,
  manualOverrideFields: [] as string[],
  calculatedAt: '2026-12-09T00:00:00Z',
  needsRecalculation: false,
  allowedPaces: ['Gentle', 'Moderate'] as NutritionGoalPace[],
};

describe('NutritionProfileScreen goals', () => {
  beforeEach(() => {
    useSessionStore.setState({
      status: 'authenticated',
      accessToken: 'token',
      refreshToken: 'refresh',
      expiresAt: '2099-01-01T00:00:00Z',
      user: { id: 'user-1', email: 'ada@example.com', firstName: 'Ada', lastName: 'Lovelace' },
      currentTenant: { id: 'tenant-a', name: 'Ada Personal', type: 'Personal', status: 'Active' },
    });
    jest.mocked(listFeatureFlags).mockResolvedValue([{ featureCode: 'NUTRITION', enabled: true }]);
    jest.mocked(getNutritionGoals).mockReset();
    jest.mocked(calculateNutritionGoals).mockReset();
    jest.mocked(saveNutritionGoals).mockReset();
    mockNavigate.mockReset();
    mockGoBack.mockReset();
  });

  it('renders assessment summary and goal options', async () => {
    jest.mocked(getNutritionGoals).mockResolvedValue(goalsFixture);
    const view = await renderWithProviders(<NutritionProfileScreen />);
    expect(await view.findByText('Nutrition Goals')).toBeTruthy();
    expect(view.getByText('28')).toBeTruthy();
    expect(view.getByText('Lose Fat')).toBeTruthy();
    expect(view.getByText('Maintain Weight')).toBeTruthy();
    expect(view.getByText('Build Muscle')).toBeTruthy();
  });

  it('navigates to assessment from Edit', async () => {
    jest.mocked(getNutritionGoals).mockResolvedValue(goalsFixture);
    const view = await renderWithProviders(<NutritionProfileScreen />);
    fireEvent.press(await view.findByLabelText('Edit'));
    expect(mockNavigate).toHaveBeenCalledWith('FitnessAssessmentIntro');
  });

  it('saves nutrition goals and returns', async () => {
    jest.mocked(getNutritionGoals).mockResolvedValue(goalsFixture);
    jest.mocked(saveNutritionGoals).mockResolvedValue(goalsFixture);
    const view = await renderWithProviders(<NutritionProfileScreen />);
    fireEvent.press(await view.findByLabelText('Save nutrition goals'));
    await waitFor(() => expect(saveNutritionGoals).toHaveBeenCalled());
    await waitFor(() => expect(mockGoBack).toHaveBeenCalled());
  });

  it('shows offline error when goals fail to load', async () => {
    jest.mocked(getNutritionGoals).mockRejectedValue(new ApiError('Network request failed', 0, null, true));
    const view = await renderWithProviders(<NutritionProfileScreen />);
    expect(await view.findByText('You appear to be offline.', {}, { timeout: 10000 })).toBeTruthy();
  });

  it('gates regenerate behind AI nutrition and keeps manual adjust available', async () => {
    jest.mocked(listFeatureFlags).mockResolvedValue([{ featureCode: 'NUTRITION', enabled: true }, { featureCode: 'AI_NUTRITION', enabled: false }]);
    jest.mocked(getNutritionGoals).mockResolvedValue(goalsFixture);
    const view = await renderWithProviders(<NutritionProfileScreen />);
    expect(await view.findByLabelText('Adjust targets manually')).toBeTruthy();
    fireEvent.press(await view.findByLabelText('Generate AI recommendation'));
    expect(calculateNutritionGoals).not.toHaveBeenCalled();
    expect(await view.findByLabelText('Buy GrowFit plan')).toBeTruthy();
  });

  it('does not show assessment-incomplete error on open, only when generating AI', async () => {
    jest.mocked(listFeatureFlags).mockResolvedValue([{ featureCode: 'NUTRITION', enabled: true }, { featureCode: 'AI_NUTRITION', enabled: true }]);
    jest.mocked(getNutritionGoals).mockResolvedValue({
      ...goalsFixture,
      assessment: {
        ...goalsFixture.assessment,
        activityLevel: null,
        missingFields: ['activityLevel'],
        canCalculateAutomatic: false,
      },
    });
    const view = await renderWithProviders(<NutritionProfileScreen />);
    expect(await view.findByText('Nutrition Goals')).toBeTruthy();
    expect(view.queryByText(/Add these assessment details before generating an AI recommendation/i)).toBeNull();
    fireEvent.press(await view.findByLabelText('Generate AI recommendation'));
    expect(calculateNutritionGoals).not.toHaveBeenCalled();
    expect(await view.findByText(/activity level/i)).toBeTruthy();
    expect(view.getByText(/You can still set targets manually/i)).toBeTruthy();
  });
});
