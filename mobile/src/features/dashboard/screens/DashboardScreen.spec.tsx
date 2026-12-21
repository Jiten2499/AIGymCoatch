import { describe, expect, it, jest, beforeEach } from '@jest/globals';
import { waitFor } from '@testing-library/react-native';
import { ApiError } from '../../../services/api/problem';
import { useSessionStore } from '../../../store/sessionStore';
import { renderWithProviders } from '../../../test/render';
import { getFitnessAssessmentCompletion } from '../../assessment/api/assessment.api';
import { getDashboard, getProfile, getProgram, listPrograms } from '../../fitness/api/fitness.api';
import { listFeatureFlags } from '../../licensing/api/licenses.api';
import type { MemberDashboard, WorkoutProgram } from '../../fitness/types';
import { DashboardScreen } from './DashboardScreen';

jest.mock('../../assessment/api/assessment.api', () => {
  const actual = jest.requireActual<typeof import('../../assessment/api/assessment.api')>('../../assessment/api/assessment.api');
  return { ...actual, getFitnessAssessmentCompletion: jest.fn() };
});
jest.mock('../../profile/photo', () => ({ useMyProfilePhoto: () => ({ data: null }) }));
jest.mock('../../profile/workspaceProfile.api', () => ({
  workspaceProfileKey: (tenantId: string) => ['workspace-profile', tenantId],
  getWorkspaceProfile: jest.fn(async () => ({
    firstName: 'Ada', lastName: 'Lovelace', email: 'ada@example.com', phone: null, dateOfBirth: null, gender: null,
    address: null, city: null, state: null, postalCode: null, country: null, fitnessGoal: null,
  })),
}));
jest.mock('../../members/myPhoto', () => ({ useMyMemberPhoto: () => null }));
jest.mock('../../licensing/api/licenses.api', () => ({ listFeatureFlags: jest.fn() }));
jest.mock('../../fitness/api/fitness.api', () => ({
  getDashboard: jest.fn(),
  getProfile: jest.fn(),
  getProgram: jest.fn(),
  listPrograms: jest.fn(),
  listSessions: jest.fn(async () => ({ items: [], page: 1, pageSize: 20, totalCount: 0 })),
}));

jest.mock('@react-navigation/native', () => {
  const actual = jest.requireActual<typeof import('@react-navigation/native')>('@react-navigation/native');
  return { ...actual, useNavigation: () => ({ navigate: jest.fn() }) };
});

function signIn(tenantId: string) {
  useSessionStore.setState({
    status: 'authenticated',
    accessToken: 'token',
    refreshToken: 'refresh',
    expiresAt: '2099-01-01T00:00:00Z',
    user: { id: 'user-1', email: 'ada@example.com', firstName: 'Ada', lastName: 'Lovelace' },
    currentTenant: { id: tenantId, name: 'Ada Personal', type: 'Personal', status: 'Active' },
  });
}

describe('DashboardScreen', () => {
  beforeEach(() => {
    signIn('tenant-a');
    jest.mocked(getProfile).mockRejectedValue(new ApiError('missing', 404, null));
    jest.mocked(getFitnessAssessmentCompletion).mockResolvedValue({
      exists: false,
      isCompleted: false,
      currentStep: 0,
      completionPercentage: 0,
    });
    jest.mocked(listPrograms).mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0 });
    jest.mocked(listFeatureFlags).mockResolvedValue([{ featureCode: 'MUSCLE_WORKOUT', enabled: true }]);
    jest.mocked(getProgram).mockReset();
  });

  it('loads full program days for the current program progress', async () => {
    const summary: WorkoutProgram = {
      id: 'program-1',
      name: '10-Day Weight Loss & Muscle Gain',
      description: null,
      goalType: 'FatLoss',
      difficulty: 'Beginner',
      durationWeeks: 2,
      frequencyPerWeek: 5,
      status: 'Active',
      isOwnedByUser: true,
      days: [],
    };
    const detail: WorkoutProgram = {
      ...summary,
      days: Array.from({ length: 10 }, (_, index) => ({
        id: `day-${index + 1}`,
        dayNumber: index + 1,
        name: `Day ${index + 1}`,
        description: null,
        restDay: index % 3 === 2,
        exercises: [],
      })),
    };
    jest.mocked(getProfile).mockResolvedValue({
      id: 'profile-1',
      unitSystem: 'Metric',
      height: 170,
      weight: 70,
      fitnessLevel: 'Beginner',
      primaryGoal: 'FatLoss',
      activityLevel: 'Moderate',
      trainingExperience: null,
      preferredWorkoutDays: 5,
      preferredWorkoutDuration: 45,
      preferredTrainingLocation: null,
    });
    jest.mocked(getFitnessAssessmentCompletion).mockResolvedValue({
      exists: true,
      isCompleted: true,
      currentStep: 8,
      completionPercentage: 100,
    });
    jest.mocked(listPrograms).mockResolvedValue({ items: [summary], page: 1, pageSize: 20, totalCount: 1 });
    jest.mocked(getProgram).mockResolvedValue(detail);
    jest.mocked(getDashboard).mockResolvedValue({
      currentGoal: null,
      latestMeasurement: null,
      weeklyWorkouts: 0,
      monthlyWorkouts: 0,
      streakDays: 0,
      recentWorkouts: [],
      nutritionToday: { date: '2026-10-02', calories: 0, protein: 0, carbohydrates: 0, fat: 0, calorieTarget: 0, proteinTarget: 0, carbTarget: 0, fatTarget: 0 },
      activeChallenge: null,
      membershipStatus: null,
    });

    const view = await renderWithProviders(<DashboardScreen />);
    expect(await view.findByText('10-Day Weight Loss & Muscle Gain', {}, { timeout: 10000 })).toBeTruthy();
    expect(await view.findByText('Day 0 of 10', {}, { timeout: 10000 })).toBeTruthy();
    expect(view.getByText('0%')).toBeTruthy();
    expect(view.getByText('Quick access')).toBeTruthy();
  });

  it('shows the personal greeting, an empty profile prompt, and no invented workout', async () => {
    jest.mocked(getDashboard).mockResolvedValue({
      currentGoal: null,
      latestMeasurement: null,
      weeklyWorkouts: 0,
      monthlyWorkouts: 0,
      streakDays: 0,
      recentWorkouts: [],
      nutritionToday: { date: '2026-10-02', calories: 0, protein: 0, carbohydrates: 0, fat: 0, calorieTarget: 0, proteinTarget: 0, carbTarget: 0, fatTarget: 0 },
      activeChallenge: null,
      membershipStatus: null,
    });
    const view = await renderWithProviders(<DashboardScreen />);

    expect(await view.findByText('Hello, Ada')).toBeTruthy();
    expect(view.getByText('Complete your fitness profile to get personalized recommendations.')).toBeTruthy();
    expect(view.getByText('You do not have a workout plan yet.')).toBeTruthy();
  });

  it('replaces the previous workspace goal after a switch', async () => {
    const fatLoss = {
      currentGoal: { id: 'g1', goalType: 'FatLoss' as const, targetValue: null, currentValue: null, startDate: '2026-10-02', targetDate: null, status: 'Active' as const },
      latestMeasurement: null,
      weeklyWorkouts: 2,
      monthlyWorkouts: 4,
      streakDays: 2,
      recentWorkouts: [],
      nutritionToday: { date: '2026-10-02', calories: 0, protein: 0, carbohydrates: 0, fat: 0, calorieTarget: 0, proteinTarget: 0, carbTarget: 0, fatTarget: 0 },
      activeChallenge: null,
      membershipStatus: null,
    };
    const strength: MemberDashboard = { ...fatLoss, currentGoal: { ...fatLoss.currentGoal, id: 'g2', goalType: 'Strength' }, weeklyWorkouts: 1, monthlyWorkouts: 1, streakDays: 1 };
    let active: MemberDashboard = fatLoss;
    jest.mocked(getDashboard).mockImplementation(async () => active);
    const view = await renderWithProviders(<DashboardScreen />);
    expect(await view.findByText('Fat loss')).toBeTruthy();

    active = strength;
    signIn('tenant-b');

    await waitFor(() => expect(view.getByText('Strength')).toBeTruthy());
    expect(view.queryByText('Fat loss')).toBeNull();
  });

  it('shows the active challenge returned by the dashboard', async () => {
    jest.mocked(getDashboard).mockResolvedValue({
      currentGoal: null, latestMeasurement: null, weeklyWorkouts: 1, monthlyWorkouts: 1, streakDays: 1, recentWorkouts: [],
      nutritionToday: { date: '2026-10-03', calories: 0, protein: 0, carbohydrates: 0, fat: 0, calorieTarget: 0, proteinTarget: 0, carbTarget: 0, fatTarget: 0 },
      activeChallenge: { id: 'challenge-1', name: 'October steps', currentValue: 4, targetValue: 20 },
      membershipStatus: null,
    });
    const view = await renderWithProviders(<DashboardScreen />);
    expect(await view.findByText('October steps', {}, { timeout: 10000 })).toBeTruthy();
    expect(view.getByText('4 of 20')).toBeTruthy();
  });

  it('shows an offline error with retry', async () => {
    jest.mocked(getDashboard).mockRejectedValue(new ApiError('Network request failed', 0, null, true));
    const view = await renderWithProviders(<DashboardScreen />);

    expect(await view.findByText('You appear to be offline.')).toBeTruthy();
    expect(view.getByRole('button', { name: 'Try again' })).toBeTruthy();
  });
});
