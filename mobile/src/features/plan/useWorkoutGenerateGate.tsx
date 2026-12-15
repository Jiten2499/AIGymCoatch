import { useNavigation } from '@react-navigation/native';
import type { NativeStackNavigationProp } from '@react-navigation/native-stack';
import type { ReactElement } from 'react';
import { useTranslation } from 'react-i18next';
import type { AppStackParamList } from '../../app/navigation/types';
import { featureCodes } from '../../constants/access';
import { useAiFeatureGate } from '../licensing/useAiFeatureGate';

/** "Generate workout plan" stays visible; personal workspaces without the feature get the subscription dialog. */
export function useWorkoutGenerateGate(): { openGenerate: () => void; dialog: ReactElement } {
  const { t } = useTranslation();
  const navigation = useNavigation<NativeStackNavigationProp<AppStackParamList>>();
  const gate = useAiFeatureGate(featureCodes.aiWorkoutGeneration, {
    title: t('journey.generateWorkoutPlan'),
    message: t('journey.generateRequiresSubscription'),
  });
  return { openGenerate: gate.guard(() => navigation.navigate('PlanGenerate')), dialog: gate.dialog };
}
