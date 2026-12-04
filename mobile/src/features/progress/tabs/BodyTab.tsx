import type { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { useNavigation } from '@react-navigation/native';
import { useMemo } from 'react';
import { useTranslation } from 'react-i18next';
import { View } from 'react-native';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppButton } from '../../../components/ui/AppButton';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { formatDate } from '../../../services/localization/format';
import type { Measurement } from '../../fitness/types';
import { BodyMetricsSummary } from '../components/BodyMetricsSummary';
import { MemberWeightChart } from '../components/MemberWeightChart';
import { ProgressEmptyState } from '../components/ProgressEmptyState';
import { calculateBmi, trimNumber, weightSeries, weightTrend } from '../progressMath';

type Props = {
  measurements: Measurement[];
  height: number | null;
};

export function BodyTab({ measurements, height }: Props) {
  const theme = useTheme();
  const { t, i18n } = useTranslation();
  const navigation = useNavigation<NativeStackNavigationProp<AppStackParamList>>();
  const latest = measurements[0] ?? null;
  const unit = latest?.unitSystem === 'Imperial' ? 'lb' : 'kg';
  const lengthUnit = latest?.unitSystem === 'Imperial' ? 'in' : 'cm';
  const trend = useMemo(() => weightTrend(measurements, 'month'), [measurements]);
  const points = useMemo(() => weightSeries(measurements, 'month'), [measurements]);
  const bmi = calculateBmi(latest?.weight, height, latest?.unitSystem ?? 'Metric');

  if (measurements.length === 0) {
    return (
      <AppCard>
        <ProgressEmptyState
          actionLabel={t('journey.addMeasurement')}
          body={t('journey.noWeightBody')}
          onAction={() => navigation.navigate('Measurements')}
          title={t('journey.noWeightTitle')}
        />
      </AppCard>
    );
  }

  const metrics = [
    latest?.weight != null ? { id: 'weight', label: t('journey.weight'), value: `${trimNumber(latest.weight)} ${unit}` } : null,
    bmi != null ? { id: 'bmi', label: t('journey.bmi'), value: String(bmi), calculated: true } : null,
    latest?.bodyFatPercentage != null ? { id: 'bf', label: t('journey.bodyFat'), value: `${trimNumber(latest.bodyFatPercentage)}%` } : null,
    latest?.waist != null ? { id: 'waist', label: t('journey.waist'), value: `${trimNumber(latest.waist)} ${lengthUnit}` } : null,
    latest?.chest != null ? { id: 'chest', label: t('journey.chest'), value: `${trimNumber(latest.chest)} ${lengthUnit}` } : null,
    latest?.arm != null ? { id: 'arm', label: t('journey.arm'), value: `${trimNumber(latest.arm)} ${lengthUnit}` } : null,
    latest?.hip != null ? { id: 'hip', label: t('journey.hip'), value: `${trimNumber(latest.hip)} ${lengthUnit}` } : null,
    latest?.thigh != null ? { id: 'thigh', label: t('journey.thigh'), value: `${trimNumber(latest.thigh)} ${lengthUnit}` } : null,
  ].filter(Boolean) as { id: string; label: string; value: string; calculated?: boolean }[];

  return (
    <View style={{ gap: theme.spacing.lg }}>
      <BodyMetricsSummary metrics={metrics} />
      <AppCard>
        <AppText variant="label">{t('journey.weightProgress')}</AppText>
        {trend && points.length >= 2 ? (
          <>
            <AppText variant="title">{trimNumber(trend.latest)} {trend.unitLabel}</AppText>
            <AppText tone={trend.delta <= 0 ? 'accent' : 'danger'}>
              {trend.delta > 0 ? '+' : ''}{trimNumber(trend.delta)} {trend.unitLabel}
            </AppText>
            <MemberWeightChart points={points} unit={trend.unitLabel} />
          </>
        ) : (
          <AppText tone="muted">{t('journey.noTrendYet')}</AppText>
        )}
      </AppCard>
      <View style={{ gap: theme.spacing.sm }}>
        <AppText variant="label">{t('journey.measurementHistory')}</AppText>
        {measurements.slice(0, 5).map((item) => (
          <AppCard key={item.id}>
            <AppText variant="label">{formatDate(new Date(`${item.measurementDate}T00:00:00`), i18n.language)}</AppText>
            <AppText tone="muted">
              {[
                item.weight != null ? `${t('journey.weight')} ${item.weight}` : null,
                item.waist != null ? `${t('journey.waist')} ${item.waist}` : null,
                item.arm != null ? `${t('journey.arm')} ${item.arm}` : null,
                item.thigh != null ? `${t('journey.thigh')} ${item.thigh}` : null,
              ].filter(Boolean).join(' · ') || t('journey.measurements')}
            </AppText>
          </AppCard>
        ))}
      </View>
      <AppButton label={t('journey.addMeasurement')} onPress={() => navigation.navigate('Measurements')} />
    </View>
  );
}
