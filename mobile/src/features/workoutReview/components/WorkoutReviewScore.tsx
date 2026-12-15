import { useTranslation } from 'react-i18next';
import { View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';
import { ProgressRing } from '../../plan/PlanParts';
import type { WorkoutReviewAnalysis } from '../types';

/** True only for a whole-number score from 0 to 100 that comes with an explanation of what it means. */
export function hasValidScore(analysis: WorkoutReviewAnalysis | null | undefined): analysis is WorkoutReviewAnalysis & { score: number; scoreExplanation: string } {
  const score = analysis?.score;
  return typeof score === 'number' && Number.isInteger(score) && score >= 0 && score <= 100 && Boolean(analysis?.scoreExplanation?.trim());
}

export function WorkoutReviewScore({ analysis }: { analysis: WorkoutReviewAnalysis }) {
  const theme = useTheme();
  const { t } = useTranslation();
  if (!hasValidScore(analysis)) {
    return null;
  }

  return (
    <View style={{ alignItems: 'center', flexDirection: 'row', gap: theme.spacing.md }}>
      <ProgressRing percent={analysis.score} />
      <View style={{ flex: 1, gap: theme.spacing.xs }}>
        <AppText variant="label">{t('workoutReview.scoreLabel')}</AppText>
        <AppText tone="muted">{analysis.scoreExplanation}</AppText>
      </View>
    </View>
  );
}
