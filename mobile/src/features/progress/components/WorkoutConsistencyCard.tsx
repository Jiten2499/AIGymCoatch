import { View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import type { WeekDayMark } from '../progressMath';
import { WeeklyActivityIndicator } from './WeeklyActivityIndicator';

type Props = {
  totalWorkouts: number;
  monthlyWorkouts: number;
  streakDays: number;
  weekDays: WeekDayMark[];
};

export function WorkoutConsistencyCard({ totalWorkouts, monthlyWorkouts, streakDays, weekDays }: Props) {
  const theme = useTheme();
  const { t } = useTranslation();
  return (
    <AppCard>
      <AppText variant="label">{t('journey.consistency')}</AppText>
      <View style={{ flexDirection: 'row', gap: theme.spacing.sm }}>
        <Stat value={String(totalWorkouts)} label={t('journey.workoutsTotal')} />
        <Stat value={String(monthlyWorkouts)} label={t('journey.workoutsThisMonth')} />
        <Stat value={String(streakDays)} label={t('journey.streakShort')} accent />
      </View>
      <WeeklyActivityIndicator days={weekDays} />
    </AppCard>
  );
}

function Stat({ value, label, accent = false }: { value: string; label: string; accent?: boolean }) {
  const theme = useTheme();
  return (
    <View style={{ backgroundColor: theme.colors.surfaceMuted, borderRadius: theme.radius.md, flex: 1, gap: 2, padding: theme.spacing.sm }}>
      <AppText style={{ fontWeight: '700' }} tone={accent ? 'accent' : undefined}>{value}</AppText>
      <AppText tone="muted" variant="caption">{label}</AppText>
    </View>
  );
}
