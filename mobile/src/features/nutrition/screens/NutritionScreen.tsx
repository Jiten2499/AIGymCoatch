import type { CompositeNavigationProp } from '@react-navigation/native';
import type { BottomTabNavigationProp } from '@react-navigation/bottom-tabs';
import { useNavigation } from '@react-navigation/native';
import type { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Pressable, RefreshControl, ScrollView, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import type { AppStackParamList, MemberTabParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { FeatureGate } from '../../../components/access/FeatureGate';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppText } from '../../../components/ui/AppText';
import { featureCodes } from '../../../constants/access';
import { formatDate } from '../../../services/localization/format';
import { errorText } from '../../../services/api/problem';
import { useWorkspaceFeatures } from '../../licensing/api/featureQuery';
import { useAiFeatureGate } from '../../licensing/useAiFeatureGate';
import { useNutritionDashboard } from '../api/queries';
import { CalorieProgressRing } from '../components/CalorieProgressRing';
import { FoodCategoryIcon } from '../components/FoodCategoryIcon';
import { MacroProgressCard } from '../components/MacroProgressCard';
import { MealSummaryCard } from '../components/MealSummaryCard';
import { NutritionDateNav } from '../components/NutritionDateNav';
import { NutritionQuickAction } from '../components/NutritionQuickAction';
import { localDate } from '../dates';

type NutritionNavigation = CompositeNavigationProp<
  BottomTabNavigationProp<MemberTabParamList, 'Nutrition'>,
  NativeStackNavigationProp<AppStackParamList>
>;

export function NutritionScreen() {
  const theme = useTheme();
  const { t, i18n } = useTranslation();
  const navigation = useNavigation<NutritionNavigation>();
  const insets = useSafeAreaInsets();
  const features = useWorkspaceFeatures();
  const today = localDate();
  const [date, setDate] = useState(today);
  const dashboard = useNutritionDashboard(date);
  const summary = dashboard.data?.summary;
  const aiEnabled = features.data?.[featureCodes.aiNutrition] === true;
  const aiGate = useAiFeatureGate(featureCodes.aiNutrition, { title: t('nutrition.aiTitle'), message: t('nutrition.aiRequiresSubscription') });

  return (
    <FeatureGate code={featureCodes.nutrition}>
      <ScreenState
        error={dashboard.isError ? errorText(dashboard.error, t('common.offline')) : null}
        loading={dashboard.isLoading && !dashboard.data}
        onRetry={() => void dashboard.refetch()}
      >
        <ScrollView
          contentContainerStyle={{
            gap: theme.spacing.lg,
            paddingBottom: Math.max(insets.bottom, theme.spacing.xxl),
            paddingHorizontal: theme.spacing.xl,
            paddingTop: theme.spacing.md,
          }}
          refreshControl={<RefreshControl refreshing={dashboard.isRefetching} onRefresh={() => void dashboard.refetch()} />}
        >
          <AppText tone="muted">{t('nutrition.homeSubtitle')}</AppText>

          <NutritionDateNav
            formatLabel={(value, isToday) => {
              const formatted = formatDate(new Date(`${value}T00:00:00`), i18n.language);
              return isToday ? `${t('nutrition.today')}, ${formatted}` : formatted;
            }}
            onChange={setDate}
            today={today}
            todayLabel={t('nutrition.today')}
            value={date}
          />

          <Pressable
            accessibilityLabel={t('nutrition.aiGoalsCta')}
            accessibilityRole="button"
            onPress={() => navigation.navigate('NutritionProfile')}
            style={{
              alignItems: 'center',
              backgroundColor: theme.colors.accent,
              borderRadius: theme.radius.lg,
              flexDirection: 'row',
              gap: theme.spacing.md,
              minHeight: theme.control.minTouch,
              paddingHorizontal: theme.spacing.lg,
              paddingVertical: theme.spacing.md,
            }}
          >
            <View
              style={{
                alignItems: 'center',
                backgroundColor: theme.colors.onAccent,
                borderRadius: 14,
                height: 36,
                justifyContent: 'center',
                width: 36,
              }}
            >
              <FoodCategoryIcon bare color={theme.colors.accent} kind="ai" size="sm" />
            </View>
            <View style={{ flex: 1, gap: 2 }}>
              <AppText style={{ color: theme.colors.onAccent, fontWeight: '700' }}>{t('nutrition.aiGoalsCta')}</AppText>
              <AppText numberOfLines={2} style={{ color: theme.colors.onAccent, fontSize: 12, opacity: 0.9 }}>
                {t('nutrition.aiGoalsCtaHint')}
              </AppText>
            </View>
          </Pressable>

          {summary ? (
            <View style={{ backgroundColor: theme.colors.surface, borderColor: theme.colors.border, borderRadius: theme.radius.lg, borderWidth: 1, gap: theme.spacing.lg, padding: theme.spacing.lg }}>
              <CalorieProgressRing
                consumed={summary.calories}
                exceeded={summary.caloriesExceeded}
                exceededLabel={t('nutrition.exceeded')}
                remaining={summary.caloriesRemaining}
                remainingLabel={t('nutrition.remaining')}
                target={summary.calorieTarget}
              />
              <View style={{ flexDirection: 'row', gap: theme.spacing.sm }}>
                <MacroProgressCard consumed={summary.protein} icon="protein" label={t('nutrition.protein')} target={summary.proteinTarget} toneKey="protein" />
                <MacroProgressCard consumed={summary.carbohydrates} icon="carbs" label={t('nutrition.carbohydrates')} target={summary.carbTarget} toneKey="carbohydrates" />
                <MacroProgressCard consumed={summary.fat} icon="fat" label={t('nutrition.fat')} target={summary.fatTarget} toneKey="fat" />
              </View>
            </View>
          ) : null}

          <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: theme.spacing.sm, justifyContent: 'space-between' }}>
            <NutritionQuickAction icon="quick" label={t('nutrition.logFood')} onPress={() => navigation.navigate('LogMeal', { date })} primary />
            <NutritionQuickAction icon="plan" label={t('nutrition.mealPlan')} onPress={() => navigation.navigate('MealPlan')} />
            <NutritionQuickAction icon="recipes" label={t('nutrition.recipes')} onPress={() => navigation.navigate('NutritionRecipes')} />
            <NutritionQuickAction icon="water" label={t('nutrition.waterHabits')} onPress={() => navigation.navigate('NutritionWaterHabits')} />
            <NutritionQuickAction icon="progress" label={t('nutrition.progressTitle')} onPress={() => navigation.navigate('NutritionProgress')} />
            {aiEnabled || aiGate.locked ? (
              <NutritionQuickAction icon="ai" label={t('nutrition.aiTitle')} onPress={aiGate.guard(() => navigation.navigate('AiNutrition'))} />
            ) : (
              <View style={{ flexBasis: '30%', flexGrow: 1, maxWidth: '32%' }} />
            )}
          </View>

          <View style={{ gap: theme.spacing.sm }}>
            <AppText variant="label">{t('nutrition.todaysMeals')}</AppText>
            {(dashboard.data?.meals.length ?? 0) === 0 ? (
              <AppText tone="muted">{t('nutrition.noMeals')}</AppText>
            ) : (
              dashboard.data?.meals.map((meal) => (
                <MealSummaryCard
                  key={meal.mealType}
                  addLabel={t('nutrition.addFood')}
                  meal={meal}
                  onAddPress={() => navigation.navigate('LogMeal', { mealType: meal.mealType, date })}
                  onLogPress={(log) => navigation.navigate('LogMeal', {
                    mealType: log.mealType,
                    date: log.logDate || date,
                    logId: log.id,
                    foodName: log.foodName,
                    quantity: log.quantity,
                    unit: log.unit,
                    calories: log.calories,
                    protein: log.protein,
                    carbohydrates: log.carbohydrates,
                    fat: log.fat,
                    notes: log.notes,
                    source: log.source,
                  })}
                  title={t(`nutrition.mealTypeValue.${meal.mealType}`)}
                />
              ))
            )}
          </View>

          {(dashboard.data?.insights.length ?? 0) > 0 ? (
            <View style={{ backgroundColor: theme.colors.surface, borderColor: theme.colors.border, borderRadius: theme.radius.lg, borderWidth: 1, gap: theme.spacing.sm, padding: theme.spacing.md }}>
              <AppText variant="label">{t('nutrition.insights')}</AppText>
              {dashboard.data?.insights.map((insight) => (
                <AppText key={insight.code} tone="muted" variant="caption">• {insight.message}</AppText>
              ))}
            </View>
          ) : null}
          {aiGate.dialog}
        </ScrollView>
      </ScreenState>
    </FeatureGate>
  );
}
