import { View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppButton } from '../../../components/ui/AppButton';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import type { WeightTrend } from '../progressMath';
import { trimNumber } from '../progressMath';
import { MemberWeightChart } from './MemberWeightChart';

type Props = {
  trend: WeightTrend | null;
  points: { date: string; weight: number }[];
  onAddWeight: () => void;
  simple?: boolean;
  latestWeight?: number | null;
  unitLabel?: string;
};

export function WeightProgressCard({
  trend,
  points,
  onAddWeight,
  simple = false,
  latestWeight = null,
  unitLabel = 'kg',
}: Props) {
  const theme = useTheme();
  const { t } = useTranslation();
  const displayWeight = trend?.latest ?? latestWeight;
  const displayUnit = trend?.unitLabel ?? unitLabel;

  return (
    <AppCard>
      <View style={{ alignItems: 'center', flexDirection: 'row', justifyContent: 'space-between' }}>
        <AppText variant="label">{t('journey.weightProgress')}</AppText>
        <AppButton label={t('journey.addWeight')} onPress={onAddWeight} variant="secondary" />
      </View>
      {displayWeight == null ? (
        <AppText tone="muted">{t('journey.noTrendYet')}</AppText>
      ) : (
        <>
          <View style={{ flexDirection: 'row', justifyContent: 'space-between' }}>
            <View>
              <AppText variant="title">{trimNumber(displayWeight)} {displayUnit}</AppText>
              <AppText tone="muted" variant="caption">{t('journey.latestWeight')}</AppText>
            </View>
            {trend ? (
              <View style={{ alignItems: 'flex-end' }}>
                <AppText tone={trend.delta <= 0 ? 'accent' : 'danger'}>
                  {trend.delta > 0 ? '+' : ''}{trimNumber(trend.delta)} {trend.unitLabel}
                </AppText>
                {!simple ? (
                  <AppText tone="muted" variant="caption">
                    {trend.percent > 0 ? '+' : ''}{trimNumber(trend.percent)}%
                  </AppText>
                ) : null}
              </View>
            ) : (
              <AppText tone="muted" variant="caption">{t('journey.noTrendYet')}</AppText>
            )}
          </View>
          {points.length >= 2 ? <MemberWeightChart points={points} unit={displayUnit} /> : null}
        </>
      )}
    </AppCard>
  );
}
