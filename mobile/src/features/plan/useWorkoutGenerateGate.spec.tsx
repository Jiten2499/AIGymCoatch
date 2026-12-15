import { beforeEach, describe, expect, it, jest } from '@jest/globals';
import { fireEvent } from '@testing-library/react-native';
import { View } from 'react-native';
import { AppButton } from '../../components/ui/AppButton';
import { useSessionStore } from '../../store/sessionStore';
import { renderWithProviders } from '../../test/render';
import { useWorkoutGenerateGate } from './useWorkoutGenerateGate';

const mockNavigate = jest.fn();
let mockFeatures: Record<string, boolean> | undefined = {};

jest.mock('@react-navigation/native', () => {
  const actual = jest.requireActual<typeof import('@react-navigation/native')>('@react-navigation/native');
  return { ...actual, useNavigation: () => ({ navigate: mockNavigate }) };
});
jest.mock('../licensing/api/featureQuery', () => ({
  useWorkspaceFeatures: () => ({ data: mockFeatures }),
}));

function Harness() {
  const gate = useWorkoutGenerateGate();
  return (
    <View>
      <AppButton label="Generate" onPress={gate.openGenerate} />
      {gate.dialog}
    </View>
  );
}

describe('useWorkoutGenerateGate', () => {
  beforeEach(() => {
    mockNavigate.mockClear();
    mockFeatures = {};
    useSessionStore.setState({ currentTenant: { id: 'tenant-a', name: 'Ada Personal', type: 'Personal', status: 'Active' } });
  });

  it('opens the subscription dialog on a personal workspace without the AI workout feature', async () => {
    const view = await renderWithProviders(<Harness />);
    fireEvent.press(view.getByLabelText('Generate'));
    expect(mockNavigate).not.toHaveBeenCalled();
    fireEvent.press(await view.findByLabelText('Buy GrowFit plan'));
    expect(mockNavigate).toHaveBeenCalledWith('PersonalPlans');
  });

  it('opens the generator when the feature is enabled', async () => {
    mockFeatures = { AI_WORKOUT_GENERATION: true };
    const view = await renderWithProviders(<Harness />);
    fireEvent.press(view.getByLabelText('Generate'));
    expect(mockNavigate).toHaveBeenCalledWith('PlanGenerate');
  });

  it('opens the generator on a gym workspace so the license message shows there', async () => {
    useSessionStore.setState({ currentTenant: { id: 'gym-1', name: 'North Gym', type: 'Gym', status: 'Active' } });
    const view = await renderWithProviders(<Harness />);
    fireEvent.press(view.getByLabelText('Generate'));
    expect(mockNavigate).toHaveBeenCalledWith('PlanGenerate');
  });
});
