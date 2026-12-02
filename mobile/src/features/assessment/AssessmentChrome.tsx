import { useTranslation } from 'react-i18next';
import { useWindowDimensions, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { useTheme } from '../../app/providers/ThemeProvider';
import { AppButton } from '../../components/ui/AppButton';
import { AppText } from '../../components/ui/AppText';

type AssessmentProgressProps = {
  step: string;
  steps: readonly string[];
  titleKey: string;
};

export function AssessmentProgress({ step, steps, titleKey }: AssessmentProgressProps) {
  const theme = useTheme();
  const { t } = useTranslation();
  const { width } = useWindowDimensions();
  const index = Math.max(0, steps.indexOf(step));
  const percent = Math.round(((index + 1) / steps.length) * 100);
  const compact = width < 720;
  return (
    <View accessibilityRole="progressbar" accessibilityValue={{ min: 0, max: 100, now: percent }} style={{ gap: theme.spacing.sm }}>
      <AppText tone="muted" variant="caption">{t(titleKey)}</AppText>
      <AppText tone="muted" variant="caption">{t('assessment.stepCount', { current: index + 1, total: steps.length })}</AppText>
      <AppText accessibilityLiveRegion="polite" variant="title">{t(`assessment.wizard.${step}`)}</AppText>
      <View style={{ backgroundColor: theme.colors.border, borderRadius: theme.radius.pill, height: 8, overflow: 'hidden' }}>
        <View style={{ backgroundColor: theme.colors.accent, height: 8, width: `${percent}%` as `${number}%` }} />
      </View>
      <AppText tone="accent" variant="caption">{t('assessment.progress', { percent })}</AppText>
      {compact ? null : (
        <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: theme.spacing.sm }}>
          {steps.map((item, itemIndex) => (
            <AppText key={item} tone={itemIndex === index ? 'accent' : 'muted'} variant="caption">
              {t(`assessment.wizard.${item}`)}
            </AppText>
          ))}
        </View>
      )}
    </View>
  );
}

type AssessmentFooterProps = {
  canGoBack: boolean;
  loading: boolean;
  returnToReview: boolean;
  isReview: boolean;
  onBack: () => void;
  onNext: () => void;
};

export function AssessmentFooter({ canGoBack, loading, returnToReview, isReview, onBack, onNext }: AssessmentFooterProps) {
  const theme = useTheme();
  const { t } = useTranslation();
  const insets = useSafeAreaInsets();
  const label = returnToReview ? t('assessment.backToReview') : isReview ? t('assessment.complete') : t('assessment.continue');
  return (
    <View style={{ backgroundColor: theme.colors.background, borderTopColor: theme.colors.border, borderTopWidth: 1, flexDirection: 'row', gap: theme.spacing.sm, padding: theme.spacing.lg, paddingBottom: Math.max(insets.bottom, theme.spacing.lg) }}>
      {canGoBack ? <View style={{ flex: 1 }}><AppButton label={t('assessment.previous')} onPress={onBack} variant="secondary" /></View> : null}
      <View style={{ flex: 1.4 }}>
        <AppButton label={label} loading={loading} onPress={onNext} />
      </View>
    </View>
  );
}
