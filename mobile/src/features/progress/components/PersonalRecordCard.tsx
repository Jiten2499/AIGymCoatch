import { View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import type { PersonalRecord } from '../../fitness/types';
import { classifyRecord, formatRecordPerformance } from '../progressMath';

export function PersonalRecordCard({ record }: { record: PersonalRecord }) {
  const theme = useTheme();
  const { t } = useTranslation();
  const kind = classifyRecord(record);
  const performance = formatRecordPerformance(record);

  if (!performance || kind === 'unknown') {
    return null;
  }

  return (
    <AppCard style={{ gap: theme.spacing.sm }}>
      <View style={{ alignItems: 'center', flexDirection: 'row', justifyContent: 'space-between' }}>
        <View style={{ flex: 1, gap: 2 }}>
          <AppText variant="label">{record.exerciseName}</AppText>
          <AppText tone="muted" variant="caption">{t(`journey.recordKind.${kind}`)}</AppText>
        </View>
        <View style={{ backgroundColor: theme.colors.accent, borderRadius: theme.radius.sm, paddingHorizontal: theme.spacing.sm, paddingVertical: 2 }}>
          <AppText style={{ color: theme.colors.onAccent, fontWeight: '700' }} variant="caption">{t('journey.prBadge')}</AppText>
        </View>
      </View>
      <AppText style={{ fontWeight: '700' }}>{performance}</AppText>
      {record.estimatedOneRepMax != null ? (
        <AppText tone="muted" variant="caption">{t('journey.estimatedOneRm', { value: record.estimatedOneRepMax })}</AppText>
      ) : null}
    </AppCard>
  );
}
