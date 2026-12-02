import { Pressable, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { useTranslation } from 'react-i18next';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';

type StickyWorkoutCtaProps = {
  loading?: boolean;
  minutes: number;
  exerciseCount: number;
  onPress: () => void;
};

export function StickyWorkoutCta({ loading = false, minutes, exerciseCount, onPress }: StickyWorkoutCtaProps) {
  const theme = useTheme();
  const { t } = useTranslation();
  const insets = useSafeAreaInsets();
  const summary = t('journey.startWorkoutSummary', { minutes, count: exerciseCount });

  return (
    <View
      style={{
        backgroundColor: theme.colors.background,
        borderTopColor: theme.colors.border,
        borderTopWidth: 1,
        paddingHorizontal: theme.spacing.xl,
        paddingTop: theme.spacing.sm + 2,
        paddingBottom: Math.max(insets.bottom, theme.spacing.md),
      }}
    >
      <Pressable
        accessibilityLabel={t('journey.startWorkout')}
        accessibilityRole="button"
        accessibilityState={{ busy: loading, disabled: loading }}
        disabled={loading}
        onPress={onPress}
        style={{
          alignItems: 'center',
          backgroundColor: theme.colors.accent,
          borderRadius: theme.radius.lg,
          gap: 1,
          minHeight: theme.control.minTouch + 4,
          opacity: loading ? 0.7 : 1,
          justifyContent: 'center',
          paddingHorizontal: theme.spacing.lg,
          paddingVertical: theme.spacing.sm + 2,
        }}
      >
        <AppText style={{ color: theme.colors.onAccent }} variant="label">
          {loading ? t('common.loading') : t('journey.startWorkoutCta')}
        </AppText>
        <AppText style={{ color: theme.colors.onAccent, opacity: 0.8 }} variant="caption">
          {summary}
        </AppText>
      </Pressable>
    </View>
  );
}
