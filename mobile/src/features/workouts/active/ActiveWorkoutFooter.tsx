import { Pressable, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { useTranslation } from 'react-i18next';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';

type ActiveWorkoutFooterProps = {
  setNumber: number;
  loading?: boolean;
  resting?: boolean;
  canGoPrevious: boolean;
  canGoNext: boolean;
  isLastExercise: boolean;
  allSetsDone: boolean;
  finishLoading?: boolean;
  onCompleteSet: () => void;
  onPrevious: () => void;
  onNext: () => void;
  onFinish: () => void;
};

export function ActiveWorkoutFooter({
  setNumber,
  loading = false,
  resting = false,
  canGoPrevious,
  canGoNext,
  isLastExercise,
  allSetsDone,
  finishLoading = false,
  onCompleteSet,
  onPrevious,
  onNext,
  onFinish,
}: ActiveWorkoutFooterProps) {
  const theme = useTheme();
  const { t } = useTranslation();
  const insets = useSafeAreaInsets();
  const showFinish = allSetsDone && isLastExercise;
  const primaryLabel = showFinish
    ? t('journey.finish')
    : allSetsDone
      ? t('journey.nextExercise')
      : t('journey.completeSet', { number: setNumber });
  const primaryHint = showFinish || allSetsDone ? undefined : t('journey.completeSetHint');
  const primaryAction = showFinish ? onFinish : allSetsDone ? onNext : onCompleteSet;
  const primaryLoading = showFinish ? finishLoading : loading;
  const primaryDisabled = resting || primaryLoading;

  return (
    <View
      style={{
        backgroundColor: theme.colors.background,
        borderTopColor: theme.colors.border,
        borderTopWidth: 1,
        gap: theme.spacing.sm,
        paddingHorizontal: theme.spacing.xl,
        paddingTop: theme.spacing.sm + 2,
        paddingBottom: Math.max(insets.bottom, theme.spacing.md),
      }}
    >
      <Pressable
        accessibilityLabel={primaryLabel}
        accessibilityRole="button"
        accessibilityState={{ busy: primaryLoading, disabled: primaryDisabled }}
        disabled={primaryDisabled}
        onPress={primaryAction}
        style={{
          alignItems: 'center',
          backgroundColor: theme.colors.accent,
          borderRadius: theme.radius.lg,
          gap: 1,
          minHeight: theme.control.minTouch + 8,
          opacity: primaryDisabled ? 0.6 : 1,
          justifyContent: 'center',
          paddingHorizontal: theme.spacing.lg,
          paddingVertical: theme.spacing.md,
        }}
      >
        <AppText style={{ color: theme.colors.onAccent }} variant="label">
          {primaryLoading ? t('common.loading') : primaryLabel.toUpperCase()}
        </AppText>
        {primaryHint ? (
          <AppText style={{ color: theme.colors.onAccent, opacity: 0.8 }} variant="caption">
            {primaryHint}
          </AppText>
        ) : null}
      </Pressable>
      <View style={{ alignItems: 'center', flexDirection: 'row', justifyContent: 'space-between' }}>
        <Pressable accessibilityLabel={t('journey.previousExercise')} accessibilityRole="button" disabled={!canGoPrevious} hitSlop={8} onPress={onPrevious} style={{ minHeight: 44, justifyContent: 'center', opacity: canGoPrevious ? 1 : 0.35 }}>
          <AppText tone="muted">‹ {t('journey.previous')}</AppText>
        </Pressable>
        <Pressable accessibilityLabel={t('journey.nextExercise')} accessibilityRole="button" disabled={!canGoNext} hitSlop={8} onPress={onNext} style={{ minHeight: 44, justifyContent: 'center', opacity: canGoNext ? 1 : 0.35 }}>
          <AppText tone="accent">{t('journey.nextExercise')} ›</AppText>
        </Pressable>
      </View>
    </View>
  );
}
