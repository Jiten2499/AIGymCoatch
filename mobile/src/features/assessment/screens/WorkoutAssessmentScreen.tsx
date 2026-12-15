import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useEffect, useRef } from 'react';
import { useTranslation } from 'react-i18next';
import { KeyboardAvoidingView, Platform, ScrollView, View, type ScrollViewInstance } from 'react-native';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppButton } from '../../../components/ui/AppButton';
import { AiSparkIcon } from '../../../components/ui/AiSparkIcon';
import { AppText } from '../../../components/ui/AppText';
import { featureCodes, isFeatureEnabled } from '../../../constants/access';
import { errorText } from '../../../services/api/problem';
import { useWorkspaceFeatures } from '../../licensing/api/featureQuery';
import { useWorkoutGenerateGate } from '../../plan/useWorkoutGenerateGate';
import { AssessmentFooter, AssessmentProgress } from '../AssessmentChrome';
import { BodyStep } from '../steps/BodyStep';
import { GoalsStep } from '../steps/GoalsStep';
import { HealthStep } from '../steps/HealthStep';
import { LifestyleStep } from '../steps/LifestyleStep';
import { WorkoutReviewStep } from '../steps/WorkoutReviewStep';
import { useAssessmentWizard } from '../useAssessmentWizard';
import { workoutStepIds } from '../wizard';

type Props = NativeStackScreenProps<AppStackParamList, 'WorkoutAssessment'>;

export function WorkoutAssessmentScreen({ navigation }: Props) {
  const theme = useTheme();
  const { t } = useTranslation();
  const features = useWorkspaceFeatures();
  const canGenerate = isFeatureEnabled(features.data, featureCodes.aiWorkoutGeneration);
  const generateGate = useWorkoutGenerateGate();
  const scrollRef = useRef<ScrollViewInstance>(null);
  const wizard = useAssessmentWizard({
    flow: 'workout',
    steps: workoutStepIds,
    navigation,
    onCompleteNavigate: () => navigation.navigate(canGenerate ? 'PlanGenerate' : 'FitnessAssessmentIntro'),
  });

  useEffect(() => {
    scrollRef.current?.scrollTo({ y: 0, animated: true });
  }, [wizard.step]);

  if (wizard.done) {
    return (
      <View style={{ flex: 1, gap: theme.spacing.lg, justifyContent: 'center', padding: theme.spacing.xl }}>
        <AppText variant="display">{t('assessment.workoutSuccessTitle')}</AppText>
        <AppText tone="muted">{t('assessment.workoutSuccessBody')}</AppText>
        <AppButton icon={(color) => <AiSparkIcon color={color} />} label={t('journey.generateAi')} onPress={generateGate.openGenerate} />
        <AppButton label={t('assessment.done')} onPress={() => navigation.navigate('FitnessAssessmentIntro')} variant="secondary" />
        {generateGate.dialog}
      </View>
    );
  }

  return (
    <ScreenState error={wizard.assessment.isError ? errorText(wizard.assessment.error, t('common.offline')) : null} loading={!wizard.hydrated} onRetry={() => void wizard.assessment.refetch()}>
      <KeyboardAvoidingView behavior={Platform.OS === 'ios' ? 'padding' : undefined} style={{ flex: 1 }}>
        <ScrollView contentContainerStyle={{ gap: theme.spacing.lg, padding: theme.spacing.xl, paddingBottom: theme.spacing.xxxl }} keyboardShouldPersistTaps="handled" ref={scrollRef}>
          <AssessmentProgress step={wizard.step} steps={workoutStepIds} titleKey="assessment.workoutCardTitle" />
          {wizard.save.isError ? <AppText accessibilityRole="alert" tone="danger">{errorText(wizard.save.error, t('assessment.saveFailed'))}</AppText> : null}
          {wizard.issues[0] ? <AppText accessibilityRole="alert" tone="danger">{t(wizard.issues[0].message)}</AppText> : null}
          {wizard.step === 'goals' ? <GoalsStep {...wizard.editor} /> : null}
          {wizard.step === 'body' ? <BodyStep {...wizard.editor} /> : null}
          {wizard.step === 'activity' ? <LifestyleStep {...wizard.editor} /> : null}
          {wizard.step === 'training' ? <HealthStep {...wizard.editor} /> : null}
          {wizard.step === 'review' ? <WorkoutReviewStep {...wizard.editor} onEdit={(next) => { wizard.setReturnToReview(true); wizard.setStep(next); }} /> : null}
        </ScrollView>
        <AssessmentFooter
          canGoBack={workoutStepIds.indexOf(wizard.step as typeof workoutStepIds[number]) > 0}
          isReview={wizard.step === 'review'}
          loading={wizard.save.isPending}
          onBack={() => wizard.setStep(workoutStepIds[Math.max(0, workoutStepIds.indexOf(wizard.step as typeof workoutStepIds[number]) - 1)] ?? 'goals')}
          onNext={wizard.goForward}
          returnToReview={wizard.returnToReview}
        />
      </KeyboardAvoidingView>
    </ScreenState>
  );
}
