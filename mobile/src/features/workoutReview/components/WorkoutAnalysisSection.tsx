import { useTranslation } from 'react-i18next';
import { View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';
import type { WorkoutReviewAnalysis } from '../types';
import { FeedbackCard } from './FeedbackCard';

/** What went well, what to improve, and key insights. Each card hides itself when the AI did not return that section. */
export function WorkoutAnalysisSection({ analysis }: { analysis: WorkoutReviewAnalysis }) {
  const theme = useTheme();
  const { t } = useTranslation();
  if (analysis.strengths.length + analysis.improvements.length + analysis.insights.length === 0) {
    return null;
  }

  return (
    <View style={{ gap: theme.spacing.md }}>
      <AppText accessibilityRole="header" variant="title">{t('workoutReview.analysisTitle')}</AppText>
      <FeedbackCard glyph="✓" items={analysis.strengths} title={t('workoutReview.strengths')} tone="success" />
      <FeedbackCard glyph="•" items={analysis.improvements} title={t('workoutReview.improvements')} tone="warning" />
      <FeedbackCard glyph="◆" items={analysis.insights} title={t('workoutReview.insights')} tone="info" />
    </View>
  );
}
