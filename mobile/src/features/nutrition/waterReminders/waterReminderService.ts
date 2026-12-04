import { Linking, Platform } from 'react-native';
import {
  buildSlots,
  expectedScheduleCount,
  formatMinutesOfDay,
  isWaterReminderIdentifier,
  nextReminderAt,
  slotIdentifier,
} from './waterReminderSchedule';
import {
  WATER_REMINDER_CHANNEL_ID,
  WATER_REMINDER_DATA_TYPE,
  WATER_REMINDER_ID_PREFIX,
  WATER_REMINDER_SOUND,
  type WaterReminderPrefs,
} from './waterReminderTypes';

const title = 'Time to Hydrate!';
const body = 'Take a short break and drink some water. Every small step helps you stay hydrated.';

export type WaterReminderPermission = 'granted' | 'denied' | 'unknown';

async function notificationsModule() {
  return import('expo-notifications');
}

export async function ensureWaterReminderChannel(sound: boolean, vibration: boolean): Promise<void> {
  if (process.env.NODE_ENV === 'test' || Platform.OS !== 'android') {
    return;
  }
  const Notifications = await notificationsModule();
  try {
    await Notifications.setNotificationChannelAsync(WATER_REMINDER_CHANNEL_ID, {
      name: 'Water Reminders',
      importance: Notifications.AndroidImportance.HIGH,
      lightColor: '#C7FF4A',
      showBadge: true,
      enableVibrate: vibration,
      sound: sound ? WATER_REMINDER_SOUND : null,
    });
  } catch (error) {
    if (typeof __DEV__ !== 'undefined' && __DEV__) {
      console.warn('Water reminder channel setup skipped', error instanceof Error ? error.message : 'failed');
    }
  }
}

export async function readWaterReminderPermission(): Promise<WaterReminderPermission> {
  if (process.env.NODE_ENV === 'test' || (Platform.OS !== 'android' && Platform.OS !== 'ios')) {
    return 'unknown';
  }
  try {
    const Notifications = await notificationsModule();
    const permission = await Notifications.getPermissionsAsync();
    return permission.granted ? 'granted' : 'denied';
  } catch {
    return 'unknown';
  }
}

export async function requestWaterReminderPermission(): Promise<WaterReminderPermission> {
  if (process.env.NODE_ENV === 'test' || (Platform.OS !== 'android' && Platform.OS !== 'ios')) {
    return 'unknown';
  }
  try {
    const Notifications = await notificationsModule();
    const current = await Notifications.getPermissionsAsync();
    if (current.granted) {
      return 'granted';
    }
    if (current.canAskAgain === false) {
      return 'denied';
    }
    const next = await Notifications.requestPermissionsAsync();
    return next.granted ? 'granted' : 'denied';
  } catch {
    return 'denied';
  }
}

export async function openSystemNotificationSettings(): Promise<void> {
  await Linking.openSettings();
}

export async function cancelWaterReminders(): Promise<number> {
  if (process.env.NODE_ENV === 'test' || (Platform.OS !== 'android' && Platform.OS !== 'ios')) {
    return 0;
  }
  const Notifications = await notificationsModule();
  const scheduled = await Notifications.getAllScheduledNotificationsAsync();
  let cancelled = 0;
  for (const item of scheduled) {
    const id = item.identifier;
    if (isWaterReminderIdentifier(id)) {
      await Notifications.cancelScheduledNotificationAsync(id);
      cancelled += 1;
    }
  }
  return cancelled;
}

function contentFor(prefs: Pick<WaterReminderPrefs, 'soundEnabled'>) {
  return {
    title,
    body,
    sound: prefs.soundEnabled ? WATER_REMINDER_SOUND : false,
    data: {
      type: WATER_REMINDER_DATA_TYPE,
      route: 'nutrition/water',
    },
    ...(Platform.OS === 'android' ? { channelId: WATER_REMINDER_CHANNEL_ID } : {}),
  };
}

export async function applyWaterReminderSchedule(prefs: WaterReminderPrefs): Promise<{ scheduled: number; error?: string }> {
  if (process.env.NODE_ENV === 'test') {
    return { scheduled: prefs.enabled ? expectedScheduleCount(prefs) : 0 };
  }
  if (Platform.OS !== 'android' && Platform.OS !== 'ios') {
    return { scheduled: 0, error: 'unsupported' };
  }

  await cancelWaterReminders();

  if (!prefs.enabled) {
    return { scheduled: 0 };
  }

  const permission = await readWaterReminderPermission();
  if (permission !== 'granted') {
    return { scheduled: 0, error: 'permission_denied' };
  }

  await ensureWaterReminderChannel(prefs.soundEnabled, prefs.vibrationEnabled);

  const Notifications = await notificationsModule();
  const slots = buildSlots(prefs.startMinutes, prefs.endMinutes, prefs.intervalMinutes);
  let scheduled = 0;

  for (const weekday of prefs.days) {
    for (const slot of slots) {
      const identifier = slotIdentifier(weekday, slot.hour, slot.minute);
      try {
        await Notifications.scheduleNotificationAsync({
          identifier,
          content: contentFor(prefs),
          trigger: {
            type: Notifications.SchedulableTriggerInputTypes.WEEKLY,
            weekday,
            hour: slot.hour,
            minute: slot.minute,
            channelId: WATER_REMINDER_CHANNEL_ID,
          },
        });
        scheduled += 1;
      } catch (error) {
        if (typeof __DEV__ !== 'undefined' && __DEV__) {
          console.warn('Failed to schedule water reminder', identifier, error instanceof Error ? error.message : 'failed');
        }
      }
    }
  }

  return { scheduled };
}

export async function scheduleTestReminder(prefs: Pick<WaterReminderPrefs, 'soundEnabled' | 'vibrationEnabled'>): Promise<{ ok: boolean; error?: string }> {
  if (process.env.NODE_ENV === 'test') {
    return { ok: true };
  }
  if (Platform.OS !== 'android' && Platform.OS !== 'ios') {
    return { ok: false, error: 'unsupported' };
  }
  const permission = await readWaterReminderPermission();
  if (permission !== 'granted') {
    return { ok: false, error: 'permission_denied' };
  }
  await ensureWaterReminderChannel(prefs.soundEnabled, prefs.vibrationEnabled);
  const Notifications = await notificationsModule();
  const identifier = `${WATER_REMINDER_ID_PREFIX}test`;
  try {
    await Notifications.cancelScheduledNotificationAsync(identifier);
  } catch {
    // No prior test notification.
  }
  await Notifications.scheduleNotificationAsync({
    identifier,
    content: {
      ...contentFor(prefs),
      title: `${title} (Test)`,
    },
    trigger: {
      type: Notifications.SchedulableTriggerInputTypes.TIME_INTERVAL,
      seconds: 10,
      channelId: WATER_REMINDER_CHANNEL_ID,
    },
  });
  return { ok: true };
}

export async function scheduleSnooze(
  minutes: number,
  prefs: Pick<WaterReminderPrefs, 'soundEnabled' | 'vibrationEnabled'>,
): Promise<{ ok: boolean; error?: string }> {
  if (process.env.NODE_ENV === 'test') {
    return { ok: true };
  }
  if (Platform.OS !== 'android' && Platform.OS !== 'ios') {
    return { ok: false, error: 'unsupported' };
  }
  const permission = await readWaterReminderPermission();
  if (permission !== 'granted') {
    return { ok: false, error: 'permission_denied' };
  }
  const seconds = Math.max(60, Math.round(minutes * 60));
  await ensureWaterReminderChannel(prefs.soundEnabled, prefs.vibrationEnabled);
  const Notifications = await notificationsModule();
  const identifier = `${WATER_REMINDER_ID_PREFIX}snooze`;
  try {
    await Notifications.cancelScheduledNotificationAsync(identifier);
  } catch {
    // No prior snooze.
  }
  await Notifications.scheduleNotificationAsync({
    identifier,
    content: contentFor(prefs),
    trigger: {
      type: Notifications.SchedulableTriggerInputTypes.TIME_INTERVAL,
      seconds,
      channelId: WATER_REMINDER_CHANNEL_ID,
    },
  });
  return { ok: true };
}

export function describeNextReminder(prefs: WaterReminderPrefs, now = new Date()): string | null {
  const next = nextReminderAt(prefs, now);
  if (!next) {
    return null;
  }
  const minutes = next.getHours() * 60 + next.getMinutes();
  const sameDay = next.toDateString() === now.toDateString();
  return sameDay ? formatMinutesOfDay(minutes) : `${next.toLocaleDateString()} ${formatMinutesOfDay(minutes)}`;
}

export async function countScheduledWaterReminders(): Promise<number> {
  if (process.env.NODE_ENV === 'test' || (Platform.OS !== 'android' && Platform.OS !== 'ios')) {
    return 0;
  }
  const Notifications = await notificationsModule();
  const scheduled = await Notifications.getAllScheduledNotificationsAsync();
  return scheduled.filter((item) => isWaterReminderIdentifier(item.identifier)).length;
}
