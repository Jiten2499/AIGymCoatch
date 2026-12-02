import { View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';
import type { ProgramExercise } from '../../fitness/types';
import { formatRestLabel } from '../workoutDayFormat';

function Pod({ label, value }: { label: string; value: string }) {
  const theme = useTheme();
  return (
    <View
      style={{
        backgroundColor: theme.colors.surfaceMuted,
        borderRadius: theme.radius.md,
        flex: 1,
        gap: 2,
        paddingHorizontal: theme.spacing.sm,
        paddingVertical: theme.spacing.sm,
      }}
    >
      <AppText tone="muted" variant="caption">
        {label}
      </AppText>
      <AppText variant="title">{value}</AppText>
    </View>
  );
}

export function PrescriptionStrip({ target }: { target: ProgramExercise | null }) {
  const theme = useTheme();
  if (!target) {
    return null;
  }
  const pods: { label: string; value: string }[] = [];
  if (target.sets != null && target.sets > 0) {
    pods.push({ label: 'SETS', value: String(target.sets) });
  }
  if (target.targetDurationSeconds != null && target.targetDurationSeconds > 0) {
    pods.push({ label: 'DURATION', value: formatRestLabel(target.targetDurationSeconds) ?? String(target.targetDurationSeconds) });
  } else if (target.targetReps != null && target.targetReps > 0) {
    pods.push({ label: 'REPS', value: String(target.targetReps) });
  }
  const rest = formatRestLabel(target.restSeconds);
  if (rest) {
    pods.push({ label: 'REST', value: rest.replace(' sec', 's').replace(' min', 'm') });
  }
  if (pods.length === 0) {
    return null;
  }
  return (
    <View style={{ flexDirection: 'row', gap: theme.spacing.sm }}>
      {pods.map((pod) => (
        <Pod key={pod.label} label={pod.label} value={pod.value} />
      ))}
    </View>
  );
}
