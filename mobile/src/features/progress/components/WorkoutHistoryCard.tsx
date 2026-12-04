import { Pressable } from 'react-native';
import { useTranslation } from 'react-i18next';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { formatDate } from '../../../services/localization/format';
import type { WorkoutSession } from '../../fitness/types';

export function WorkoutHistoryCard({
  session,
  locale,
  onPress,
}: {
  session: WorkoutSession;
  locale: string;
  onPress: () => void;
}) {
  const { t } = useTranslation();
  const when = session.completedAt ?? session.startedAt;
  const minutes = session.durationSeconds && session.durationSeconds > 0
    ? Math.max(1, Math.round(session.durationSeconds / 60))
    : null;

  return (
    <Pressable accessibilityRole="button" onPress={onPress}>
      <AppCard>
        <AppText variant="label">{when ? formatDate(new Date(when), locale) : t('journey.sessionTitle')}</AppText>
        <AppText tone="muted">{t(`journey.sessionStatus.${session.status}`)}</AppText>
        {minutes != null ? <AppText tone="muted">{t('journey.durationDone', { count: minutes })}</AppText> : null}
      </AppCard>
    </Pressable>
  );
}
