import { describe, expect, it } from '@jest/globals';
import {
  buildSlots,
  expectedScheduleCount,
  formatMinutesOfDay,
  isWaterReminderIdentifier,
  jsDayToExpoWeekday,
  nextReminderAt,
  slotIdentifier,
} from './waterReminderSchedule';
import { defaultWaterReminderPrefs, type WaterReminderPrefs } from './waterReminderTypes';

function prefs(partial: Partial<WaterReminderPrefs> = {}): WaterReminderPrefs {
  return { ...defaultWaterReminderPrefs(), enabled: true, ...partial };
}

describe('waterReminderSchedule', () => {
  it('builds slots from start inclusive to end exclusive', () => {
    expect(buildSlots(8 * 60, 21 * 60, 60).map((slot) => slot.minutesFromMidnight)).toEqual([
      480, 540, 600, 660, 720, 780, 840, 900, 960, 1020, 1080, 1140, 1200,
    ]);
    expect(buildSlots(8 * 60, 9 * 60, 30).map((slot) => `${slot.hour}:${slot.minute}`)).toEqual(['8:0', '8:30']);
    expect(buildSlots(8 * 60, 8 * 60, 60)).toEqual([]);
    expect(buildSlots(8 * 60, 9 * 60, 0)).toEqual([]);
  });

  it('maps JS weekdays to Expo weekdays', () => {
    expect(jsDayToExpoWeekday(0)).toBe(1);
    expect(jsDayToExpoWeekday(1)).toBe(2);
    expect(jsDayToExpoWeekday(6)).toBe(7);
  });

  it('builds stable water reminder identifiers', () => {
    expect(slotIdentifier(2, 8, 0)).toBe('water-reminder:d2:t0800');
    expect(slotIdentifier(7, 20, 30)).toBe('water-reminder:d7:t2030');
    expect(isWaterReminderIdentifier('water-reminder:test')).toBe(true);
    expect(isWaterReminderIdentifier('other')).toBe(false);
  });

  it('formats minutes of day', () => {
    expect(formatMinutesOfDay(0)).toBe('12:00 AM');
    expect(formatMinutesOfDay(8 * 60)).toBe('8:00 AM');
    expect(formatMinutesOfDay(12 * 60 + 15)).toBe('12:15 PM');
    expect(formatMinutesOfDay(20 * 60)).toBe('8:00 PM');
  });

  it('counts expected weekly schedules', () => {
    expect(expectedScheduleCount(prefs({ days: [2, 3], intervalMinutes: 60, startMinutes: 8 * 60, endMinutes: 10 * 60 }))).toBe(4);
    expect(expectedScheduleCount(prefs({ enabled: false }))).toBe(0);
  });

  it('finds the next local occurrence', () => {
    const now = new Date(2026, 11, 4, 9, 30, 0); // Friday Dec 4 2026
    const next = nextReminderAt(
      prefs({
        days: [6], // Friday
        intervalMinutes: 60,
        startMinutes: 8 * 60,
        endMinutes: 12 * 60,
      }),
      now,
    );
    expect(next?.getHours()).toBe(10);
    expect(next?.getMinutes()).toBe(0);
    expect(next?.getDate()).toBe(4);
  });

  it('rolls to the next selected weekday when today is exhausted', () => {
    const now = new Date(2026, 11, 4, 22, 0, 0); // Friday evening
    const next = nextReminderAt(
      prefs({
        days: [2], // Monday
        intervalMinutes: 60,
        startMinutes: 8 * 60,
        endMinutes: 9 * 60,
      }),
      now,
    );
    expect(next?.getDay()).toBe(1);
    expect(next?.getHours()).toBe(8);
  });
});
