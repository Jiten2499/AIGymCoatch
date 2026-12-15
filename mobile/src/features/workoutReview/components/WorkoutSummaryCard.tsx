import { useTranslation } from 'react-i18next';
import { View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { formatDate } from '../../../services/localization/format';
import type { WorkoutReviewFacts } from '../types';

/** Identifies the reviewed workout from its recorded data. Missing fields are simply not shown. */
export function WorkoutSummaryCard({ facts, generatedByAi }: { facts: WorkoutReviewFacts; generatedByAi: boolean }) {
  const theme = useTheme();
  const { t, i18n } = useTranslation();
  const when = facts.completedAt ?? facts.startedAt;
  const detail = [
    when ? formatDate(new Date(when), i18n.language) : null,
    facts.durationMinutes != null ? t('workoutReview.minutes', { count: facts.durationMinutes }) : null,
  ].filter((part): part is string => part !== null);

  return (
    <AppCard style={{ gap: theme.spacing.sm }}>
      <View style={{ alignItems: 'center', flexDirection: 'row', justifyContent: 'space-between' }}>
        <AppText style={{ flex: 1 }} variant="title">{facts.workoutName ?? t('workoutReview.untitledWorkout')}</AppText>
        {generatedByAi ? (
          <View style={{ backgroundColor: theme.colors.surfaceMuted, borderColor: theme.colors.accent, borderRadius: theme.radius.pill, borderWidth: 1, paddingHorizontal: theme.spacing.sm, paddingVertical: theme.spacing.xs }}>
            <AppText tone="accent" variant="caption">{t('workoutReview.aiBadge')}</AppText>
          </View>
        ) : null}
      </View>
      {detail.length > 0 ? <AppText tone="muted">{detail.join(' · ')}</AppText> : null}
      {facts.muscleGroups.length > 0 ? <AppText tone="muted">{facts.muscleGroups.join(' · ')}</AppText> : null}
    </AppCard>
  );
}
