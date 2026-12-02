import { useState } from 'react';
import { Pressable, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { useExercise } from '../../fitness/api/queries';
import type { ProgramExercise } from '../../fitness/types';
import { formatNoteLine, parseExerciseNote } from '../workoutDayFormat';
import { ExerciseMetrics } from './ExerciseMetrics';
import { ExerciseVideoPlayer } from './ExerciseVideoPlayer';
import { MuscleGroupThumbnail } from './MuscleGroupThumbnail';

type DayExerciseCardProps = {
  exercise: ProgramExercise;
  index: number;
  onOpen: () => void;
};

export function DayExerciseCard({ exercise, index, onOpen }: DayExerciseCardProps) {
  const theme = useTheme();
  const { t } = useTranslation();
  const detail = useExercise(exercise.exerciseId);
  const [expanded, setExpanded] = useState(false);
  const name = detail.data?.name ?? t('common.loading');
  const muscle = detail.data?.muscleGroup?.trim() || null;
  const { rpe, tip } = parseExerciseNote(exercise.notes);
  const noteLine = formatNoteLine(rpe, tip);
  const description = detail.data?.description?.trim() || null;
  const canExpand = Boolean(description);
  const number = String(index).padStart(2, '0');
  const category = (muscle ?? 'Exercise').toUpperCase();
  const media = detail.data?.media ?? exercise.media ?? null;

  return (
    <AppCard
      style={{
        backgroundColor: theme.colors.surfaceMuted,
        borderColor: theme.colors.border,
        gap: theme.spacing.sm - 2,
        paddingHorizontal: theme.spacing.md,
        paddingVertical: theme.spacing.sm + 2,
      }}
    >
      <View style={{ flexDirection: 'row', gap: theme.spacing.sm + 2 }}>
        {media?.videoAvailable ? (
          <Pressable accessibilityRole="button" onPress={onOpen}>
            <ExerciseVideoPlayer compact height={68} media={media} />
          </Pressable>
        ) : (
          <MuscleGroupThumbnail exercise={detail.data ?? null} label={muscle} />
        )}
        <View style={{ flex: 1, gap: 1, justifyContent: 'center', minHeight: 64 }}>
          <AppText tone="accent" variant="caption">
            {number} · {category}
          </AppText>
          <AppText variant="label">{name}</AppText>
          {muscle ? (
            <AppText tone="muted" variant="caption">
              {t('journey.targetMuscle', { muscle })}
            </AppText>
          ) : null}
          <Pressable accessibilityRole="button" hitSlop={8} onPress={onOpen} style={{ marginTop: 2, minHeight: 28, justifyContent: 'center' }}>
            <AppText tone="accent" variant="caption">
              {t('journey.viewDemonstration')}
            </AppText>
          </Pressable>
        </View>
      </View>

      <ExerciseMetrics exercise={exercise} />

      {noteLine ? (
        <AppText numberOfLines={expanded ? undefined : 2} tone="muted" variant="caption" style={{ marginTop: -2 }}>
          {noteLine}
        </AppText>
      ) : null}

      {canExpand ? (
        <Pressable accessibilityRole="button" hitSlop={8} onPress={() => setExpanded((value) => !value)} style={{ minHeight: 28, justifyContent: 'center' }}>
          <AppText tone="accent" variant="caption">
            {expanded ? t('journey.hideExerciseDetails') : t('journey.showExerciseDetails')}
          </AppText>
        </Pressable>
      ) : null}

      {expanded && description ? (
        <AppText tone="muted" variant="caption">
          {description}
        </AppText>
      ) : null}
    </AppCard>
  );
}
