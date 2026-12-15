import { useTranslation } from 'react-i18next';
import { View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import type { WorkoutReviewRecommendation } from '../types';

const knownCategories = ['Progression', 'ExerciseSelection', 'FocusArea', 'Recovery', 'Consistency', 'MuscleBalance'];

export function RecommendationCard({ recommendation }: { recommendation: WorkoutReviewRecommendation }) {
  const theme = useTheme();
  const { t } = useTranslation();
  const known = knownCategories.includes(recommendation.category);
  return (
    <AppCard accessibilityLabel={`${recommendation.title}. ${recommendation.description}`} style={{ gap: theme.spacing.xs }}>
      {known ? <AppText tone="accent" variant="caption">{t(`workoutReview.category.${recommendation.category}`).toUpperCase()}</AppText> : null}
      <AppText variant="label">{recommendation.title}</AppText>
      <AppText tone="muted">{recommendation.description}</AppText>
    </AppCard>
  );
}

/** Suggestions for the next workout. Shown only when the AI returned at least one valid recommendation. */
export function AiRecommendationsSection({ recommendations }: { recommendations: readonly WorkoutReviewRecommendation[] }) {
  const theme = useTheme();
  const { t } = useTranslation();
  if (recommendations.length === 0) {
    return null;
  }

  return (
    <View style={{ gap: theme.spacing.md }}>
      <View style={{ gap: theme.spacing.xs }}>
        <AppText accessibilityRole="header" variant="title">{t('workoutReview.recommendationsTitle')}</AppText>
        <AppText tone="muted">{t('workoutReview.recommendationsSubtitle')}</AppText>
      </View>
      {recommendations.map((item) => (
        <RecommendationCard key={`${item.category}-${item.title}`} recommendation={item} />
      ))}
    </View>
  );
}
