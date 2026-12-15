import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useTranslation } from 'react-i18next';
import { ScrollView, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';
import { errorText } from '../../../services/api/problem';
import { useWorkoutGenerateGate } from '../../plan/useWorkoutGenerateGate';
import { useWorkoutReviewController } from '../api/useWorkoutReview';
import { AiRecommendationsSection } from '../components/AiRecommendationsSection';
import { WorkoutAnalysisSection } from '../components/WorkoutAnalysisSection';
import { WorkoutPerformanceCard } from '../components/WorkoutPerformanceCard';
import { WorkoutReviewActions } from '../components/WorkoutReviewActions';
import { WorkoutReviewError, WorkoutReviewFailed, WorkoutReviewGenerating, WorkoutReviewLoading, WorkoutReviewNoWorkout, WorkoutReviewNotGenerated } from '../components/WorkoutReviewStates';
import { WorkoutSummaryCard } from '../components/WorkoutSummaryCard';

type Props = NativeStackScreenProps<AppStackParamList, 'WorkoutReview'>;

export function WorkoutReviewScreen({ navigation, route }: Props) {
  const theme = useTheme();
  const { t } = useTranslation();
  const insets = useSafeAreaInsets();
  const planGate = useWorkoutGenerateGate();
  const { view, review, queryError, refetch, generate, regenerateFailed } = useWorkoutReviewController(route.params?.sessionId, route.params?.autoGenerate === true);
  const analysis = review?.analysis ?? null;
  const sessionId = review?.workoutSessionId;

  return (
    <ScrollView contentContainerStyle={{ gap: theme.spacing.lg, padding: theme.spacing.xl, paddingBottom: theme.spacing.xl + insets.bottom }}>
      <View style={{ gap: theme.spacing.xs }}>
        <AppText accessibilityRole="header" variant="display">{t('workoutReview.title')}</AppText>
        <AppText tone="muted">{t('workoutReview.subtitle')}</AppText>
      </View>
      {view === 'loading' ? <WorkoutReviewLoading /> : null}
      {view === 'noWorkout' ? <WorkoutReviewNoWorkout /> : null}
      {view === 'error' ? <WorkoutReviewError message={errorText(queryError, t('common.offline'))} onRetry={refetch} /> : null}
      {review && (view === 'generating' || view === 'failed' || view === 'notGenerated') ? <WorkoutSummaryCard facts={review.facts} generatedByAi={false} /> : null}
      {view === 'generating' ? <WorkoutReviewGenerating /> : null}
      {view === 'failed' ? <WorkoutReviewFailed onRetry={() => generate(false)} /> : null}
      {view === 'notGenerated' ? <WorkoutReviewNotGenerated onGenerate={() => generate(false)} /> : null}
      {view === 'ready' && review && analysis ? (
        <>
          <WorkoutSummaryCard facts={review.facts} generatedByAi />
          <WorkoutPerformanceCard analysis={analysis} facts={review.facts} />
          <WorkoutAnalysisSection analysis={analysis} />
          <AiRecommendationsSection recommendations={analysis.recommendations} />
          <WorkoutReviewActions
            onPlanNext={planGate.openGenerate}
            onRegenerate={() => generate(true)}
            onViewDetails={() => sessionId && navigation.navigate('SessionDetail', { sessionId })}
            regenerateFailed={regenerateFailed}
          />
        </>
      ) : null}
      {planGate.dialog}
    </ScrollView>
  );
}
