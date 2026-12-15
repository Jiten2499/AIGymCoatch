import { useTranslation } from 'react-i18next';
import { ActivityIndicator, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppButton } from '../../../components/ui/AppButton';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { AiSparkIcon } from '../../../components/ui/AiSparkIcon';

function SkeletonBlock({ height }: { height: number }) {
  const theme = useTheme();
  return <View style={{ backgroundColor: theme.colors.surfaceMuted, borderRadius: theme.radius.md, height }} />;
}

export function WorkoutReviewLoading() {
  const theme = useTheme();
  const { t } = useTranslation();
  return (
    <View accessibilityLabel={t('workoutReview.loading')} accessibilityRole="progressbar" style={{ gap: theme.spacing.md }}>
      <AppText tone="muted">{t('workoutReview.loading')}</AppText>
      <AppCard><SkeletonBlock height={24} /><SkeletonBlock height={16} /></AppCard>
      <AppCard><SkeletonBlock height={72} /><SkeletonBlock height={48} /></AppCard>
      <AppCard><SkeletonBlock height={96} /></AppCard>
    </View>
  );
}

export function WorkoutReviewGenerating() {
  const theme = useTheme();
  const { t } = useTranslation();
  return (
    <AppCard accessibilityLabel={t('workoutReview.generatingTitle')} accessibilityLiveRegion="polite" style={{ alignItems: 'center', gap: theme.spacing.md, paddingVertical: theme.spacing.xl }}>
      <ActivityIndicator color={theme.colors.accent} size="large" />
      <AppText style={{ textAlign: 'center' }} variant="title">{t('workoutReview.generatingTitle')}</AppText>
      <AppText style={{ textAlign: 'center' }} tone="muted">{t('workoutReview.generatingBody')}</AppText>
    </AppCard>
  );
}

export function WorkoutReviewFailed({ onRetry }: { onRetry: () => void }) {
  const theme = useTheme();
  const { t } = useTranslation();
  return (
    <AppCard accessibilityRole="alert" style={{ gap: theme.spacing.md }}>
      <AppText variant="title">{t('workoutReview.failedTitle')}</AppText>
      <AppText tone="muted">{t('workoutReview.failedBody')}</AppText>
      <AppButton label={t('common.retry')} onPress={onRetry} />
    </AppCard>
  );
}

export function WorkoutReviewNotGenerated({ onGenerate }: { onGenerate: () => void }) {
  const theme = useTheme();
  const { t } = useTranslation();
  return (
    <AppCard style={{ gap: theme.spacing.md }}>
      <AppText variant="title">{t('workoutReview.notGeneratedTitle')}</AppText>
      <AppText tone="muted">{t('workoutReview.notGeneratedBody')}</AppText>
      <AppButton icon={(color) => <AiSparkIcon color={color} />} label={t('workoutReview.generate')} onPress={onGenerate} />
    </AppCard>
  );
}

export function WorkoutReviewNoWorkout() {
  const theme = useTheme();
  const { t } = useTranslation();
  return (
    <AppCard style={{ gap: theme.spacing.sm }}>
      <AppText variant="title">{t('workoutReview.noWorkoutTitle')}</AppText>
      <AppText tone="muted">{t('workoutReview.noWorkoutBody')}</AppText>
    </AppCard>
  );
}

export function WorkoutReviewError({ message, onRetry }: { message: string; onRetry: () => void }) {
  const theme = useTheme();
  const { t } = useTranslation();
  return (
    <AppCard accessibilityRole="alert" style={{ gap: theme.spacing.md }}>
      <AppText variant="title">{t('common.errorTitle')}</AppText>
      <AppText tone="muted">{message}</AppText>
      <AppButton label={t('common.retry')} onPress={onRetry} />
    </AppCard>
  );
}
