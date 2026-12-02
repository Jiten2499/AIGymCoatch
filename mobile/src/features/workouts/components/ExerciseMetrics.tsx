import { View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';
import type { ProgramExercise } from '../../fitness/types';
import { formatDurationLabel, formatRestLabel } from '../workoutDayFormat';

type Metric = { label: string; value: string };

function MetricPod({ label, value }: Metric) {
  const theme = useTheme();
  return (
    <View
      style={{
        backgroundColor: theme.colors.surface,
        borderRadius: theme.radius.sm,
        flex: 1,
        gap: 1,
        minWidth: 56,
        paddingHorizontal: theme.spacing.sm,
        paddingVertical: theme.spacing.xs + 2,
      }}
    >
      <AppText tone="muted" variant="caption">
        {label}
      </AppText>
      <AppText variant="label">{value}</AppText>
    </View>
  );
}

export function ExerciseMetrics({ exercise }: { exercise: ProgramExercise }) {
  const theme = useTheme();
  const metrics: Metric[] = [];

  if (exercise.sets != null && exercise.sets > 0) {
    metrics.push({ label: 'Sets', value: String(exercise.sets) });
  }

  if (exercise.targetDurationSeconds != null && exercise.targetDurationSeconds > 0) {
    metrics.push({ label: 'Duration', value: formatDurationLabel(exercise.targetDurationSeconds) });
  } else if (exercise.targetReps != null && exercise.targetReps > 0) {
    metrics.push({ label: 'Reps', value: String(exercise.targetReps) });
  }

  const rest = formatRestLabel(exercise.restSeconds);
  if (rest) {
    metrics.push({ label: 'Rest', value: rest });
  }

  if (metrics.length === 0) {
    return null;
  }

  return (
    <View style={{ flexDirection: 'row', gap: theme.spacing.xs + 2 }}>
      {metrics.map((metric) => (
        <MetricPod key={metric.label} label={metric.label} value={metric.value} />
      ))}
    </View>
  );
}
