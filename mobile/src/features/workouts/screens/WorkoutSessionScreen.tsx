import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Alert, KeyboardAvoidingView, Platform, Pressable, ScrollView, View } from 'react-native';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { FeatureGate } from '../../../components/access/FeatureGate';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppText } from '../../../components/ui/AppText';
import { featureCodes } from '../../../constants/access';
import { errorText } from '../../../services/api/problem';
import { useAddSet, useCompleteSession, useExercise, useProgram, useSession } from '../../fitness/api/queries';
import { ScenePhoto } from '../../plan/heroes';
import { ActiveWorkoutFooter } from '../active/ActiveWorkoutFooter';
import { ActiveWorkoutHeader } from '../active/ActiveWorkoutHeader';
import { CoachTipCard } from '../active/CoachTipCard';
import { PrescriptionStrip } from '../active/PrescriptionStrip';
import { RestTimerCard } from '../active/RestTimerCard';
import { SetTracker } from '../active/SetTracker';
import { dayLabel, optionalDecimal, optionalInt, resolveTarget, workoutProgress } from '../active/sessionHelpers';
import { useRestTimer } from '../active/useRestTimer';
import { ExerciseVideoPlayer } from '../components/ExerciseVideoPlayer';
import { formatRepsLabel, formatSetsLabel } from '../workoutDayFormat';

type Props = NativeStackScreenProps<AppStackParamList, 'WorkoutSession'>;

export function WorkoutSessionScreen({ navigation, route }: Props) {
  const theme = useTheme();
  const { t } = useTranslation();
  const session = useSession(route.params.sessionId);
  const program = useProgram(session.data?.workoutProgramId ?? '');
  const addSet = useAddSet(route.params.sessionId);
  const complete = useCompleteSession();
  const [index, setIndex] = useState(0);
  const [formError, setFormError] = useState<string | null>(null);
  const [weightDraft, setWeightDraft] = useState('');
  const [durationDraft, setDurationDraft] = useState('');
  const rest = useRestTimer();

  const exercises = session.data?.exercises ?? [];
  const current = exercises[index] ?? null;
  const exercise = useExercise(current?.exerciseId ?? '');
  const target = useMemo(
    () => resolveTarget(session.data, program.data, current?.exerciseId),
    [session.data, program.data, current?.exerciseId],
  );
  const logged = current?.sets.length ?? 0;
  const targetSets = target?.sets ?? null;
  const currentSetNumber = Math.min(logged + 1, targetSets ?? logged + 1);
  const isTimed = (target?.targetDurationSeconds ?? 0) > 0;
  const allSetsDone = targetSets != null ? logged >= targetSets : logged > 0;
  const exerciseCount = exercises.length;

  const targetSetsByExercise = useMemo(() => {
    const map = new Map<string, number>();
    const day = program.data?.days.find((item) => item.id === session.data?.workoutProgramDayId);
    day?.exercises.forEach((item) => map.set(item.exerciseId, item.sets ?? 1));
    return map;
  }, [program.data, session.data?.workoutProgramDayId]);

  const progress = workoutProgress(exercises, index, targetSetsByExercise);

  useEffect(() => {
    const lastWeight = current?.sets.slice().reverse().find((set) => set.weight != null)?.weight;
    const seed = lastWeight ?? target?.targetWeight ?? null;
    setWeightDraft(seed != null ? String(seed) : '');
    setDurationDraft(target?.targetDurationSeconds != null ? String(target.targetDurationSeconds) : '');
    setFormError(null);
  }, [current?.id, target?.targetWeight, target?.targetDurationSeconds]);

  useEffect(() => {
    navigation.setOptions?.({
      title: t('journey.sessionTitle').toUpperCase(),
      headerRight: () => null,
      headerLeft: () => (
        <Pressable
          accessibilityLabel={t('journey.exitWorkout')}
          accessibilityRole="button"
          hitSlop={8}
          onPress={() => {
            Alert.alert(t('journey.pauseWorkoutTitle'), t('journey.pauseWorkoutBody'), [
              { text: t('journey.resumeWorkout'), style: 'cancel' },
              { text: t('journey.saveAndExit'), onPress: () => navigation.goBack() },
              {
                text: t('journey.endWorkout'),
                style: 'destructive',
                onPress: () => {
                  complete.mutate(route.params.sessionId, {
                    onSuccess: () => navigation.replace('WorkoutSummary', { sessionId: route.params.sessionId }),
                  });
                },
              },
            ]);
          }}
          style={{ paddingHorizontal: 8 }}
        >
          <AppText>‹ {t('journey.exitWorkout')}</AppText>
        </Pressable>
      ),
    });
  }, [complete, navigation, route.params.sessionId, t]);

  const completeSet = () => {
    if (!current || rest.active) {
      return;
    }
    const weightValue = optionalDecimal(weightDraft);
    const durationValue = optionalInt(durationDraft);
    const resolvedReps = isTimed ? null : target?.targetReps ?? null;
    const resolvedWeight = isTimed ? null : weightValue === 'invalid' ? 'invalid' : weightValue;
    const resolvedDuration = isTimed
      ? durationValue === 'invalid'
        ? 'invalid'
        : durationValue ?? target?.targetDurationSeconds ?? null
      : null;

    if (resolvedWeight === 'invalid' || resolvedDuration === 'invalid') {
      setFormError(t('journey.invalidNumber'));
      return;
    }
    if (resolvedReps == null && resolvedWeight == null && resolvedDuration == null) {
      setFormError(t('journey.needValue'));
      return;
    }
    setFormError(null);
    addSet.mutate(
      {
        sessionExerciseId: current.id,
        body: {
          reps: resolvedReps,
          weight: resolvedWeight,
          durationSeconds: resolvedDuration,
          distance: null,
          rpe: null,
          completed: true,
        },
      },
      {
        onSuccess: () => {
          const nextLogged = logged + 1;
          const finishedExercise = targetSets != null && nextLogged >= targetSets;
          if (target?.restSeconds) {
            rest.start(target.restSeconds);
          }
          if (finishedExercise && index < exerciseCount - 1 && !target?.restSeconds) {
            setIndex(index + 1);
          }
        },
      },
    );
  };

  return (
    <FeatureGate code={featureCodes.workoutPlans}>
      <ScreenState
        error={session.isError ? errorText(session.error, t('common.offline')) : null}
        loading={session.isLoading}
        onRetry={() => void session.refetch()}
      >
        <KeyboardAvoidingView behavior={Platform.OS === 'ios' ? 'padding' : undefined} style={{ flex: 1 }}>
          <View style={{ flex: 1 }}>
            <ScrollView
              contentContainerStyle={{ gap: theme.spacing.md, padding: theme.spacing.xl, paddingBottom: theme.spacing.xxxl }}
              keyboardShouldPersistTaps="handled"
            >
              <ActiveWorkoutHeader
                current={Math.min(index + 1, Math.max(exerciseCount, 1))}
                label={dayLabel(program.data, session.data)}
                progress={progress}
                total={Math.max(exerciseCount, 1)}
              />

              <View style={{ gap: theme.spacing.xs }}>
                <AppText variant="title">{exercise.data?.name ?? t('journey.sessionTitle')}</AppText>
                <AppText tone="muted" variant="caption">
                  {[exercise.data?.muscleGroup, exercise.data?.exerciseType].filter(Boolean).join(' · ')}
                </AppText>
                {(targetSets || target?.targetReps || target?.restSeconds) && (
                  <AppText tone="muted" variant="caption">
                    {[
                      formatSetsLabel(targetSets),
                      isTimed ? null : formatRepsLabel(target?.targetReps),
                      target?.restSeconds ? `${target.restSeconds} sec rest` : null,
                    ]
                      .filter(Boolean)
                      .join(' · ')}
                  </AppText>
                )}
              </View>

              {exercise.data?.media?.videoAvailable ? (
                <ExerciseVideoPlayer height={160} media={exercise.data.media} />
              ) : (
                <ScenePhoto
                  height={160}
                  label={`${exercise.data?.name ?? ''} ${exercise.data?.muscleGroup ?? ''}`}
                  onPress={current ? () => navigation.navigate('ExerciseDetail', { exerciseId: current.exerciseId }) : undefined}
                />
              )}
              <Pressable
                accessibilityLabel={t('journey.guide')}
                accessibilityRole="button"
                onPress={current ? () => navigation.navigate('ExerciseDetail', { exerciseId: current.exerciseId }) : undefined}
              >
                <AppText tone="accent" variant="caption">
                  {t('journey.exerciseDemo')}
                </AppText>
                <AppText tone="muted" variant="caption">
                  {t('journey.tapReplayDemo')}
                </AppText>
              </Pressable>

              <PrescriptionStrip target={target} />

              {rest.active ? (
                <RestTimerCard
                  nextLabel={t('journey.nextSetLabel', {
                    number: Math.min(currentSetNumber, targetSets ?? currentSetNumber),
                    reps: target?.targetReps ?? '—',
                  })}
                  paused={rest.paused}
                  remaining={rest.remaining}
                  onAdd15={() => rest.addSeconds(15)}
                  onSkip={rest.skip}
                  onTogglePause={rest.togglePause}
                />
              ) : null}

              {current ? (
                <SetTracker
                  currentSet={currentSetNumber}
                  durationDraft={durationDraft}
                  isTimed={isTimed}
                  logged={current.sets}
                  target={target}
                  weightDraft={weightDraft}
                  onDurationChange={setDurationDraft}
                  onWeightChange={setWeightDraft}
                />
              ) : null}

              <CoachTipCard instructions={exercise.data?.instructions} notes={target?.notes ?? current?.notes} />

              {formError ? (
                <AppText accessibilityRole="alert" tone="danger">
                  {formError}
                </AppText>
              ) : null}
              {addSet.isError ? (
                <AppText accessibilityRole="alert" tone="danger">
                  {errorText(addSet.error, t('common.offline'))}
                </AppText>
              ) : null}
              {complete.isError ? (
                <AppText accessibilityRole="alert" tone="danger">
                  {errorText(complete.error, t('common.offline'))}
                </AppText>
              ) : null}
            </ScrollView>

            <ActiveWorkoutFooter
              allSetsDone={allSetsDone}
              canGoNext={index < exerciseCount - 1}
              canGoPrevious={index > 0}
              finishLoading={complete.isPending}
              isLastExercise={index >= exerciseCount - 1}
              loading={addSet.isPending}
              resting={rest.active}
              setNumber={currentSetNumber}
              onCompleteSet={completeSet}
              onFinish={() => {
                complete.mutate(route.params.sessionId, {
                  onSuccess: () => navigation.replace('WorkoutSummary', { sessionId: route.params.sessionId }),
                });
              }}
              onNext={() => {
                rest.skip();
                setIndex((value) => Math.min(value + 1, exerciseCount - 1));
              }}
              onPrevious={() => {
                rest.skip();
                setIndex((value) => Math.max(value - 1, 0));
              }}
            />
          </View>
        </KeyboardAvoidingView>
      </ScreenState>
    </FeatureGate>
  );
}
