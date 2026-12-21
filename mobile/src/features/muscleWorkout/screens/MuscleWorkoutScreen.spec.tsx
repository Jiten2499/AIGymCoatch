import { beforeEach, describe, expect, it, jest } from '@jest/globals';
import { fireEvent, waitFor } from '@testing-library/react-native';
import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import type { AppStackParamList } from '../../../app/navigation/types';
import { ApiError } from '../../../services/api/problem';
import { useSessionStore } from '../../../store/sessionStore';
import { renderWithProviders } from '../../../test/render';
import { getFitnessAssessment } from '../../assessment/api/assessment.api';
import { createProgram, getProfile, startProgram } from '../../fitness/api/fitness.api';
import { listFeatureFlags } from '../../licensing/api/licenses.api';
import { generateMuscleWorkout, matchMuscleExercises } from '../api/muscleWorkout.api';
import { anatomyRegions } from '../muscleRegions';
import { MuscleWorkoutScreen } from './MuscleWorkoutScreen';

jest.mock('@react-navigation/native', () => {
  const actual = jest.requireActual<typeof import('@react-navigation/native')>('@react-navigation/native');
  return { ...actual, useNavigation: () => ({ navigate: jest.fn() }) };
});
jest.mock('../../fitness/api/fitness.api', () => ({ getProfile: jest.fn(), createProgram: jest.fn(), startProgram: jest.fn() }));
jest.mock('../../assessment/api/assessment.api', () => ({
  ...jest.requireActual<typeof import('../../assessment/api/assessment.api')>('../../assessment/api/assessment.api'),
  getFitnessAssessment: jest.fn(),
}));
jest.mock('../../profile/workspaceProfile.api', () => ({
  workspaceProfileKey: (tenantId: string) => ['workspace-profile', tenantId],
  getWorkspaceProfile: jest.fn(async () => ({
    firstName: 'Ada', lastName: 'Lovelace', email: 'ada@example.com', phone: null, dateOfBirth: null, gender: null,
    address: null, city: null, state: null, postalCode: null, country: null, fitnessGoal: null,
  })),
}));
jest.mock('../../licensing/api/licenses.api', () => ({ listFeatureFlags: jest.fn() }));
jest.mock('../api/muscleWorkout.api', () => ({ matchMuscleExercises: jest.fn(), generateMuscleWorkout: jest.fn() }));

const navigate = jest.fn();
const navigation = { navigate } as unknown as NativeStackScreenProps<AppStackParamList, 'MuscleWorkout'>['navigation'];
const route = { key: 'muscle', name: 'MuscleWorkout' } as NativeStackScreenProps<AppStackParamList, 'MuscleWorkout'>['route'];

const profile = {
  id: 'profile-1', unitSystem: 'Metric', height: 170, weight: 70, fitnessLevel: 'Intermediate', primaryGoal: 'MuscleGain',
  activityLevel: 'Moderate', trainingExperience: null, preferredWorkoutDays: 3, preferredWorkoutDuration: 45, preferredTrainingLocation: 'Gym',
};

describe('MuscleWorkoutScreen', () => {
  beforeEach(() => {
    jest.clearAllMocks();
    useSessionStore.setState({
      status: 'authenticated', accessToken: 'token', refreshToken: 'refresh', expiresAt: '2099-01-01T00:00:00Z',
      user: { id: 'user-1', email: 'ada@example.com', firstName: 'Ada', lastName: 'Lovelace' },
      currentTenant: { id: 'tenant-a', name: 'Ada Personal', type: 'Personal', status: 'Active' },
    });
    jest.mocked(listFeatureFlags).mockResolvedValue([
      { featureCode: 'MUSCLE_WORKOUT', enabled: true },
      { featureCode: 'AI_MUSCLE_WORKOUT', enabled: true },
      { featureCode: 'WORKOUT_PLANS', enabled: true },
    ]);
    jest.mocked(getProfile).mockResolvedValue(profile as never);
    jest.mocked(getFitnessAssessment).mockResolvedValue({ gender: 'Male' } as never);
    jest.mocked(matchMuscleExercises).mockResolvedValue({
      equipment: ['Barbell', 'Bodyweight'],
      primary: [{ exerciseId: 'exercise-1', name: 'Barbell Bench Press', muscleGroup: 'Chest', equipment: 'Barbell', difficulty: 'Intermediate', primaryMatch: true, matchedMuscles: ['chest'] }],
      secondary: [],
      unsupportedMuscles: [],
    });
  });

  it('renders front and back muscle paths and keeps a selection when the view changes', async () => {
    const view = await renderWithProviders(<MuscleWorkoutScreen navigation={navigation} route={route} />);
    expect(await view.findByText('Select Muscle Group')).toBeTruthy();
    expect(view.getByRole('button', { name: 'Generate Workout' }).props.accessibilityState).toEqual(expect.objectContaining({ disabled: true }));
    expect(view.queryByRole('button', { name: 'Male' })).toBeNull();
    expect(view.queryByRole('button', { name: 'Female' })).toBeNull();
    const chest = await view.findByTestId('muscle-chest-left');
    expect(chest.props.d).toBe(anatomyRegions('male', 'front').find((region) => region.testId === 'muscle-chest-left')?.d);
    expect(view.queryByText('Quick Select')).toBeNull();
    fireEvent.press(view.getByTestId('anatomy-label-chest'));
    expect((await view.findByTestId('anatomy-label-chest')).props.accessibilityLabel).toBe('Chest, selected');
    expect(view.getByRole('button', { name: 'Generate Workout' }).props.accessibilityState).toEqual(expect.objectContaining({ disabled: false }));
    fireEvent.press(view.getByRole('button', { name: 'Back View' }));
    expect(await view.findByTestId('muscle-lats-left')).toBeTruthy();
    expect(view.queryByTestId('muscle-chest-left')).toBeNull();
    expect(view.getByRole('button', { name: 'Generate Workout' }).props.accessibilityState).toEqual(expect.objectContaining({ disabled: false }));
  });

  it('hides generation when the muscle AI flag is off', async () => {
    useSessionStore.setState({
      currentTenant: { id: 'tenant-a', name: 'Ada Gym', type: 'Business', status: 'Active' },
    });
    jest.mocked(listFeatureFlags).mockResolvedValue([
      { featureCode: 'MUSCLE_WORKOUT', enabled: true },
      { featureCode: 'AI_MUSCLE_WORKOUT', enabled: false },
    ]);
    const view = await renderWithProviders(<MuscleWorkoutScreen navigation={navigation} route={route} />);
    expect(await view.findByText('Select Muscle Group')).toBeTruthy();
    expect(view.queryByRole('button', { name: 'Generate Workout' })).toBeNull();
  });

  it('shows the female figure when the profile gender is female', async () => {
    jest.mocked(getFitnessAssessment).mockResolvedValue({ gender: 'Female' } as never);
    const view = await renderWithProviders(<MuscleWorkoutScreen navigation={navigation} route={route} />);
    const chest = await view.findByTestId('muscle-chest-left');
    expect(chest.props.d).toBe(anatomyRegions('female', 'front').find((region) => region.testId === 'muscle-chest-left')?.d);
    expect(view.queryByRole('button', { name: 'Male' })).toBeNull();
  });

  it('selects several muscles from the map and removes one', async () => {
    const view = await renderWithProviders(<MuscleWorkoutScreen navigation={navigation} route={route} />);
    expect(await view.findByText('Select Muscle Group')).toBeTruthy();
    fireEvent.press(await view.findByTestId('anatomy-label-chest'));
    expect((await view.findByTestId('anatomy-label-chest')).props.accessibilityLabel).toBe('Chest, selected');
    fireEvent.press(view.getByTestId('anatomy-label-shoulders'));
    await waitFor(() => expect(view.getByTestId('anatomy-label-shoulders').props.accessibilityLabel).toBe('Shoulders, selected'));
    fireEvent.press(view.getByTestId('anatomy-label-chest'));
    await waitFor(() => expect(view.getByTestId('anatomy-label-chest').props.accessibilityLabel).toBe('Chest'));
    expect(view.getByTestId('anatomy-label-shoulders').props.accessibilityLabel).toBe('Shoulders, selected');
  });

  it('shows matching exercises and a generated preview', async () => {
    jest.mocked(generateMuscleWorkout).mockResolvedValue({
      title: 'Chest session', description: 'Pressing work.', warning: null, goal: 'MuscleGain', level: 'Intermediate', durationMinutes: 45,
      targetMuscles: ['chest'],
      exercises: [{ exerciseId: 'exercise-1', name: 'Barbell Bench Press', muscleGroup: 'Chest', sets: 3, reps: 8, durationSeconds: null, restSeconds: 90, notes: null, primaryMatch: true }],
    });
    const view = await renderWithProviders(<MuscleWorkoutScreen navigation={navigation} route={route} />);
    fireEvent.press(await view.findByTestId('anatomy-label-chest'));
    expect(await view.findByText('Barbell Bench Press')).toBeTruthy();
    fireEvent.press(view.getByTestId('dropdown-equipment'));
    fireEvent.press(await view.findByText('Barbell'));
    await waitFor(() => expect(view.getByRole('button', { name: 'Generate Workout' }).props.accessibilityState?.disabled).toBeFalsy());
    fireEvent.press(view.getByRole('button', { name: 'Generate Workout' }));
    expect(await view.findByText('Chest session')).toBeTruthy();
    expect(view.getByText('3 sets · 8 reps · 90s rest')).toBeTruthy();
    expect(generateMuscleWorkout).toHaveBeenCalledWith(expect.objectContaining({ targetMuscleGroupIds: ['chest'], equipment: ['Barbell'], durationMinutes: 45 }));
  });

  it('keeps the selection when generation fails', async () => {
    jest.mocked(generateMuscleWorkout).mockRejectedValue(new ApiError('AI unavailable', 503, null));
    const view = await renderWithProviders(<MuscleWorkoutScreen navigation={navigation} route={route} />);
    fireEvent.press(await view.findByTestId('anatomy-label-chest'));
    expect((await view.findByTestId('anatomy-label-chest')).props.accessibilityLabel).toBe('Chest, selected');
    await waitFor(() => expect(view.getByRole('button', { name: 'Generate Workout' }).props.accessibilityState?.disabled).toBeFalsy());
    fireEvent.press(view.getByRole('button', { name: 'Generate Workout' }));
    expect(await view.findByText("We couldn't generate your workout. Your selected muscles and preferences are saved. Please try again.")).toBeTruthy();
    expect(view.getByTestId('anatomy-label-chest').props.accessibilityLabel).toBe('Chest, selected');
  });

  it('saves the preview through the existing workout plan', async () => {
    jest.mocked(generateMuscleWorkout).mockResolvedValue({
      title: 'Chest session', description: 'Pressing work.', warning: null, goal: 'MuscleGain', level: 'Intermediate', durationMinutes: 45, targetMuscles: ['chest'],
      exercises: [{ exerciseId: 'exercise-1', name: 'Barbell Bench Press', muscleGroup: 'Chest', sets: 3, reps: 8, durationSeconds: null, restSeconds: 90, notes: null, primaryMatch: true }],
    });
    jest.mocked(createProgram).mockResolvedValue({ id: 'program-1', name: 'Chest session', description: null, goalType: 'MuscleGain', difficulty: 'Intermediate', durationWeeks: 1, frequencyPerWeek: 1, status: 'Active', isOwnedByUser: true, days: [{ id: 'day-1', dayNumber: 1, name: 'Chest session', description: null, restDay: false, exercises: [] }] });
    const view = await renderWithProviders(<MuscleWorkoutScreen navigation={navigation} route={route} />);
    fireEvent.press(await view.findByTestId('anatomy-label-chest'));
    expect((await view.findByTestId('anatomy-label-chest')).props.accessibilityLabel).toBe('Chest, selected');
    await waitFor(() => expect(view.getByRole('button', { name: 'Generate Workout' }).props.accessibilityState?.disabled).toBeFalsy());
    fireEvent.press(view.getByRole('button', { name: 'Generate Workout' }));
    fireEvent.press(await view.findByRole('button', { name: 'Save workout' }));
    await waitFor(() => expect(navigate).toHaveBeenCalledWith('WorkoutPlan', { programId: 'program-1' }));
    expect(createProgram).toHaveBeenCalled();
    expect(startProgram).not.toHaveBeenCalled();
  });

  it('sends the chosen goal, experience, and duration', async () => {
    jest.mocked(generateMuscleWorkout).mockResolvedValue({
      title: 'Chest session', description: 'Pressing work.', warning: null, goal: 'FatLoss', level: 'Beginner', durationMinutes: 30, targetMuscles: ['chest'],
      exercises: [{ exerciseId: 'exercise-1', name: 'Barbell Bench Press', muscleGroup: 'Chest', sets: 3, reps: 8, durationSeconds: null, restSeconds: 90, notes: null, primaryMatch: true }],
    });
    const view = await renderWithProviders(<MuscleWorkoutScreen navigation={navigation} route={route} />);
    fireEvent.press(await view.findByTestId('anatomy-label-chest'));
    expect((await view.findByTestId('anatomy-label-chest')).props.accessibilityLabel).toBe('Chest, selected');
    fireEvent.press(view.getByTestId('dropdown-goal'));
    fireEvent.press(await view.findByText('Fat loss'));
    await view.findByLabelText('Workout Goal, Fat loss');
    fireEvent.press(view.getByTestId('dropdown-level'));
    fireEvent.press(await view.findByText('Beginner'));
    await view.findByLabelText('Experience Level, Beginner');
    fireEvent.press(view.getByTestId('dropdown-duration'));
    fireEvent.press(await view.findByText('30 minutes'));
    await waitFor(() => expect(view.getByRole('button', { name: 'Generate Workout' }).props.accessibilityState?.disabled).toBeFalsy());
    fireEvent.press(view.getByRole('button', { name: 'Generate Workout' }));
    expect(await view.findByText('Chest session')).toBeTruthy();
    expect(generateMuscleWorkout).toHaveBeenCalledWith(expect.objectContaining({ fitnessGoal: 'FatLoss', experienceLevel: 'Beginner', durationMinutes: 30, targetMuscleGroupIds: ['chest'] }));
  });
});
