import { View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { trimNumber } from '../progressMath';

type Metric = {
  id: string;
  label: string;
  value: string;
  delta?: string | null;
  calculated?: boolean;
};

export function BodyMetricsSummary({ metrics }: { metrics: Metric[] }) {
  const theme = useTheme();
  const { t } = useTranslation();

  if (metrics.length === 0) {
    return (
      <AppCard>
        <AppText variant="label">{t('journey.bodyProgress')}</AppText>
        <AppText tone="muted">{t('journey.bodyMetricsEmpty')}</AppText>
      </AppCard>
    );
  }

  return (
    <AppCard>
      <AppText variant="label">{t('journey.bodyProgress')}</AppText>
      <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: theme.spacing.sm }}>
        {metrics.map((metric) => (
          <View
            key={metric.id}
            style={{
              backgroundColor: theme.colors.surfaceMuted,
              borderRadius: theme.radius.md,
              flexBasis: '30%',
              flexGrow: 1,
              gap: 2,
              minWidth: 96,
              padding: theme.spacing.sm,
            }}
          >
            <AppText tone="muted" variant="caption">{metric.label}</AppText>
            <AppText style={{ fontWeight: '700' }}>{metric.value}</AppText>
            {metric.delta ? <AppText tone="accent" variant="caption">{metric.delta}</AppText> : null}
            {metric.calculated ? <AppText tone="muted" variant="caption">{t('journey.calculated')}</AppText> : null}
          </View>
        ))}
      </View>
    </AppCard>
  );
}

export function formatDelta(delta: number | null, unit: string): string | null {
  if (delta == null || delta === 0) {
    return null;
  }
  const sign = delta > 0 ? '+' : '';
  return `${sign}${trimNumber(delta)} ${unit}`;
}
