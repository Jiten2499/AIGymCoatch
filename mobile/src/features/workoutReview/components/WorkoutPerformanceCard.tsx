import { useTranslation } from 'react-i18next';
import { View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { formatDate } from '../../../services/localization/format';
import { StatTile } from '../../plan/PlanParts';
import type { WorkoutReviewAnalysis, WorkoutReviewFacts } from '../types';
import { WorkoutReviewScore } from './WorkoutReviewScore';

type Props = { facts: WorkoutReviewFacts; analysis: WorkoutReviewAnalysis };

/**
 * Overall performance. The metric tiles are recorded or backend-derived values; the paragraph is the AI's own
 * assessment and is labelled as such. Calories are not recorded by the app, so they are never shown.
 */
export function WorkoutPerformanceCard({ facts, analysis }: Props) {
  const theme = useTheme();
  const { t, i18n } = useTranslation();
  const tiles: { label: string; value: string }[] = [];
  if (facts.durationMinutes != null) {
    tiles.push({ label: t('workoutReview.duration'), value: t('workoutReview.minutes', { count: facts.durationMinutes }) });
  }
  tiles.push({ label: t('workoutReview.exercises'), value: String(facts.exercisesCompleted) });
  tiles.push({ label: t('workoutReview.sets'), value: String(facts.setsCompleted) });
  if (facts.intensity) {
    tiles.push({ label: t('workoutReview.intensity'), value: t(`workoutReview.intensityValue.${facts.intensity}`) });
  }
  const comparison = facts.previousComparison;

  return (
    <AppCard style={{ backgroundColor: theme.colors.surfaceMuted, borderColor: theme.colors.accent }}>
      <AppText accessibilityRole="header" variant="title">{t('workoutReview.performanceTitle')}</AppText>
      <WorkoutReviewScore analysis={analysis} />
      {analysis.summary ? (
        <View style={{ gap: theme.spacing.xs }}>
          <AppText tone="accent" variant="caption">{t('workoutReview.aiAssessment').toUpperCase()}</AppText>
          <AppText>{analysis.summary}</AppText>
        </View>
      ) : null}
      <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: theme.spacing.sm }}>
        {tiles.map((tile) => (
          <View key={tile.label} style={{ flexBasis: '47%', flexGrow: 1 }}>
            <StatTile label={tile.label} value={tile.value} />
          </View>
        ))}
      </View>
      {comparison ? (
        <AppText tone="muted" variant="caption">
          {t('workoutReview.volumeComparison', {
            change: `${comparison.changePercent > 0 ? '+' : ''}${comparison.changePercent}`,
            date: comparison.previousCompletedAt ? formatDate(new Date(comparison.previousCompletedAt), i18n.language) : '',
          })}
        </AppText>
      ) : null}
    </AppCard>
  );
}
