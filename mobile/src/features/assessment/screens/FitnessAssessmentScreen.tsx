import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useEffect } from 'react';
import type { AppStackParamList } from '../../../app/navigation/types';

type Props = NativeStackScreenProps<AppStackParamList, 'FitnessAssessment'>;

/** Legacy route: open the assessment hub instead of the combined form. */
export function FitnessAssessmentScreen({ navigation }: Props) {
  useEffect(() => {
    navigation.replace('FitnessAssessmentIntro');
  }, [navigation]);
  return null;
}
