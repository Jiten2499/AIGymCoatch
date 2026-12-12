import { beforeEach, describe, expect, it, jest } from '@jest/globals';
import { fireEvent } from '@testing-library/react-native';
import { memorySecretDriver, setSecretDriver } from '../../../services/storage/secretDriver';
import { usePreferencesStore } from '../../../store/preferencesStore';
import { useSessionStore } from '../../../store/sessionStore';
import { renderWithProviders } from '../../../test/render';
import { SettingsScreen } from './SettingsScreen';

jest.mock('@react-navigation/native', () => {
  const actual = jest.requireActual<typeof import('@react-navigation/native')>('@react-navigation/native');
  return { ...actual, useNavigation: () => ({ navigate: jest.fn() }) };
});

describe('SettingsScreen', () => {
  beforeEach(() => {
    setSecretDriver(memorySecretDriver());
    usePreferencesStore.setState({ appearance: 'system', accent: 'lime', locale: 'en' });
    useSessionStore.setState({
      currentTenant: { id: 'tenant-a', name: 'Ada Personal', type: 'Personal', status: 'Active' },
    });
  });

  it('stores a light appearance choice', async () => {
    const view = await renderWithProviders(<SettingsScreen />);

    fireEvent.press(view.getByRole('button', { name: 'Light' }));

    expect(usePreferencesStore.getState().appearance).toBe('light');
  });

  it('stores a supported accent', async () => {
    const view = await renderWithProviders(<SettingsScreen />);

    fireEvent.press(view.getByRole('button', { name: 'teal' }));

    expect(usePreferencesStore.getState().accent).toBe('teal');
  });

  it('stores the selected language on the device', async () => {
    const view = await renderWithProviders(<SettingsScreen />);
    fireEvent.press(view.getByRole('button', { name: 'हिन्दी' }));
    expect(usePreferencesStore.getState().locale).toBe('hi');
  });

  it('does not show logout on settings', async () => {
    const view = await renderWithProviders(<SettingsScreen />);
    expect(view.queryByRole('button', { name: 'Log out' })).toBeNull();
  });
});
