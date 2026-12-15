import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useEffect, useRef } from 'react';
import { useTranslation } from 'react-i18next';
import { KeyboardAvoidingView, Platform, ScrollView, View, type ScrollViewInstance } from 'react-native';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppButton } from '../../../components/ui/AppButton';
import { AppText } from '../../../components/ui/AppText';
import { featureCodes, isFeatureEnabled } from '../../../constants/access';
import { errorText } from '../../../services/api/problem';
import { useWorkspaceFeatures } from '../../licensing/api/featureQuery';
import { useAiFeatureGate } from '../../licensing/useAiFeatureGate';
import { AssessmentFooter, AssessmentProgress } from '../AssessmentChrome';
import { NutritionHabitsStep } from '../steps/NutritionHabitsStep';
import { NutritionLifestyleStep } from '../steps/NutritionLifestyleStep';
import { NutritionRestrictionsStep } from '../steps/NutritionRestrictionsStep';
import { NutritionReviewStep } from '../steps/NutritionReviewStep';
import { NutritionStep } from '../steps/NutritionStep';
import { useAssessmentWizard } from '../useAssessmentWizard';
import { nutritionStepIds } from '../wizard';

type Props = NativeStackScreenProps<AppStackParamList, 'NutritionAssessment'>;

export function NutritionAssessmentScreen({ navigation }: Props) {
  const theme = useTheme();
  const { t } = useTranslation();
  const features = useWorkspaceFeatures();
  const canGenerate = isFeatureEnabled(features.data, featureCodes.aiNutrition);
  const aiGate = useAiFeatureGate(featureCodes.aiNutrition, { title: t('nutrition.aiTitle'), message: t('nutrition.aiRequiresSubscription') });
  const scrollRef = useRef<ScrollViewInstance>(null);
  const wizard = useAssessmentWizard({
    flow: 'nutrition',
    steps: nutritionStepIds,
    navigation,
  });

  useEffect(() => {
    scrollRef.current?.scrollTo({ y: 0, animated: true });
  }, [wizard.step]);

  if (wizard.done) {
    return (
      <View style={{ flex: 1, gap: theme.spacing.lg, justifyContent: 'center', padding: theme.spacing.xl }}>
        <AppText variant="display">{t('assessment.nutritionSuccessTitle')}</AppText>
        <AppText tone="muted">{t('assessment.nutritionSuccessBody')}</AppText>
        {canGenerate || aiGate.locked ? (
          <AppButton label={t('nutrition.aiTitle')} onPress={aiGate.guard(() => navigation.navigate('AiNutrition'))} />
        ) : (
          <AppText tone="muted">{t('journey.featureDisabled')}</AppText>
        )}
        <AppButton label={t('assessment.done')} onPress={() => navigation.navigate('FitnessAssessmentIntro')} variant="secondary" />
        {aiGate.dialog}
      </View>
    );
  }

  return (
    <ScreenState error={wizard.assessment.isError ? errorText(wizard.assessment.error, t('common.offline')) : null} loading={!wizard.hydrated} onRetry={() => void wizard.assessment.refetch()}>
      <KeyboardAvoidingView behavior={Platform.OS === 'ios' ? 'padding' : undefined} style={{ flex: 1 }}>
        <ScrollView contentContainerStyle={{ gap: theme.spacing.lg, padding: theme.spacing.xl, paddingBottom: theme.spacing.xxxl }} keyboardShouldPersistTaps="handled" ref={scrollRef}>
          <AssessmentProgress step={wizard.step} steps={nutritionStepIds} titleKey="assessment.nutritionCardTitle" />
          {wizard.save.isError ? <AppText accessibilityRole="alert" tone="danger">{errorText(wizard.save.error, t('assessment.saveFailed'))}</AppText> : null}
          {wizard.issues[0] ? <AppText accessibilityRole="alert" tone="danger">{t(wizard.issues[0].message)}</AppText> : null}
          {wizard.step === 'diet' ? <NutritionStep {...wizard.editor} /> : null}
          {wizard.step === 'habits' ? <NutritionHabitsStep {...wizard.editor} /> : null}
          {wizard.step === 'restrictions' ? <NutritionRestrictionsStep {...wizard.editor} /> : null}
          {wizard.step === 'lifestyle' ? <NutritionLifestyleStep {...wizard.editor} /> : null}
          {wizard.step === 'review' ? <NutritionReviewStep {...wizard.editor} onEdit={(next) => { wizard.setReturnToReview(true); wizard.setStep(next); }} /> : null}
        </ScrollView>
        <AssessmentFooter
          canGoBack={nutritionStepIds.indexOf(wizard.step as typeof nutritionStepIds[number]) > 0}
          isReview={wizard.step === 'review'}
          loading={wizard.save.isPending}
          onBack={() => wizard.setStep(nutritionStepIds[Math.max(0, nutritionStepIds.indexOf(wizard.step as typeof nutritionStepIds[number]) - 1)] ?? 'diet')}
          onNext={wizard.goForward}
          returnToReview={wizard.returnToReview}
        />
      </KeyboardAvoidingView>
    </ScreenState>
  );
}
