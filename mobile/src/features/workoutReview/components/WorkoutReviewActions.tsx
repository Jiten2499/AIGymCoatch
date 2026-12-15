import { useTranslation } from 'react-i18next';
import { View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppButton } from '../../../components/ui/AppButton';
import { AppText } from '../../../components/ui/AppText';

type Props = {
  onViewDetails: () => void;
  onPlanNext: () => void;
  onRegenerate?: () => void;
  regenerateFailed?: boolean;
};

export function WorkoutReviewActions({ onViewDetails, onPlanNext, onRegenerate, regenerateFailed }: Props) {
  const theme = useTheme();
  const { t } = useTranslation();
  return (
    <View style={{ gap: theme.spacing.sm }}>
      {regenerateFailed ? <AppText accessibilityRole="alert" tone="danger">{t('workoutReview.regenerateFailed')}</AppText> : null}
      <AppButton label={t('workoutReview.viewDetails')} onPress={onViewDetails} variant="secondary" />
      <AppButton label={t('workoutReview.planNext')} onPress={onPlanNext} />
      {onRegenerate ? <AppButton label={t('workoutReview.regenerate')} onPress={onRegenerate} variant="secondary" /> : null}
    </View>
  );
}
