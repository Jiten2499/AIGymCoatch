import { View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { AppTextInput } from '../../../components/ui/AppTextInput';
import type { ProgramExercise, WorkoutSet } from '../../fitness/types';
import { formatRepsLabel } from '../workoutDayFormat';

type SetTrackerProps = {
  logged: WorkoutSet[];
  target: ProgramExercise | null;
  currentSet: number;
  weightDraft: string;
  onWeightChange: (value: string) => void;
  isTimed: boolean;
  durationDraft: string;
  onDurationChange: (value: string) => void;
};

export function SetTracker({
  logged,
  target,
  currentSet,
  weightDraft,
  onWeightChange,
  isTimed,
  durationDraft,
  onDurationChange,
}: SetTrackerProps) {
  const theme = useTheme();
  const { t } = useTranslation();
  const total = Math.max(target?.sets ?? logged.length + 1, 1);
  const rows = Array.from({ length: total }, (_, index) => index + 1);
  const targetLabel = isTimed
    ? target?.targetDurationSeconds
      ? `${target.targetDurationSeconds}s`
      : t('journey.durationLabel')
    : formatRepsLabel(target?.targetReps) ?? t('journey.repsLabel');

  return (
    <AppCard style={{ backgroundColor: theme.colors.surfaceMuted, borderColor: theme.colors.border, gap: theme.spacing.sm, padding: theme.spacing.md }}>
      <View style={{ gap: 2 }}>
        <AppText variant="label">{t('journey.yourSets')}</AppText>
        <AppText tone="muted" variant="caption">
          {t('journey.tapToComplete')}
        </AppText>
      </View>
      {rows.map((setNumber) => {
        const loggedSet = logged.find((item) => item.setNumber === setNumber);
        const completed = Boolean(loggedSet?.completed);
        const current = !completed && setNumber === currentSet;
        const status = completed ? t('journey.setCompleted') : current ? targetLabel : targetLabel;
        return (
          <View
            key={setNumber}
            style={{
              alignItems: 'center',
              backgroundColor: current ? theme.colors.surface : 'transparent',
              borderRadius: theme.radius.md,
              flexDirection: 'row',
              gap: theme.spacing.sm,
              minHeight: theme.control.minTouch,
              opacity: completed || current ? 1 : 0.55,
              paddingVertical: theme.spacing.xs,
            }}
          >
            <View
              style={{
                alignItems: 'center',
                backgroundColor: completed ? theme.colors.accent : theme.colors.border,
                borderRadius: theme.radius.pill,
                height: 32,
                justifyContent: 'center',
                width: 32,
              }}
            >
              <AppText style={{ color: completed ? theme.colors.onAccent : theme.colors.text }} variant="caption">
                {completed ? '✓' : String(setNumber)}
              </AppText>
            </View>
            <View style={{ flex: 1, gap: 1 }}>
              <AppText variant="label">{t('journey.setNumber', { number: setNumber })}</AppText>
              <AppText tone="muted" variant="caption">
                {status}
              </AppText>
            </View>
            {current ? (
              <AppTextInput
                accessibilityLabel={isTimed ? t('journey.durationLabel') : t('journey.weightLabel')}
                keyboardType="decimal-pad"
                onChangeText={isTimed ? onDurationChange : onWeightChange}
                placeholder={isTimed ? 'sec' : 'kg'}
                style={{
                  backgroundColor: theme.colors.background,
                  borderRadius: theme.radius.sm,
                  minHeight: 40,
                  minWidth: 72,
                  paddingHorizontal: theme.spacing.sm,
                  textAlign: 'center',
                }}
                value={isTimed ? durationDraft : weightDraft}
              />
            ) : (
              <View style={{ backgroundColor: theme.colors.surface, borderRadius: theme.radius.sm, minWidth: 72, paddingHorizontal: theme.spacing.sm, paddingVertical: theme.spacing.sm }}>
                <AppText tone="muted" variant="caption" style={{ textAlign: 'center' }}>
                  {loggedSet?.weight != null ? `${loggedSet.weight} kg` : loggedSet?.durationSeconds != null ? `${loggedSet.durationSeconds}s` : '—'}
                </AppText>
              </View>
            )}
          </View>
        );
      })}
    </AppCard>
  );
}
