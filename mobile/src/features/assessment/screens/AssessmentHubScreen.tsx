import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useTranslation } from 'react-i18next';
import { ScrollView, View } from 'react-native';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppButton } from '../../../components/ui/AppButton';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { errorText } from '../../../services/api/problem';
import { useFitnessAssessment, useFitnessAssessmentCompletion } from '../api/assessment.queries';
import { ageYears, fromAssessment, hasSharedProfile, sectionCompleted } from '../draft';
import { lengthToDisplay, weightToDisplay } from '../units';

type Props = NativeStackScreenProps<AppStackParamList, 'FitnessAssessmentIntro'>;

export function AssessmentHubScreen({ navigation }: Props) {
  const theme = useTheme();
  const { t, i18n } = useTranslation();
  const assessment = useFitnessAssessment();
  const completion = useFitnessAssessmentCompletion();
  const draft = assessment.data ? fromAssessment(assessment.data) : null;
  const sections = sectionCompleted(assessment.data ?? completion.data);
  const loading = (assessment.isLoading || completion.isLoading) && !assessment.data && !completion.data;
  const error = assessment.isError ? assessment.error : completion.isError ? completion.error : null;
  const updated = assessment.data?.updatedAt
    ? new Date(assessment.data.updatedAt).toLocaleDateString(i18n.language)
    : null;

  return (
    <ScreenState error={error ? errorText(error, t('common.offline')) : null} loading={loading} onRetry={() => { void assessment.refetch(); void completion.refetch(); }}>
      <ScrollView contentContainerStyle={{ gap: theme.spacing.lg, padding: theme.spacing.xl }}>
        <AppText variant="display">{t('assessment.hubTitle')}</AppText>
        <AppText tone="muted">{t('assessment.hubBody')}</AppText>

        <AppCard>
          <AppText variant="label">{t('assessment.sharedProfile')}</AppText>
          {draft && hasSharedProfile(draft) ? (
            <>
              <AppText tone="muted">
                {ageYears(draft.dateOfBirth) == null ? t('assessment.missing') : t('assessment.age', { count: ageYears(draft.dateOfBirth) ?? 0 })}
                {' · '}
                {lengthToDisplay(draft.heightCm, draft.measurementUnit) || '—'}
                {draft.measurementUnit === 'Imperial' ? ' in' : ' cm'}
                {' · '}
                {weightToDisplay(draft.currentWeightKg, draft.measurementUnit) || '—'}
                {draft.measurementUnit === 'Imperial' ? ' lb' : ' kg'}
              </AppText>
              <AppButton label={t('assessment.editProfile')} onPress={() => navigation.navigate('AssessmentProfile')} variant="secondary" />
            </>
          ) : (
            <>
              <AppText tone="muted">{t('assessment.sharedProfileEmpty')}</AppText>
              <AppButton label={t('assessment.addProfile')} onPress={() => navigation.navigate('AssessmentProfile')} />
            </>
          )}
        </AppCard>

        <AssessmentTrackCard
          complete={sections.workout}
          description={t('assessment.workoutCardBody')}
          onGenerate={() => navigation.navigate('PlanGenerate')}
          onStart={() => navigation.navigate('WorkoutAssessment')}
          title={t('assessment.workoutCardTitle')}
          updated={updated}
        />

        <AssessmentTrackCard
          complete={sections.nutrition}
          description={t('assessment.nutritionCardBody')}
          onGenerate={() => navigation.navigate('AiNutrition')}
          onStart={() => navigation.navigate('NutritionAssessment')}
          title={t('assessment.nutritionCardTitle')}
          updated={updated}
        />
      </ScrollView>
    </ScreenState>
  );
}

type CardProps = {
  title: string;
  description: string;
  complete: boolean;
  updated: string | null;
  onStart: () => void;
  onGenerate: () => void;
};

function AssessmentTrackCard({ title, description, complete, updated, onStart, onGenerate }: CardProps) {
  const theme = useTheme();
  const { t } = useTranslation();
  return (
    <AppCard>
      <View style={{ gap: theme.spacing.sm }}>
        <AppText variant="title">{title}</AppText>
        <AppText tone="muted">{description}</AppText>
        <AppText tone={complete ? 'accent' : 'muted'} variant="label">
          {complete ? t('assessment.statusComplete') : t('assessment.statusIncomplete')}
        </AppText>
        {updated ? <AppText tone="muted" variant="caption">{t('assessment.lastUpdated', { date: updated })}</AppText> : null}
        <AppButton label={complete ? t('assessment.updateAssessment') : t('assessment.startAssessment')} onPress={onStart} />
        <AppButton
          label={complete ? t('assessment.generateFromAssessment') : t('assessment.completeBeforeGenerate')}
          onPress={onGenerate}
          variant="secondary"
          disabled={!complete}
        />
      </View>
    </AppCard>
  );
}
