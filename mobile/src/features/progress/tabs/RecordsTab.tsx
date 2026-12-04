import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Pressable, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import type { PersonalRecord } from '../../fitness/types';
import { PersonalRecordCard } from '../components/PersonalRecordCard';
import { ProgressEmptyState } from '../components/ProgressEmptyState';
import { formatRecordPerformance } from '../progressMath';

export function RecordsTab({ records }: { records: PersonalRecord[] }) {
  const theme = useTheme();
  const { t } = useTranslation();
  const [showAll, setShowAll] = useState(false);

  const valid = useMemo(
    () => records.filter((record) => formatRecordPerformance(record) != null),
    [records],
  );
  const visible = showAll ? valid : valid.slice(0, 6);

  if (valid.length === 0) {
    return (
      <AppCard>
        <ProgressEmptyState body={t('journey.noRecordsBody')} title={t('journey.noRecordsTitle')} />
      </AppCard>
    );
  }

  return (
    <View style={{ gap: theme.spacing.md }}>
      <AppText tone="muted">{t('journey.recordsSimpleHint')}</AppText>
      {visible.map((record) => (
        <PersonalRecordCard key={record.exerciseId} record={record} />
      ))}
      {valid.length > 6 ? (
        <Pressable onPress={() => setShowAll((value) => !value)}>
          <AppText tone="accent">{showAll ? t('journey.showLess') : t('journey.viewAll')}</AppText>
        </Pressable>
      ) : null}
    </View>
  );
}
