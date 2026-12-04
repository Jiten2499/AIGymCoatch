import type { Measurement, PersonalRecord, ProgramDay, WorkoutProgram, WorkoutSession } from '../fitness/types';
import { completedDayIds } from '../plan/planModel';

export type ProgressRange = 'week' | 'month' | 'quarter';
export type ProgressTab = 'overview' | 'workouts' | 'body' | 'records';

const rangeDays: Record<ProgressRange, number> = { week: 7, month: 30, quarter: 90 };

export function completedSessions(sessions: WorkoutSession[]): WorkoutSession[] {
  return sessions.filter((session) => session.status === 'Completed');
}

export function eligibleProgramDays(program: WorkoutProgram): ProgramDay[] {
  return program.days.filter((day) => !day.restDay);
}

export type ProgramProgressStats = {
  completed: number;
  total: number;
  percent: number | null;
  remainingDays: number;
  currentDay: number | null;
};

/** Completion = completed eligible days / total eligible scheduled days. Null percent when total is 0. */
export function programProgressStats(program: WorkoutProgram, sessions: WorkoutSession[]): ProgramProgressStats {
  const eligible = eligibleProgramDays(program);
  const done = completedDayIds(program, sessions);
  const completed = eligible.filter((day) => done.has(day.id)).length;
  const total = eligible.length;
  const next = eligible.find((day) => !done.has(day.id));
  return {
    completed,
    total,
    percent: total > 0 ? Math.round((completed / total) * 100) : null,
    remainingDays: Math.max(0, total - completed),
    currentDay: next?.dayNumber ?? (total > 0 ? eligible[eligible.length - 1]?.dayNumber ?? null : null),
  };
}

export function totalDurationSeconds(sessions: WorkoutSession[]): number {
  return completedSessions(sessions).reduce((sum, session) => {
    const value = session.durationSeconds;
    return sum + (typeof value === 'number' && value > 0 ? value : 0);
  }, 0);
}

export function averageDurationMinutes(sessions: WorkoutSession[]): number | null {
  const completed = completedSessions(sessions).filter((session) => (session.durationSeconds ?? 0) > 0);
  if (completed.length === 0) {
    return null;
  }
  const total = totalDurationSeconds(completed);
  return Math.round(total / completed.length / 60);
}

export function sessionDateKey(session: WorkoutSession): string | null {
  const raw = session.completedAt ?? session.startedAt;
  if (!raw) {
    return null;
  }
  return raw.slice(0, 10);
}

export type WeekDayMark = {
  key: string;
  label: string;
  completed: boolean;
  isToday: boolean;
  isFuture: boolean;
};

/** Local Mon–Sun week markers. Rest days are not marked missed—only completed vs not. */
export function weeklyActivityMarks(sessions: WorkoutSession[], now = new Date()): WeekDayMark[] {
  const labels = ['M', 'T', 'W', 'T', 'F', 'S', 'S'];
  const start = startOfLocalWeek(now);
  const completed = new Set(
    completedSessions(sessions)
      .map(sessionDateKey)
      .filter((value): value is string => Boolean(value)),
  );
  const todayKey = localDateKey(now);
  return labels.map((label, index) => {
    const day = new Date(start);
    day.setDate(start.getDate() + index);
    const key = localDateKey(day);
    return {
      key,
      label,
      completed: completed.has(key),
      isToday: key === todayKey,
      isFuture: key > todayKey,
    };
  });
}

export function startOfLocalWeek(date: Date): Date {
  const day = new Date(date.getFullYear(), date.getMonth(), date.getDate());
  const weekday = day.getDay(); // 0 Sun
  const offset = weekday === 0 ? -6 : 1 - weekday;
  day.setDate(day.getDate() + offset);
  return day;
}

export function localDateKey(date: Date): string {
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${year}-${month}-${day}`;
}

export function filterSessionsByRange(sessions: WorkoutSession[], range: ProgressRange, now = new Date()): WorkoutSession[] {
  const cutoff = new Date(now);
  cutoff.setHours(0, 0, 0, 0);
  cutoff.setDate(cutoff.getDate() - (rangeDays[range] - 1));
  const cutoffKey = localDateKey(cutoff);
  return completedSessions(sessions).filter((session) => {
    const key = sessionDateKey(session);
    return key != null && key >= cutoffKey;
  });
}

export function weeklyWorkoutCounts(sessions: WorkoutSession[], weeks = 8, now = new Date()): { label: string; count: number }[] {
  const result: { label: string; count: number }[] = [];
  for (let index = weeks - 1; index >= 0; index -= 1) {
    const anchor = new Date(now);
    anchor.setDate(now.getDate() - index * 7);
    const start = startOfLocalWeek(anchor);
    const end = new Date(start);
    end.setDate(start.getDate() + 6);
    const startKey = localDateKey(start);
    const endKey = localDateKey(end);
    const count = completedSessions(sessions).filter((session) => {
      const key = sessionDateKey(session);
      return key != null && key >= startKey && key <= endKey;
    }).length;
    result.push({ label: `${start.getMonth() + 1}/${start.getDate()}`, count });
  }
  return result;
}

export type WeightTrend = {
  latest: number;
  previous: number;
  delta: number;
  percent: number;
  unitLabel: string;
};

export function weightTrend(measurements: Measurement[], range: ProgressRange = 'month'): WeightTrend | null {
  const weights = measurements
    .filter((item) => item.weight != null && Number.isFinite(item.weight))
    .map((item) => ({ date: item.measurementDate.slice(0, 10), weight: item.weight as number, unitSystem: item.unitSystem }))
    .sort((left, right) => left.date.localeCompare(right.date));
  if (weights.length < 2) {
    return null;
  }
  const latest = weights[weights.length - 1];
  const cutoff = shiftDays(latest.date, -(rangeDays[range] - 1));
  const baseline = [...weights].reverse().find((item) => item.date <= cutoff) ?? weights[0];
  if (baseline.date === latest.date && weights.length >= 2) {
    const previous = weights[weights.length - 2];
    const delta = latest.weight - previous.weight;
    return {
      latest: latest.weight,
      previous: previous.weight,
      delta,
      percent: previous.weight === 0 ? 0 : (delta / previous.weight) * 100,
      unitLabel: latest.unitSystem === 'Imperial' ? 'lb' : 'kg',
    };
  }
  const delta = latest.weight - baseline.weight;
  return {
    latest: latest.weight,
    previous: baseline.weight,
    delta,
    percent: baseline.weight === 0 ? 0 : (delta / baseline.weight) * 100,
    unitLabel: latest.unitSystem === 'Imperial' ? 'lb' : 'kg',
  };
}

export function weightSeries(measurements: Measurement[], range: ProgressRange = 'month'): { date: string; weight: number }[] {
  const weights = measurements
    .filter((item) => item.weight != null && Number.isFinite(item.weight))
    .map((item) => ({ date: item.measurementDate.slice(0, 10), weight: item.weight as number }))
    .sort((left, right) => left.date.localeCompare(right.date));
  if (weights.length === 0) {
    return [];
  }
  const latestDate = weights[weights.length - 1].date;
  const cutoff = shiftDays(latestDate, -(rangeDays[range] - 1));
  return weights.filter((item) => item.date >= cutoff);
}

function shiftDays(isoDate: string, delta: number): string {
  const [year, month, day] = isoDate.split('-').map(Number);
  const date = new Date(year, month - 1, day);
  date.setDate(date.getDate() + delta);
  return localDateKey(date);
}

/** BMI from measured weight + profile height. Null when inputs are incomplete. */
export function calculateBmi(weight: number | null | undefined, heightCm: number | null | undefined, unitSystem: 'Metric' | 'Imperial' = 'Metric'): number | null {
  if (weight == null || heightCm == null || weight <= 0 || heightCm <= 0) {
    return null;
  }
  const kg = unitSystem === 'Imperial' ? weight * 0.45359237 : weight;
  const metres = unitSystem === 'Imperial' ? heightCm * 0.0254 : heightCm / 100;
  if (metres <= 0) {
    return null;
  }
  return Math.round((kg / (metres * metres)) * 10) / 10;
}

export type RecordKind = 'strength' | 'bodyweight' | 'isometric' | 'cardio' | 'unknown';

export function classifyRecord(record: PersonalRecord): RecordKind {
  if (record.maxDistance != null && record.maxDistance > 0) {
    return 'cardio';
  }
  if (record.maxDurationSeconds != null && record.maxDurationSeconds > 0 && record.maxWeight == null && record.maxReps == null) {
    return 'isometric';
  }
  if (record.maxWeight != null && record.maxWeight > 0) {
    return 'strength';
  }
  if (record.maxReps != null && record.maxReps > 0) {
    return 'bodyweight';
  }
  if (record.maxDurationSeconds != null && record.maxDurationSeconds > 0) {
    return 'isometric';
  }
  return 'unknown';
}

export function formatRecordPerformance(record: PersonalRecord): string | null {
  const kind = classifyRecord(record);
  if (kind === 'strength' && record.maxWeight != null) {
    return record.maxReps != null ? `${trimNumber(record.maxWeight)} × ${record.maxReps}` : `${trimNumber(record.maxWeight)}`;
  }
  if (kind === 'bodyweight' && record.maxReps != null) {
    return `${record.maxReps} reps`;
  }
  if (kind === 'isometric' && record.maxDurationSeconds != null) {
    return formatDuration(record.maxDurationSeconds);
  }
  if (kind === 'cardio') {
    const parts: string[] = [];
    if (record.maxDistance != null) {
      parts.push(`${trimNumber(record.maxDistance)} km`);
    }
    if (record.maxDurationSeconds != null) {
      parts.push(formatDuration(record.maxDurationSeconds));
    }
    return parts.length > 0 ? parts.join(' · ') : null;
  }
  return null;
}

export function formatDuration(seconds: number): string {
  if (seconds < 60) {
    return `${Math.round(seconds)} sec`;
  }
  const minutes = Math.floor(seconds / 60);
  const rem = Math.round(seconds % 60);
  return rem > 0 ? `${minutes} min ${rem} sec` : `${minutes} min`;
}

export function trimNumber(value: number): string {
  const rounded = Math.round(value * 10) / 10;
  return Number.isInteger(rounded) ? String(rounded) : rounded.toFixed(1);
}

export type ProgressInsight = {
  id: string;
  messageKey: string;
  params?: Record<string, string | number>;
};

export function buildInsights(input: {
  weeklyWorkouts: number;
  monthlyWorkouts: number;
  streakDays: number;
  weight: WeightTrend | null;
  recordCount: number;
  programPercent: number | null;
}): ProgressInsight[] {
  const insights: ProgressInsight[] = [];
  if (input.weeklyWorkouts > 0) {
    insights.push({ id: 'weekly', messageKey: 'journey.insightWeekly', params: { count: input.weeklyWorkouts } });
  }
  if (input.streakDays >= 2) {
    insights.push({ id: 'streak', messageKey: 'journey.insightStreak', params: { count: input.streakDays } });
  }
  if (input.weight && input.weight.delta !== 0) {
    insights.push({
      id: 'weight',
      messageKey: input.weight.delta < 0 ? 'journey.insightWeightDown' : 'journey.insightWeightUp',
      params: { value: trimNumber(Math.abs(input.weight.delta)), unit: input.weight.unitLabel },
    });
  }
  if (input.recordCount > 0) {
    insights.push({ id: 'records', messageKey: 'journey.insightRecords', params: { count: input.recordCount } });
  }
  if (input.programPercent != null && input.programPercent >= 50) {
    insights.push({ id: 'program', messageKey: 'journey.insightProgram', params: { percent: input.programPercent } });
  }
  return insights.slice(0, 3);
}

export function metricDelta(measurements: Measurement[], field: keyof Pick<Measurement, 'weight' | 'waist' | 'chest' | 'hip' | 'arm' | 'thigh' | 'bodyFatPercentage'>): number | null {
  const values = measurements
    .slice()
    .sort((left, right) => left.measurementDate.localeCompare(right.measurementDate))
    .map((item) => item[field])
    .filter((value): value is number => value != null && Number.isFinite(value));
  if (values.length < 2) {
    return null;
  }
  return values[values.length - 1] - values[0];
}
