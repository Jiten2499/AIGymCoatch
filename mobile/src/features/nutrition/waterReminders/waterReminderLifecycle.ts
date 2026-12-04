import { Platform } from 'react-native';
import { readWaterReminderPrefs, writeWaterReminderPrefs } from './waterReminderPrefs';
import { expectedScheduleCount } from './waterReminderSchedule';
import type { WaterReminderPrefs } from './waterReminderTypes';
import {
  applyWaterReminderSchedule,
  cancelWaterReminders,
  countScheduledWaterReminders,
  ensureWaterReminderChannel,
  readWaterReminderPermission,
  requestWaterReminderPermission,
} from './waterReminderService';

export async function reconcileWaterRemindersOnForeground(): Promise<void> {
  if (process.env.NODE_ENV === 'test' || (Platform.OS !== 'android' && Platform.OS !== 'ios')) {
    return;
  }
  const prefs = await readWaterReminderPrefs();
  if (!prefs.enabled) {
    return;
  }

  const permission = await readWaterReminderPermission();
  if (permission !== 'granted') {
    await writeWaterReminderPrefs({ ...prefs, enabled: false });
    await cancelWaterReminders();
    return;
  }

  const timezone = Intl.DateTimeFormat().resolvedOptions().timeZone || prefs.timezone;
  const scheduled = await countScheduledWaterReminders();
  const expected = expectedScheduleCount(prefs);
  const timezoneChanged = timezone !== prefs.timezone;

  if (timezoneChanged || scheduled !== expected) {
    const next = { ...prefs, timezone };
    await writeWaterReminderPrefs(next);
    await applyWaterReminderSchedule(next);
  }
}

export async function enableWaterReminders(prefs: WaterReminderPrefs): Promise<{ prefs: WaterReminderPrefs; error?: string }> {
  const permission = await requestWaterReminderPermission();
  if (permission !== 'granted') {
    const disabled = { ...prefs, enabled: false };
    await writeWaterReminderPrefs(disabled);
    await cancelWaterReminders();
    return { prefs: disabled, error: 'permission_denied' };
  }

  const timezone = Intl.DateTimeFormat().resolvedOptions().timeZone || prefs.timezone;
  const enabled = { ...prefs, enabled: true, timezone };
  await ensureWaterReminderChannel(enabled.soundEnabled, enabled.vibrationEnabled);
  const result = await applyWaterReminderSchedule(enabled);
  if (result.error || result.scheduled === 0) {
    const disabled = { ...enabled, enabled: false };
    await writeWaterReminderPrefs(disabled);
    await cancelWaterReminders();
    return { prefs: disabled, error: result.error ?? 'schedule_failed' };
  }
  await writeWaterReminderPrefs(enabled);
  return { prefs: enabled };
}

export async function disableWaterReminders(prefs: WaterReminderPrefs): Promise<WaterReminderPrefs> {
  const disabled = { ...prefs, enabled: false };
  await writeWaterReminderPrefs(disabled);
  await cancelWaterReminders();
  return disabled;
}

export async function saveAndApplyWaterReminders(prefs: WaterReminderPrefs): Promise<{ prefs: WaterReminderPrefs; error?: string }> {
  if (!prefs.enabled) {
    return { prefs: await disableWaterReminders(prefs) };
  }
  return enableWaterReminders(prefs);
}
