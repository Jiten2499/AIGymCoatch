import { View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppButton } from '../../../components/ui/AppButton';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { ProgressRing } from '../../plan/PlanParts';
import { ProgressEmptyState } from './ProgressEmptyState';

type Props = {
  name: string | null;
  completed: number;
  total: number;
  percent: number | null;
  remainingDays: number;
  onOpenCalendar: () => void;
  onChooseProgram?: () => void;
};

export function ProgramProgressCard({
  name,
  completed,
  total,
  percent,
  remainingDays,
  onOpenCalendar,
  onChooseProgram,
}: Props) {
  const theme = useTheme();
  const { t } = useTranslation();

  if (!name) {
    return (
      <AppCard>
        <ProgressEmptyState
          actionLabel={onChooseProgram ? t('journey.openCoach') : undefined}
          body={t('journey.noProgramProgressBody')}
          onAction={onChooseProgram}
          title={t('journey.noProgramProgressTitle')}
        />
      </AppCard>
    );
  }

  if (total === 0 || percent == null) {
    return (
      <AppCard>
        <AppText variant="label">{name}</AppText>
        <AppText tone="muted">{t('journey.programNoScheduled')}</AppText>
        <AppButton label={t('journey.openCalendar')} onPress={onOpenCalendar} variant="secondary" />
      </AppCard>
    );
  }

  return (
    <AppCard>
      <View style={{ alignItems: 'center', flexDirection: 'row', gap: theme.spacing.md }}>
        <ProgressRing percent={percent} />
        <View style={{ flex: 1, gap: theme.spacing.xs }}>
          <AppText variant="label">{name}</AppText>
          <AppText>{t('journey.workoutsOf', { done: completed, total })}</AppText>
          <AppText tone="muted">{t('journey.daysRemaining', { count: remainingDays })}</AppText>
        </View>
      </View>
      <AppButton label={t('journey.openCalendar')} onPress={onOpenCalendar} />
    </AppCard>
  );
}
