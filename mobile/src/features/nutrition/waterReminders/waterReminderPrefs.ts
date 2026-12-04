import { getSecretDriver } from '../../../services/storage/secretDriver';
import {
  defaultWaterReminderPrefs,
  waterReminderIntervals,
  waterReminderSnoozeOptions,
  waterReminderWeekdays,
  type WaterReminderInterval,
  type WaterReminderPrefs,
  type WaterReminderSnooze,
  type WaterReminderWeekday,
} from './waterReminderTypes';

const key = 'growfit.water.reminders';

function clampMinutes(value: unknown, fallback: number): number {
  const parsed = typeof value === 'number' ? value : Number(value);
  if (!Number.isFinite(parsed)) {
    return fallback;
  }
  return Math.max(0, Math.min(24 * 60, Math.round(parsed)));
}

function parseDays(value: unknown): WaterReminderWeekday[] {
  if (!Array.isArray(value)) {
    return [...waterReminderWeekdays];
  }
  const allowed = new Set<number>(waterReminderWeekdays);
  const days = value
    .map((item) => Number(item))
    .filter((item): item is WaterReminderWeekday => allowed.has(item));
  return days.length > 0 ? [...new Set(days)] : [...waterReminderWeekdays];
}

export function normalizeWaterReminderPrefs(raw: Partial<WaterReminderPrefs> | null | undefined): WaterReminderPrefs {
  const defaults = defaultWaterReminderPrefs();
  if (!raw) {
    return defaults;
  }
  const interval = waterReminderIntervals.includes(raw.intervalMinutes as WaterReminderInterval)
    ? (raw.intervalMinutes as WaterReminderInterval)
    : defaults.intervalMinutes;
  const snooze = waterReminderSnoozeOptions.includes(raw.snoozeMinutes as WaterReminderSnooze)
    ? (raw.snoozeMinutes as WaterReminderSnooze)
    : defaults.snoozeMinutes;
  let startMinutes = clampMinutes(raw.startMinutes, defaults.startMinutes);
  let endMinutes = clampMinutes(raw.endMinutes, defaults.endMinutes);
  if (endMinutes <= startMinutes) {
    startMinutes = defaults.startMinutes;
    endMinutes = defaults.endMinutes;
  }
  return {
    enabled: Boolean(raw.enabled),
    intervalMinutes: interval,
    startMinutes,
    endMinutes,
    days: parseDays(raw.days),
    soundEnabled: raw.soundEnabled !== false,
    vibrationEnabled: raw.vibrationEnabled !== false,
    snoozeMinutes: snooze,
    timezone: typeof raw.timezone === 'string' && raw.timezone.length > 0
      ? raw.timezone
      : defaults.timezone,
  };
}

export async function readWaterReminderPrefs(): Promise<WaterReminderPrefs> {
  const raw = await getSecretDriver().get(key);
  if (!raw) {
    return defaultWaterReminderPrefs();
  }
  try {
    return normalizeWaterReminderPrefs(JSON.parse(raw) as Partial<WaterReminderPrefs>);
  } catch {
    return defaultWaterReminderPrefs();
  }
}

export async function writeWaterReminderPrefs(prefs: WaterReminderPrefs): Promise<void> {
  const normalized = normalizeWaterReminderPrefs(prefs);
  await getSecretDriver().set(key, JSON.stringify(normalized));
}
