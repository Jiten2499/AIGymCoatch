import type { WaterReminderPrefs, WaterReminderWeekday } from './waterReminderTypes';
import { WATER_REMINDER_ID_PREFIX } from './waterReminderTypes';

export type ReminderSlot = {
  minutesFromMidnight: number;
  hour: number;
  minute: number;
};

/** Slots at start + n*interval while slot < end. */
export function buildSlots(startMinutes: number, endMinutes: number, intervalMinutes: number): ReminderSlot[] {
  if (intervalMinutes <= 0 || endMinutes <= startMinutes) {
    return [];
  }
  const slots: ReminderSlot[] = [];
  for (let cursor = startMinutes; cursor < endMinutes; cursor += intervalMinutes) {
    slots.push({
      minutesFromMidnight: cursor,
      hour: Math.floor(cursor / 60),
      minute: cursor % 60,
    });
  }
  return slots;
}

export function slotIdentifier(weekday: WaterReminderWeekday, hour: number, minute: number): string {
  return `${WATER_REMINDER_ID_PREFIX}d${weekday}:t${String(hour).padStart(2, '0')}${String(minute).padStart(2, '0')}`;
}

export function isWaterReminderIdentifier(identifier: string | null | undefined): boolean {
  return Boolean(identifier && identifier.startsWith(WATER_REMINDER_ID_PREFIX));
}

export function formatMinutesOfDay(minutes: number): string {
  const hour = Math.floor(minutes / 60);
  const minute = minutes % 60;
  const period = hour >= 12 ? 'PM' : 'AM';
  const displayHour = hour % 12 === 0 ? 12 : hour % 12;
  return `${displayHour}:${String(minute).padStart(2, '0')} ${period}`;
}

/** JS Date.getDay(): 0=Sun … 6=Sat → Expo weekday 1=Sun … 7=Sat */
export function jsDayToExpoWeekday(jsDay: number): WaterReminderWeekday {
  return ((jsDay % 7) + 1) as WaterReminderWeekday;
}

export function expectedScheduleCount(prefs: WaterReminderPrefs): number {
  if (!prefs.enabled || prefs.days.length === 0) {
    return 0;
  }
  return prefs.days.length * buildSlots(prefs.startMinutes, prefs.endMinutes, prefs.intervalMinutes).length;
}

export function nextReminderAt(prefs: WaterReminderPrefs, now = new Date()): Date | null {
  if (!prefs.enabled || prefs.days.length === 0) {
    return null;
  }
  const slots = buildSlots(prefs.startMinutes, prefs.endMinutes, prefs.intervalMinutes);
  if (slots.length === 0) {
    return null;
  }
  const selected = new Set(prefs.days);
  for (let dayOffset = 0; dayOffset < 8; dayOffset += 1) {
    const candidateDay = new Date(now);
    candidateDay.setHours(0, 0, 0, 0);
    candidateDay.setDate(now.getDate() + dayOffset);
    const weekday = jsDayToExpoWeekday(candidateDay.getDay());
    if (!selected.has(weekday)) {
      continue;
    }
    for (const slot of slots) {
      const at = new Date(candidateDay);
      at.setHours(slot.hour, slot.minute, 0, 0);
      if (at.getTime() > now.getTime()) {
        return at;
      }
    }
  }
  return null;
}
