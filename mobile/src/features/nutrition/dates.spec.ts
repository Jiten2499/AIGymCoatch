import { describe, expect, it } from '@jest/globals';
import { addDays, isCalendarDate, localDate } from './dates';

describe('nutrition dates', () => {
  it('shifts calendar days in local time without UTC day skips', () => {
    expect(addDays('2026-12-04', -1)).toBe('2026-12-03');
    expect(addDays('2026-12-03', 1)).toBe('2026-12-04');
    expect(addDays('2026-12-01', -1)).toBe('2026-11-30');
    expect(addDays('2026-12-31', 1)).toBe('2027-01-01');
  });

  it('formats the local calendar date', () => {
    expect(localDate(new Date(2026, 11, 4))).toBe('2026-12-04');
    expect(isCalendarDate('2026-12-04')).toBe(true);
    expect(isCalendarDate('2026-13-40')).toBe(false);
  });
});
