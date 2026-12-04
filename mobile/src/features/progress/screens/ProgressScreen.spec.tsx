import { beforeEach, describe, expect, it, jest } from '@jest/globals';
import { useSessionStore } from '../../../store/sessionStore';
import { renderWithProviders } from '../../../test/render';
import { getDashboard, getProfile, listMeasurements, listPrograms, listRecords, listSessions } from '../../fitness/api/fitness.api';
import { listFeatureFlags } from '../../licensing/api/licenses.api';
import { ProgressScreen } from './ProgressScreen';

jest.mock('../../licensing/api/licenses.api', () => ({ listFeatureFlags: jest.fn() }));

jest.mock('@react-navigation/native', () => {
  const actual = jest.requireActual<typeof import('@react-navigation/native')>('@react-navigation/native');
  return { ...actual, useNavigation: () => ({ navigate: jest.fn() }) };
});

jest.mock('../../fitness/api/fitness.api', () => ({
  getDashboard: jest.fn(),
  getProfile: jest.fn(),
  listMeasurements: jest.fn(),
  listRecords: jest.fn(),
  listPrograms: jest.fn(),
  listSessions: jest.fn(),
}));

const emptyDashboard = {
  currentGoal: null,
  latestMeasurement: null,
  weeklyWorkouts: 0,
  monthlyWorkouts: 0,
  streakDays: 0,
  recentWorkouts: [],
  nutritionToday: { date: '2026-10-02', calories: 0, protein: 0, carbohydrates: 0, fat: 0, calorieTarget: 0, proteinTarget: 0, carbTarget: 0, fatTarget: 0 },
  activeChallenge: null,
  membershipStatus: null,
};

describe('ProgressScreen', () => {
  beforeEach(() => {
    useSessionStore.setState({
      status: 'authenticated', accessToken: 'token', refreshToken: 'refresh', expiresAt: '2099-01-01T00:00:00Z',
      user: { id: 'user-1', email: 'ada@example.com', firstName: 'Ada', lastName: 'Lovelace' },
      currentTenant: { id: 'tenant-a', name: 'Ada Personal', type: 'Personal', status: 'Active' },
    });
    jest.mocked(listFeatureFlags).mockResolvedValue([{ featureCode: 'AI_COACH', enabled: false }]);
    jest.mocked(getProfile).mockResolvedValue({
      id: 'profile-1',
      unitSystem: 'Metric',
      height: 170,
      weight: 70,
      fitnessLevel: 'Beginner',
      primaryGoal: 'GeneralFitness',
      activityLevel: 'Moderate',
      trainingExperience: null,
      preferredWorkoutDays: 3,
      preferredWorkoutDuration: 45,
      preferredTrainingLocation: null,
    });
    jest.mocked(listPrograms).mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0 });
    jest.mocked(listSessions).mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0 });
  });

  it('shows a simple progress shell for a new member', async () => {
    jest.mocked(getDashboard).mockResolvedValue(emptyDashboard);
    jest.mocked(listMeasurements).mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0 });
    jest.mocked(listRecords).mockResolvedValue([]);
    const view = await renderWithProviders(<ProgressScreen />);
    expect(await view.findByText('Progress')).toBeTruthy();
    expect(view.getByText('Overview')).toBeTruthy();
    expect(view.getByText('Choose a workout program to track your training journey.')).toBeTruthy();
  });

  it('shows a clear weight summary when weigh-ins exist', async () => {
    jest.mocked(getDashboard).mockResolvedValue({ ...emptyDashboard, weeklyWorkouts: 2, monthlyWorkouts: 2, streakDays: 2 });
    jest.mocked(listMeasurements).mockResolvedValue({
      items: [
        { id: 'm2', unitSystem: 'Metric', measurementDate: '2026-10-02', weight: 69, bodyFatPercentage: null, chest: null, waist: null, hip: null, arm: null, thigh: null, notes: null },
        { id: 'm1', unitSystem: 'Metric', measurementDate: '2026-09-02', weight: 71, bodyFatPercentage: null, chest: null, waist: null, hip: null, arm: null, thigh: null, notes: null },
      ],
      page: 1, pageSize: 20, totalCount: 2,
    });
    jest.mocked(listRecords).mockResolvedValue([]);
    jest.mocked(listSessions).mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0 });
    const view = await renderWithProviders(<ProgressScreen />);
    expect(await view.findByText('69 kg')).toBeTruthy();
    expect(view.getByText('Consistency')).toBeTruthy();
  });
});
