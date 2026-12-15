import { useTranslation } from 'react-i18next';
import { View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppButton } from '../../../components/ui/AppButton';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { muscleGroupById } from '../../muscles/catalog';
import type { MuscleWorkoutExercise, MuscleWorkoutPreview } from '../api/muscleWorkout.api';

type Props = {
  preview: MuscleWorkoutPreview;
  saving: boolean;
  onChange: (exercises: MuscleWorkoutExercise[]) => void;
  onRegenerate: () => void;
  onSave: () => void;
  onStart: () => void;
};

export function MuscleWorkoutPreviewCard({ preview, saving, onChange, onRegenerate, onSave, onStart }: Props) {
  const theme = useTheme();
  const { t } = useTranslation();
  const muscles = preview.targetMuscles.map((id) => t(`muscleWorkout.muscle.${id}`, { defaultValue: muscleGroupById(id)?.displayName ?? id })).join(', ');

  return (
    <View style={{ gap: theme.spacing.md }}>
      <AppText accessibilityRole="header" variant="title">{preview.title}</AppText>
      {preview.description ? <AppText tone="muted">{preview.description}</AppText> : null}
      <AppText tone="muted">{muscles}</AppText>
      <AppText tone="muted">{t(`journey.goalType.${preview.goal}`)} · {t(`journey.fitnessLevel.${preview.level}`)} · {t('muscleWorkout.minutes', { count: preview.durationMinutes })}</AppText>
      {preview.warning ? <AppText tone="accent">{preview.warning}</AppText> : null}
      {preview.exercises.map((exercise, index) => {
        const change = (patch: Partial<MuscleWorkoutExercise>) => onChange(preview.exercises.map((item, itemIndex) => itemIndex === index ? { ...item, ...patch } : item));
        const detail = exercise.reps != null
          ? t('muscleWorkout.prescription', { sets: exercise.sets, reps: exercise.reps, rest: exercise.restSeconds })
          : t('muscleWorkout.timed', { sets: exercise.sets, seconds: exercise.durationSeconds ?? 0, rest: exercise.restSeconds });
        return (
          <AppCard key={exercise.exerciseId} style={{ gap: theme.spacing.xs }}>
            <AppText variant="label">{exercise.name}</AppText>
            <AppText tone="muted">{exercise.muscleGroup}{exercise.primaryMatch ? '' : ` · ${t('muscleWorkout.secondary')}`}</AppText>
            <AppText>{detail}</AppText>
            {exercise.notes ? <AppText tone="muted">{exercise.notes}</AppText> : null}
            <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: theme.spacing.sm }}>
              <AppButton label={t('muscleWorkout.moreSets')} onPress={() => change({ sets: Math.min(8, exercise.sets + 1) })} variant="secondary" />
              <AppButton label={t('muscleWorkout.fewerSets')} onPress={() => change({ sets: Math.max(1, exercise.sets - 1) })} variant="secondary" />
              {exercise.reps != null ? <AppButton label={t('muscleWorkout.moreReps')} onPress={() => change({ reps: Math.min(30, exercise.reps! + 1) })} variant="secondary" /> : null}
              {exercise.reps != null ? <AppButton label={t('muscleWorkout.fewerReps')} onPress={() => change({ reps: Math.max(1, exercise.reps! - 1) })} variant="secondary" /> : null}
              <AppButton label={t('muscleWorkout.remove')} onPress={() => onChange(preview.exercises.filter((_, itemIndex) => itemIndex !== index))} variant="secondary" />
            </View>
          </AppCard>
        );
      })}
      <AppButton label={t('muscleWorkout.regenerate')} onPress={onRegenerate} variant="secondary" />
      <AppButton disabled={saving || preview.exercises.length === 0} label={t('muscleWorkout.save')} loading={saving} onPress={onSave} />
      <AppButton disabled={saving || preview.exercises.length === 0} label={t('muscleWorkout.start')} onPress={onStart} variant="secondary" />
    </View>
  );
}
