import { describe, expect, it, jest } from '@jest/globals';
import { fireEvent } from '@testing-library/react-native';
import { renderWithProviders } from '../../../test/render';
import { AnatomyMap } from './AnatomyMap';

const lime = { payload: 0xffc7ff4a, type: 0 };
const surface = { payload: 0xff10211a, type: 0 };

describe('AnatomyMap paths', () => {
  it('highlights the selected muscle and exposes a path for each side', async () => {
    const onToggle = jest.fn();
    const view = await renderWithProviders(<AnatomyMap onToggle={onToggle} selected={['chest']} sex="male" view="front" />);
    const selected = view.getByTestId('muscle-chest-left');
    const other = view.getByTestId('muscle-shoulders-left');
    expect(selected.props.accessibilityLabel).toBe('Chest, selected');
    expect(other.props.accessibilityLabel).toBe('Shoulders');
    expect(selected.props.fill).toEqual(lime);
    expect(selected.props.fill).not.toEqual(other.props.fill);
    expect(view.getByTestId('anatomy-surface').props.fill).toEqual(surface);
    expect(view.getByTestId('muscle-chest-right').props.fill).toEqual(selected.props.fill);
    expect(view.queryByTestId('muscle-lats-left')).toBeNull();
    expect(view.getByTestId('muscle-adductors-left').props.accessibilityLabel).toBe('Adductors');
    expect(view.getByTestId('muscle-abductors-right').props.accessibilityLabel).toBe('Abductors');
    fireEvent.press(view.getByTestId('anatomy-label-adductors'));
    expect(onToggle).toHaveBeenCalledWith('adductors');
    expect(view.getByTestId('anatomy-label-hip_flexors')).toBeTruthy();
  });

  it('renders the back view with trapezius, lats and rear delts', async () => {
    const view = await renderWithProviders(<AnatomyMap onToggle={() => undefined} selected={['lats']} sex="male" view="back" />);
    expect(view.getByTestId('muscle-lats-left').props.accessibilityLabel).toBe('Back (Lats), selected');
    expect(view.getByTestId('muscle-lats-right').props.fill).toEqual(view.getByTestId('muscle-lats-left').props.fill);
    expect(view.getByTestId('muscle-shoulders-left').props.accessibilityLabel).toBe('Rear delts');
    expect(view.getByTestId('muscle-upper_back-left').props.accessibilityLabel).toBe('Trapezius');
    expect(view.getByTestId('muscle-upper_back-left').props.fill).not.toEqual(view.getByTestId('muscle-lats-left').props.fill);
    expect(view.getByTestId('muscle-middle_back-left')).toBeTruthy();
    expect(view.getByTestId('muscle-adductors-left')).toBeTruthy();
    expect(view.queryByTestId('muscle-chest-left')).toBeNull();
    expect(view.queryByTestId('anatomy-label-hip_flexors')).toBeNull();
  });

  it('renders the female figures and toggles the shared catalogue id', async () => {
    const onToggle = jest.fn();
    const front = await renderWithProviders(<AnatomyMap onToggle={onToggle} selected={[]} sex="female" view="front" />);
    expect(front.getByTestId('muscle-chest-left')).toBeTruthy();
    expect(front.getByTestId('muscle-core_abs-left')).toBeTruthy();
    fireEvent.press(front.getByTestId('anatomy-label-chest'));
    expect(onToggle).toHaveBeenCalledWith('chest');
    const back = await renderWithProviders(<AnatomyMap onToggle={() => undefined} selected={['hamstrings']} sex="female" view="back" />);
    expect(back.getByTestId('muscle-hamstrings-left').props.fill).toEqual(lime);
    expect(back.getByTestId('muscle-glutes-right')).toBeTruthy();
  });
});
