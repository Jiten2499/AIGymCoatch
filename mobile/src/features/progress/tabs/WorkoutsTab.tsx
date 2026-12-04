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
import type { WorkoutProgram, WorkoutSession } from '../../fitness/types';
import { ProgressEmptyState } from '../components/ProgressEmptyState';
import { WeeklyActivityIndicator } from '../components/WeeklyActivityIndicator';
import { WorkoutHistoryCard } from '../components/WorkoutHistoryCard';
import { completedSessions, totalDurationSeconds, weeklyActivityMarks } from '../progressMath';

type Props = {
  sessions: WorkoutSession[];
  sessionTotalCount: number;
  program: WorkoutProgram | null;
};

export function WorkoutsTab({ sessions, sessionTotalCount, program }: Props) {
  const theme = useTheme();
  const { t, i18n } = useTranslation();
  const navigation = useNavigation<NativeStackNavigationProp<AppStackParamList>>();
  const completed = useMemo(() => completedSessions(sessions), [sessions]);
  const totalMinutes = Math.round(totalDurationSeconds(completed) / 60);
  const weekDays = useMemo(() => weeklyActivityMarks(sessions), [sessions]);

  if (sessionTotalCount === 0) {
    return (
      <AppCard>
        <ProgressEmptyState
          actionLabel={program ? t('journey.openCalendar') : t('journey.openCoach')}
          body={t('journey.noWorkoutsBody')}
          onAction={() => {
            if (program) {
              navigation.navigate('PlanCalendar', { programId: program.id });
            } else {
              navigation.navigate('AiCoach');
            }
          }}
          title={t('journey.noWorkoutsTitle')}
        />
      </AppCard>
    );
  }

  return (
    <View style={{ gap: theme.spacing.lg }}>
      <AppCard>
        <View style={{ flexDirection: 'row', gap: theme.spacing.sm }}>
          <Metric label={t('journey.completedWorkouts')} value={String(completed.length)} />
          <Metric label={t('journey.workoutTime')} value={t('journey.minutesShort', { count: totalMinutes })} />
        </View>
      </AppCard>
      <AppCard>
        <AppText variant="label">{t('journey.thisWeek')}</AppText>
        <WeeklyActivityIndicator days={weekDays} />
      </AppCard>
      <View style={{ gap: theme.spacing.sm }}>
        <AppText variant="label">{t('journey.recent')}</AppText>
        {completed.slice(0, 6).map((session) => (
          <WorkoutHistoryCard
            key={session.id}
            locale={i18n.language}
            onPress={() => navigation.navigate('SessionDetail', { sessionId: session.id })}
            session={session}
          />
        ))}
      </View>
      <AppButton label={t('journey.historyTitle')} onPress={() => navigation.navigate('WorkoutHistory')} variant="secondary" />
      {program ? (
        <AppButton label={t('journey.openCalendar')} onPress={() => navigation.navigate('PlanCalendar', { programId: program.id })} variant="secondary" />
      ) : null}
    </View>
  );
}

function Metric({ label, value }: { label: string; value: string }) {
  const theme = useTheme();
  return (
    <View style={{ backgroundColor: theme.colors.surfaceMuted, borderRadius: theme.radius.md, flex: 1, gap: 2, padding: theme.spacing.md }}>
      <AppText style={{ fontWeight: '700' }} variant="title">{value}</AppText>
      <AppText tone="muted" variant="caption">{label}</AppText>
    </View>
  );
}
