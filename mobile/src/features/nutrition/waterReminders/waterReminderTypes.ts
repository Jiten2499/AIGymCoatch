export const waterReminderIntervals = [30, 60, 90, 120] as const;
export const waterReminderSnoozeOptions = [10, 15, 30] as const;

/** Expo Notifications weekday: 1 = Sunday … 7 = Saturday */
export const waterReminderWeekdays = [2, 3, 4, 5, 6, 7, 1] as const;

export type WaterReminderInterval = (typeof waterReminderIntervals)[number];
export type WaterReminderSnooze = (typeof waterReminderSnoozeOptions)[number];
export type WaterReminderWeekday = (typeof waterReminderWeekdays)[number];

export type WaterReminderPrefs = {
  enabled: boolean;
  intervalMinutes: WaterReminderInterval;
  /** Minutes from midnight (inclusive). Default 08:00. */
  startMinutes: number;
  /** Minutes from midnight (exclusive). Default 21:00. */
  endMinutes: number;
  /** Selected Expo weekdays (1=Sun … 7=Sat). */
  days: WaterReminderWeekday[];
  soundEnabled: boolean;
  vibrationEnabled: boolean;
  snoozeMinutes: WaterReminderSnooze;
  timezone: string;
};

export const WATER_REMINDER_ID_PREFIX = 'water-reminder:';
/** Bumped when Android channel sound changes (channel settings are immutable). */
export const WATER_REMINDER_CHANNEL_ID = 'water-reminders-v2';
export const WATER_REMINDER_SOUND = 'water_droplet.wav';
export const WATER_REMINDER_DATA_TYPE = 'water.reminder';

export const defaultWaterReminderPrefs = (): WaterReminderPrefs => ({
  enabled: false,
  intervalMinutes: 60,
  startMinutes: 8 * 60,
  endMinutes: 21 * 60,
  days: [...waterReminderWeekdays],
  soundEnabled: true,
  vibrationEnabled: true,
  snoozeMinutes: 15,
  timezone: Intl.DateTimeFormat().resolvedOptions().timeZone || 'UTC',
});
