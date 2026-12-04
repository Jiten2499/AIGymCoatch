import { View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import type { ProgressInsight } from '../progressMath';

export function ProgressInsightCard({ insights }: { insights: ProgressInsight[] }) {
  const theme = useTheme();
  const { t } = useTranslation();

  if (insights.length === 0) {
    return null;
  }

  return (
    <View style={{ gap: theme.spacing.sm }}>
      <AppText variant="label">{t('journey.insights')}</AppText>
      {insights.map((insight) => (
        <AppCard key={insight.id}>
          <AppText>{t(insight.messageKey, insight.params)}</AppText>
        </AppCard>
      ))}
    </View>
  );
}
