import { describe, expect, it } from '@jest/globals';
import {
  formatDurationLabel,
  formatNoteLine,
  formatRepsLabel,
  formatRestLabel,
  formatSetsLabel,
  parseExerciseNote,
} from './workoutDayFormat';

describe('workoutDayFormat', () => {
  it('formats sets with correct grammar', () => {
    expect(formatSetsLabel(1)).toBe('1 set');
    expect(formatSetsLabel(3)).toBe('3 sets');
    expect(formatSetsLabel(0)).toBeNull();
  });

  it('formats reps with correct grammar', () => {
    expect(formatRepsLabel(1)).toBe('1 rep');
    expect(formatRepsLabel(10)).toBe('10 reps');
  });

  it('formats rest and duration consistently', () => {
    expect(formatRestLabel(30)).toBe('30 sec');
    expect(formatRestLabel(60)).toBe('60 sec');
    expect(formatRestLabel(90)).toBe('90 sec');
    expect(formatRestLabel(120)).toBe('2 min');
    expect(formatDurationLabel(45)).toBe('45 sec');
    expect(formatDurationLabel(60)).toBe('60 sec');
    expect(formatDurationLabel(180)).toBe('3 min');
  });

  it('parses RPE notes without dangling punctuation', () => {
    expect(parseExerciseNote('RPE 5 - Supinate at the top.')).toEqual({
      rpe: 'RPE 5',
      tip: 'Supinate at the top',
    });
    expect(parseExerciseNote('RPE 6')).toEqual({ rpe: 'RPE 6', tip: null });
    expect(formatNoteLine('RPE 5', 'Supinate at the top')).toBe('RPE 5 · Supinate at the top');
    expect(formatNoteLine('RPE 6', null)).toBe('RPE 6');
    expect(formatNoteLine(null, null)).toBeNull();
  });
});
