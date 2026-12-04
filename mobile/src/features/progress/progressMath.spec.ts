import { describe, expect, it } from '@jest/globals';
import {
  averageDurationMinutes,
  buildInsights,
  calculateBmi,
  classifyRecord,
  formatRecordPerformance,
  programProgressStats,
  totalDurationSeconds,
  weeklyActivityMarks,
  weightTrend,
} from './progressMath';
import type { Measurement, PersonalRecord, WorkoutProgram, WorkoutSession } from '../fitness/types';

function program(days: { id: string; dayNumber: number; restDay: boolean }[]): WorkoutProgram {
  return {
    id: 'p1',
    name: 'Test',
    description: null,
    goalType: 'FatLoss',
    difficulty: 'Beginner',
    durationWeeks: 1,
    frequencyPerWeek: 3,
    status: 'Active',
    isOwnedByUser: true,
    days: days.map((day) => ({ ...day, name: `Day ${day.dayNumber}`, description: null, exercises: [] })),
  };
}

function session(partial: Partial<WorkoutSession> & { id: string }): WorkoutSession {
  return {
    workoutProgramId: 'p1',
    workoutProgramDayId: null,
    startedAt: null,
    completedAt: null,
    status: 'Completed',
    durationSeconds: null,
    notes: null,
    exercises: [],
    ...partial,
  };
}

describe('progressMath', () => {
  it('computes program completion without dividing by zero', () => {
    const empty = program([]);
    expect(programProgressStats(empty, []).percent).toBeNull();
    expect(programProgressStats(empty, []).total).toBe(0);

    const plan = program([
      { id: 'd1', dayNumber: 1, restDay: false },
      { id: 'd2', dayNumber: 2, restDay: true },
      { id: 'd3', dayNumber: 3, restDay: false },
    ]);
    const stats = programProgressStats(plan, [
      session({ id: 's1', workoutProgramDayId: 'd1', status: 'Completed' }),
      session({ id: 's2', workoutProgramDayId: 'd3', status: 'InProgress' }),
    ]);
    expect(stats.completed).toBe(1);
    expect(stats.total).toBe(2);
    expect(stats.percent).toBe(50);
    expect(stats.remainingDays).toBe(1);
  });

  it('sums duration only from valid completed sessions', () => {
    const sessions = [
      session({ id: 's1', status: 'Completed', durationSeconds: 600 }),
      session({ id: 's2', status: 'Completed', durationSeconds: 0 }),
      session({ id: 's3', status: 'InProgress', durationSeconds: 900 }),
      session({ id: 's4', status: 'Completed', durationSeconds: 300 }),
    ];
    expect(totalDurationSeconds(sessions)).toBe(900);
    expect(averageDurationMinutes(sessions)).toBe(8);
  });

  it('marks weekly activity without treating future days as missed', () => {
    const monday = new Date(2026, 11, 7, 12, 0, 0); // Monday
    const marks = weeklyActivityMarks([
      session({ id: 's1', completedAt: '2026-12-07T10:00:00', status: 'Completed' }),
      session({ id: 's2', completedAt: '2026-12-08T10:00:00', status: 'Completed' }),
    ], monday);
    expect(marks[0].completed).toBe(true);
    expect(marks[1].completed).toBe(true);
    expect(marks[2].isFuture).toBe(true);
    expect(marks[2].completed).toBe(false);
  });

  it('builds weight trend only with two or more weigh-ins', () => {
    const one: Measurement[] = [
      { id: 'm1', unitSystem: 'Metric', measurementDate: '2026-12-01', weight: 72, bodyFatPercentage: null, chest: null, waist: null, hip: null, arm: null, thigh: null, notes: null },
    ];
    expect(weightTrend(one)).toBeNull();
    const two: Measurement[] = [
      ...one,
      { id: 'm2', unitSystem: 'Metric', measurementDate: '2026-12-20', weight: 70, bodyFatPercentage: null, chest: null, waist: null, hip: null, arm: null, thigh: null, notes: null },
    ];
    const trend = weightTrend(two, 'month');
    expect(trend?.latest).toBe(70);
    expect(trend?.delta).toBe(-2);
  });

  it('formats personal records by performance type', () => {
    const strength: PersonalRecord = { exerciseId: '1', exerciseName: 'Press', maxWeight: 8, maxReps: 1, maxDurationSeconds: null, maxDistance: null, estimatedOneRepMax: null };
    expect(classifyRecord(strength)).toBe('strength');
    expect(formatRecordPerformance(strength)).toBe('8 × 1');

    const isometric: PersonalRecord = { exerciseId: '2', exerciseName: 'Plank', maxWeight: null, maxReps: null, maxDurationSeconds: 60, maxDistance: null, estimatedOneRepMax: null };
    expect(formatRecordPerformance(isometric)).toBe('1 min');

    const cardio: PersonalRecord = { exerciseId: '3', exerciseName: 'Run', maxWeight: null, maxReps: null, maxDurationSeconds: 600, maxDistance: 2, estimatedOneRepMax: null };
    expect(formatRecordPerformance(cardio)).toBe('2 km · 10 min');
  });

  it('calculates BMI only with height and weight', () => {
    expect(calculateBmi(null, 170)).toBeNull();
    expect(calculateBmi(70, 175)).toBe(22.9);
  });

  it('builds insights from actual data only', () => {
    expect(buildInsights({ weeklyWorkouts: 0, monthlyWorkouts: 0, streakDays: 0, weight: null, recordCount: 0, programPercent: null })).toEqual([]);
    expect(buildInsights({ weeklyWorkouts: 4, monthlyWorkouts: 6, streakDays: 4, weight: null, recordCount: 1, programPercent: 60 }).map((item) => item.id)).toEqual(['weekly', 'streak', 'records']);
  });
});
