import { useCallback, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Pressable, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppButton } from '../../../components/ui/AppButton';
import { AppText } from '../../../components/ui/AppText';
import { readWaterReminderPrefs } from '../waterReminders/waterReminderPrefs';
import {
  disableWaterReminders,
  enableWaterReminders,
  saveAndApplyWaterReminders,
} from '../waterReminders/waterReminderLifecycle';
import {
  describeNextReminder,
  openSystemNotificationSettings,
  readWaterReminderPermission,
} from '../waterReminders/waterReminderService';
import { defaultWaterReminderPrefs, type WaterReminderPrefs } from '../waterReminders/waterReminderTypes';
import { WaterReminderSettings } from './WaterReminderSettings';

export function WaterRemindersCard() {
  const theme = useTheme();
  const { t } = useTranslation();
  const [prefs, setPrefs] = useState<WaterReminderPrefs>(() => defaultWaterReminderPrefs());
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [permission, setPermission] = useState<'granted' | 'denied' | 'unknown'>('unknown');

  const refresh = useCallback(async () => {
    const [stored, status] = await Promise.all([readWaterReminderPrefs(), readWaterReminderPermission()]);
    setPrefs(stored);
    setPermission(status);
    setLoading(false);
  }, []);

  useEffect(() => {
    void refresh();
  }, [refresh]);

  const persist = async (next: WaterReminderPrefs) => {
    setBusy(true);
    setError(null);
    setMessage(null);
    try {
      const result = await saveAndApplyWaterReminders(next);
      setPrefs(result.prefs);
      setPermission(await readWaterReminderPermission());
      if (result.error === 'permission_denied') {
        setError(t('nutrition.waterReminderPermissionDenied'));
      } else if (result.error) {
        setError(t('nutrition.waterReminderScheduleFailed'));
      } else if (result.prefs.enabled) {
        setMessage(t('nutrition.waterReminderActive'));
      }
    } finally {
      setBusy(false);
    }
  };

  const toggleEnabled = async () => {
    setBusy(true);
    setError(null);
    setMessage(null);
    try {
      if (prefs.enabled) {
        setPrefs(await disableWaterReminders(prefs));
        setMessage(t('nutrition.waterReminderDisabled'));
        return;
      }
      const result = await enableWaterReminders(prefs);
      setPrefs(result.prefs);
      setPermission(await readWaterReminderPermission());
      if (result.error === 'permission_denied') {
        setError(t('nutrition.waterReminderPermissionDenied'));
      } else if (result.error) {
        setError(t('nutrition.waterReminderScheduleFailed'));
      } else {
        setMessage(t('nutrition.waterReminderActive'));
      }
    } finally {
      setBusy(false);
    }
  };

  if (loading) {
    return <AppText tone="muted">{t('common.loading')}</AppText>;
  }

  const muted = !prefs.enabled;
  const nextLabel = describeNextReminder(prefs);

  return (
    <View
      style={{
        backgroundColor: muted ? theme.colors.surfaceMuted : theme.colors.surface,
        borderColor: theme.colors.border,
        borderRadius: theme.radius.lg,
        borderWidth: 1,
        gap: theme.spacing.md,
        opacity: muted ? 0.92 : 1,
        padding: theme.spacing.md,
      }}
    >
      <View style={{ alignItems: 'center', flexDirection: 'row', gap: theme.spacing.md }}>
        <View style={{ flex: 1, gap: 2 }}>
          <AppText variant="label">{t('nutrition.waterRemindersTitle')}</AppText>
          <AppText tone="muted" variant="caption">{t('nutrition.waterRemindersSubtitle')}</AppText>
        </View>
        <Pressable
          accessibilityRole="switch"
          accessibilityState={{ checked: prefs.enabled, disabled: busy }}
          disabled={busy}
          onPress={() => { void toggleEnabled(); }}
          style={{
            backgroundColor: prefs.enabled ? theme.colors.accent : theme.colors.surfaceMuted,
            borderColor: theme.colors.border,
            borderRadius: theme.radius.pill,
            borderWidth: prefs.enabled ? 0 : 1,
            minWidth: 64,
            paddingHorizontal: theme.spacing.md,
            paddingVertical: theme.spacing.sm,
          }}
        >
          <AppText style={{ color: prefs.enabled ? theme.colors.onAccent : theme.colors.text, fontWeight: '700', textAlign: 'center' }}>
            {prefs.enabled ? t('nutrition.waterReminderOn') : t('nutrition.waterReminderOff')}
          </AppText>
        </Pressable>
      </View>

      {prefs.enabled ? (
        <WaterReminderSettings
          busy={busy}
          nextLabel={nextLabel}
          onError={(value) => { setError(value); setMessage(null); }}
          onMessage={(value) => { setMessage(value); setError(null); }}
          onPersist={(next) => { void persist(next); }}
          prefs={prefs}
        />
      ) : (
        <AppText tone="muted" variant="caption">{t('nutrition.waterReminderPermissionRationale')}</AppText>
      )}

      {permission === 'denied' ? (
        <AppButton label={t('nutrition.waterReminderOpenSettings')} onPress={() => { void openSystemNotificationSettings(); }} variant="secondary" />
      ) : null}
      {error ? <AppText accessibilityRole="alert" tone="danger">{error}</AppText> : null}
      {message ? <AppText tone="accent">{message}</AppText> : null}
    </View>
  );
}
