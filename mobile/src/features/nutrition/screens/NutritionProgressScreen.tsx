import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Pressable, ScrollView, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { FeatureGate } from '../../../components/access/FeatureGate';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppText } from '../../../components/ui/AppText';
import { featureCodes } from '../../../constants/access';
import { errorText } from '../../../services/api/problem';
import { useNutritionProgress } from '../api/queries';
import { addDays, localDate } from '../dates';

type Range = 'week' | 'month' | 'quarter';

function rangeFor(kind: Range): { from: string; to: string } {
  const to = localDate();
  const days = kind === 'week' ? 6 : kind === 'month' ? 29 : 89;
  return { from: addDays(to, -days), to };
}

export function NutritionProgressScreen() {
  const theme = useTheme();
  const { t } = useTranslation();
  const [range, setRange] = useState<Range>('week');
  const bounds = useMemo(() => rangeFor(range), [range]);
  const progress = useNutritionProgress(bounds.from, bounds.to);
  const days = progress.data?.days ?? [];
  const maxCalories = Math.max(1, ...days.map((day) => Math.max(day.calories, day.calorieTarget)));
  const macroTotal = (progress.data?.averageProtein ?? 0) + (progress.data?.averageCarbs ?? 0) + (progress.data?.averageFat ?? 0);

  return (
    <FeatureGate code={featureCodes.nutrition}>
      <ScreenState error={progress.isError ? errorText(progress.error, t('common.offline')) : null} loading={progress.isLoading && !progress.data} onRetry={() => void progress.refetch()}>
        <ScrollView contentContainerStyle={{ gap: 16, padding: 20 }}>
          <AppText variant="title">{t('nutrition.progressTitle')}</AppText>
          <View style={{ flexDirection: 'row', gap: 8 }}>
            {([
              ['week', t('nutrition.week')],
              ['month', t('nutrition.month')],
              ['quarter', t('nutrition.quarter')],
            ] as const).map(([key, label]) => (
              <Pressable key={key} onPress={() => setRange(key)} style={{ backgroundColor: range === key ? theme.colors.accent : theme.colors.surface, borderRadius: 999, paddingHorizontal: 12, paddingVertical: 8 }}>
                <AppText style={{ color: range === key ? theme.colors.onAccent : theme.colors.text }}>{label}</AppText>
              </Pressable>
            ))}
          </View>

          {days.every((day) => day.calories === 0 && day.loggedMealCount === 0) ? (
            <AppText tone="muted">{t('nutrition.progressEmpty')}</AppText>
          ) : (
            <>
              <AppText variant="label">{t('nutrition.calorieIntake')}</AppText>
              <View style={{ alignItems: 'flex-end', flexDirection: 'row', gap: 4, height: 140 }}>
                {days.map((day) => (
                  <View key={day.date} style={{ alignItems: 'center', flex: 1, height: '100%', justifyContent: 'flex-end' }}>
                    <View style={{ backgroundColor: theme.colors.accent, borderRadius: 4, height: `${Math.max(4, (day.calories / maxCalories) * 100)}%`, width: '70%' }} />
                  </View>
                ))}
              </View>
              <AppText tone="muted">{t('nutrition.avgCalories')}: {Math.round(progress.data?.averageCalories ?? 0)}</AppText>
              <AppText tone="muted">{t('nutrition.macroDistributionGrams')}</AppText>
              <View style={{ flexDirection: 'row', gap: 8 }}>
                {[
                  [t('nutrition.protein'), progress.data?.averageProtein ?? 0],
                  [t('nutrition.carbohydrates'), progress.data?.averageCarbs ?? 0],
                  [t('nutrition.fat'), progress.data?.averageFat ?? 0],
                ].map(([label, value]) => (
                  <View key={String(label)} style={{ backgroundColor: theme.colors.surface, borderRadius: 14, flex: 1, gap: 4, padding: 12 }}>
                    <AppText variant="label">{label}</AppText>
                    <AppText>{Math.round(Number(value))} g</AppText>
                    <AppText tone="muted">{macroTotal > 0 ? `${Math.round((Number(value) / macroTotal) * 100)}%` : '0%'}</AppText>
                  </View>
                ))}
              </View>
              <AppText tone="muted">{t('nutrition.adherenceNote')}</AppText>
            </>
          )}
        </ScrollView>
      </ScreenState>
    </FeatureGate>
  );
}
