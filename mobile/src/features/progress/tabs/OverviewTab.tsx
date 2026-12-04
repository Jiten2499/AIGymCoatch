import type { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { useNavigation } from '@react-navigation/native';
import { useMemo } from 'react';
import { useTranslation } from 'react-i18next';
import { View } from 'react-native';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppButton } from '../../../components/ui/AppButton';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import type { Measurement, MemberDashboard, WorkoutProgram, WorkoutSession } from '../../fitness/types';
import { ProgramProgressCard } from '../components/ProgramProgressCard';
import { WeightProgressCard } from '../components/WeightProgressCard';
import { WorkoutConsistencyCard } from '../components/WorkoutConsistencyCard';
import {
  programProgressStats,
  trimNumber,
  weeklyActivityMarks,
  weightSeries,
  weightTrend,
} from '../progressMath';

type Props = {
  dashboard: MemberDashboard | undefined;
  program: WorkoutProgram | null;
  sessions: WorkoutSession[];
  sessionTotalCount: number;
  measurements: Measurement[];
};

export function OverviewTab({
  dashboard,
  program,
  sessions,
  sessionTotalCount,
  measurements,
}: Props) {
  const theme = useTheme();
  const { t } = useTranslation();
  const navigation = useNavigation<NativeStackNavigationProp<AppStackParamList>>();

  const programStats = useMemo(
    () => (program ? programProgressStats(program, sessions) : null),
    [program, sessions],
  );
  const weekDays = useMemo(() => weeklyActivityMarks(sessions), [sessions]);
  const trend = useMemo(() => weightTrend(measurements, 'quarter'), [measurements]);
  const points = useMemo(() => weightSeries(measurements, 'quarter'), [measurements]);
  const latestWeight = useMemo(() => {
    const weights = measurements
      .filter((item) => item.weight != null)
      .sort((left, right) => left.measurementDate.localeCompare(right.measurementDate));
    return weights[weights.length - 1] ?? null;
  }, [measurements]);
  const tip = useMemo(() => {
    if ((dashboard?.weeklyWorkouts ?? 0) > 0) {
      return t('journey.insightWeekly', { count: dashboard?.weeklyWorkouts ?? 0 });
    }
    if ((dashboard?.streakDays ?? 0) >= 2) {
      return t('journey.insightStreak', { count: dashboard?.streakDays ?? 0 });
    }
    if (trend && trend.delta !== 0) {
      return trend.delta < 0
        ? t('journey.insightWeightDown', { value: trimNumber(Math.abs(trend.delta)), unit: trend.unitLabel })
        : t('journey.insightWeightUp', { value: trimNumber(Math.abs(trend.delta)), unit: trend.unitLabel });
    }
    return null;
  }, [dashboard?.streakDays, dashboard?.weeklyWorkouts, t, trend]);

  return (
    <View style={{ gap: theme.spacing.lg }}>
      <ProgramProgressCard
        completed={programStats?.completed ?? 0}
        name={program?.name ?? null}
        onChooseProgram={() => navigation.navigate('AiCoach')}
        onOpenCalendar={() => {
          if (program) {
            navigation.navigate('PlanCalendar', { programId: program.id });
          }
        }}
        percent={programStats?.percent ?? null}
        remainingDays={programStats?.remainingDays ?? 0}
        total={programStats?.total ?? 0}
      />
      <WorkoutConsistencyCard
        monthlyWorkouts={dashboard?.monthlyWorkouts ?? 0}
        streakDays={dashboard?.streakDays ?? 0}
        totalWorkouts={sessionTotalCount}
        weekDays={weekDays}
      />
      <WeightProgressCard
        latestWeight={latestWeight?.weight ?? null}
        onAddWeight={() => navigation.navigate('Measurements')}
        points={points}
        simple
        trend={trend}
        unitLabel={latestWeight?.unitSystem === 'Imperial' ? 'lb' : 'kg'}
      />
      {tip ? (
        <AppCard>
          <AppText variant="label">{t('journey.insights')}</AppText>
          <AppText>{tip}</AppText>
        </AppCard>
      ) : null}
      <View style={{ gap: theme.spacing.sm }}>
        <AppButton label={t('journey.measurements')} onPress={() => navigation.navigate('Measurements')} variant="secondary" />
        <AppButton label={t('journey.historyTitle')} onPress={() => navigation.navigate('WorkoutHistory')} variant="secondary" />
      </View>
    </View>
  );
}
