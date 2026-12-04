import { useFocusEffect } from '@react-navigation/native';
import { useCallback, useEffect, useMemo, useState } from 'react';
import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useTranslation } from 'react-i18next';
import { Pressable, ScrollView, View } from 'react-native';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { FeatureGate } from '../../../components/access/FeatureGate';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppButton } from '../../../components/ui/AppButton';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { featureCodes } from '../../../constants/access';
import { errorText } from '../../../services/api/problem';
import { useExercise, useProgram, useStartProgram } from '../../fitness/api/queries';
import type { ProgramDay, ProgramExercise } from '../../fitness/types';
import { OWN_PLAN_MEMBER_ID } from '../../trainers/planEditStore';
import { DayExerciseCard } from '../components/DayExerciseCard';
import { StickyWorkoutCta } from '../components/StickyWorkoutCta';
import { WorkoutDayHeader } from '../components/WorkoutDayHeader';
import { estimateDayMinutes } from '../workoutDayFormat';

type Props = NativeStackScreenProps<AppStackParamList, 'WorkoutDay'>;

const PREVIEW_COUNT = 4;

export function WorkoutDayScreen({ navigation, route }: Props) {
  const theme = useTheme();
  const { t } = useTranslation();
  const program = useProgram(route.params.programId);
  const start = useStartProgram();
  const dayNumber = route.params.dayNumber;
  const day = useMemo(() => {
    const days = program.data?.days ?? [];
    if (dayNumber != null) {
      return days.find((item) => item.dayNumber === dayNumber) ?? null;
    }
    return days.find((item) => item.id === route.params.dayId) ?? null;
  }, [dayNumber, program.data?.days, route.params.dayId]);
  const [showAll, setShowAll] = useState(false);
  const canEdit = Boolean(program.data?.isOwnedByUser && day && !day.restDay);

  useEffect(() => {
    if (day && route.params.dayNumber == null) {
      navigation.setParams({ dayNumber: day.dayNumber });
    }
  }, [day, navigation, route.params.dayNumber]);

  useFocusEffect(
    useCallback(() => {
      void program.refetch();
    }, [program.refetch]),
  );

  const startWorkout = () => {
    if (!day || day.restDay) {
      return;
    }
    start.mutate(
      { programId: route.params.programId, dayId: day.id },
      { onSuccess: (session) => navigation.navigate('WorkoutSession', { sessionId: session.id }) },
    );
  };

  const minutes = day ? estimateDayMinutes(day.exercises) : 0;

  return (
    <FeatureGate code={featureCodes.workoutPlans}>
      <ScreenState
        empty={program.isSuccess && !day}
        emptyBody={t('journey.dayMissing')}
        emptyTitle={t('journey.dayTitle')}
        error={program.isError ? errorText(program.error, t('common.offline')) : null}
        loading={program.isLoading}
        onRetry={() => void program.refetch()}
      >
        <View style={{ flex: 1 }}>
          <ScrollView contentContainerStyle={{ gap: theme.spacing.md, padding: theme.spacing.xl, paddingBottom: theme.spacing.xxxl + theme.spacing.lg }}>
            {day && program.data ? <WorkoutDayHeader day={day} program={program.data} /> : null}
            {start.isError ? (
              <AppText accessibilityRole="alert" tone="danger">
                {errorText(start.error, t('common.offline'))}
              </AppText>
            ) : null}
            {day && !day.restDay ? (
              <ExerciseList
                day={day}
                showAll={showAll}
                onShowAll={() => setShowAll(true)}
                onOpen={(exerciseId) => navigation.navigate('ExerciseDetail', { exerciseId })}
              />
            ) : null}
            {canEdit && day ? (
              <AppButton
                label={t('journey.editDay')}
                onPress={() => navigation.navigate('TrainerPlanDay', { memberId: OWN_PLAN_MEMBER_ID, programId: route.params.programId, dayNumber: day.dayNumber })}
                variant="secondary"
              />
            ) : null}
          </ScrollView>
          {day && !day.restDay ? (
            <StickyWorkoutCta
              exerciseCount={day.exercises.length}
              loading={start.isPending}
              minutes={minutes}
              onPress={startWorkout}
            />
          ) : null}
        </View>
      </ScreenState>
    </FeatureGate>
  );
}

function ExerciseList({
  day,
  showAll,
  onShowAll,
  onOpen,
}: {
  day: ProgramDay;
  showAll: boolean;
  onShowAll: () => void;
  onOpen: (exerciseId: string) => void;
}) {
  const theme = useTheme();
  const { t } = useTranslation();
  const ordered = useMemo(
    () => [...day.exercises].sort((left, right) => left.sequence - right.sequence),
    [day.exercises],
  );
  const visible = showAll ? ordered : ordered.slice(0, PREVIEW_COUNT);
  const hidden = showAll ? [] : ordered.slice(PREVIEW_COUNT);

  return (
    <View style={{ gap: theme.spacing.md }}>
      <AppText variant="title">{t('journey.todaysExercises')}</AppText>
      {visible.map((exercise, index) => (
        <DayExerciseCard
          exercise={exercise}
          index={index + 1}
          key={exercise.id}
          onOpen={() => onOpen(exercise.exerciseId)}
        />
      ))}
      {hidden.length > 0 ? <MoreExercisesCard exercises={hidden} onView={onShowAll} /> : null}
    </View>
  );
}

function MoreExercisesCard({ exercises, onView }: { exercises: ProgramExercise[]; onView: () => void }) {
  const theme = useTheme();
  const { t } = useTranslation();

  return (
    <AppCard style={{ backgroundColor: theme.colors.surfaceMuted, borderColor: theme.colors.border, padding: theme.spacing.md }}>
      <View style={{ alignItems: 'center', flexDirection: 'row', gap: theme.spacing.md }}>
        <View style={{ flex: 1, gap: theme.spacing.xs }}>
          <AppText variant="label">{t('journey.moreExercises', { count: exercises.length })}</AppText>
          <View style={{ flexDirection: 'row', flexWrap: 'wrap' }}>
            {exercises.map((exercise, index) => (
              <View key={exercise.id} style={{ flexDirection: 'row' }}>
                {index > 0 ? <AppText tone="muted" variant="caption"> · </AppText> : null}
                <HiddenExerciseName exerciseId={exercise.exerciseId} />
              </View>
            ))}
          </View>
        </View>
        <Pressable accessibilityRole="button" hitSlop={8} onPress={onView}>
          <AppText tone="accent" variant="label">{t('journey.viewMore')}</AppText>
        </Pressable>
      </View>
    </AppCard>
  );
}

function HiddenExerciseName({ exerciseId }: { exerciseId: string }) {
  const { t } = useTranslation();
  const detail = useExercise(exerciseId);
  return <AppText tone="muted" variant="caption">{detail.data?.name ?? t('common.loading')}</AppText>;
}
