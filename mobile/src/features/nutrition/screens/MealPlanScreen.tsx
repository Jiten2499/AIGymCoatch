import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Pressable, RefreshControl, ScrollView, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { FeatureGate } from '../../../components/access/FeatureGate';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppButton } from '../../../components/ui/AppButton';
import { AppText } from '../../../components/ui/AppText';
import { AppTextInput } from '../../../components/ui/AppTextInput';
import { featureCodes } from '../../../constants/access';
import { errorText, isNotFound } from '../../../services/api/problem';
import { useActiveMealPlan, useAddShoppingItem, useGenerateMealPlan, useLogPlannedMeal, useReplacePlannedItem, useSetShoppingPurchased, useShoppingList } from '../api/queries';
import { FoodCategoryIcon } from '../components/FoodCategoryIcon';
import { FoodFilterChips } from '../components/FoodFilterChips';
import { localDate } from '../dates';

type Tab = 'plan' | 'shopping' | 'customize';

export function MealPlanScreen() {
  const theme = useTheme();
  const { t } = useTranslation();
  const [tab, setTab] = useState<Tab>('plan');
  const [expanded, setExpanded] = useState<string | null>(null);
  const plan = useActiveMealPlan();
  const generate = useGenerateMealPlan();
  const shopping = useShoppingList();
  const setPurchased = useSetShoppingPurchased();
  const addItem = useAddShoppingItem();
  const replace = useReplacePlannedItem();
  const logMeal = useLogPlannedMeal();
  const [manualName, setManualName] = useState('');
  const [manualQty, setManualQty] = useState('');
  const missing = isNotFound(plan.error);
  const plannedTotals = plan.data?.meals.reduce(
    (acc, meal) => ({
      calories: acc.calories + meal.calories,
      protein: acc.protein + meal.protein,
      carbs: acc.carbs + meal.carbohydrates,
      fat: acc.fat + meal.fat,
    }),
    { calories: 0, protein: 0, carbs: 0, fat: 0 },
  );

  return (
    <FeatureGate code={featureCodes.nutrition}>
      <ScreenState
        error={plan.isError && !missing ? errorText(plan.error, t('common.offline')) : null}
        loading={plan.isLoading && !plan.data && !missing}
        onRetry={() => void plan.refetch()}
      >
        <ScrollView
          contentContainerStyle={{ gap: theme.spacing.lg, padding: theme.spacing.xl }}
          refreshControl={<RefreshControl refreshing={plan.isRefetching} onRefresh={() => { void plan.refetch(); void shopping.refetch(); }} />}
        >
          <AppText tone="muted">{t('nutrition.mealPlanSubtitle')}</AppText>

          <FoodFilterChips
            onChange={(id) => setTab(id as Tab)}
            options={[
              { id: 'plan', label: t('nutrition.planTab') },
              { id: 'shopping', label: t('nutrition.shoppingTab') },
              { id: 'customize', label: t('nutrition.customizeTab') },
            ]}
            value={tab}
          />

          {plan.data ? (
            <View style={{ backgroundColor: theme.colors.surface, borderColor: theme.colors.border, borderRadius: theme.radius.lg, borderWidth: 1, gap: theme.spacing.xs, padding: theme.spacing.md }}>
              <AppText variant="label">{plan.data.name}</AppText>
              <AppText tone="muted">{Math.round(plan.data.calorieTarget)} kcal/day · P {Math.round(plan.data.proteinTarget)} g</AppText>
            </View>
          ) : (
            <View style={{ gap: theme.spacing.md }}>
              <AppText tone="muted">{t('nutrition.noMealPlan')}</AppText>
              <AppButton label={t('nutrition.generatePlan')} loading={generate.isPending} onPress={() => generate.mutate()} />
            </View>
          )}
          {generate.isError ? <AppText tone="danger">{errorText(generate.error, t('common.offline'))}</AppText> : null}

          {tab === 'plan' && plan.data ? (
            <View style={{ gap: theme.spacing.sm }}>
              <AppText variant="label">{t('nutrition.todaysPlan')}</AppText>
              {plan.data.meals.map((meal) => {
                const open = expanded === meal.id;
                return (
                  <View key={meal.id} style={{ backgroundColor: theme.colors.surface, borderColor: theme.colors.border, borderRadius: theme.radius.lg, borderWidth: 1, gap: theme.spacing.sm, padding: theme.spacing.md }}>
                    <Pressable onPress={() => setExpanded(open ? null : meal.id)} style={{ alignItems: 'center', flexDirection: 'row', gap: theme.spacing.md }}>
                      <FoodCategoryIcon kind="meal" size="md" />
                      <View style={{ flex: 1, gap: 2, minWidth: 0 }}>
                        <AppText style={{ fontWeight: '700' }} variant="label">{meal.mealName}</AppText>
                        <AppText numberOfLines={1} tone="muted" variant="caption">
                          {meal.scheduledTime ? `${meal.scheduledTime} · ` : ''}{meal.items.map((item) => item.foodName).slice(0, 2).join(', ')}
                        </AppText>
                        <AppText tone="muted" variant="caption">
                          {Math.round(meal.calories)} kcal · P {Math.round(meal.protein)} · C {Math.round(meal.carbohydrates)} · F {Math.round(meal.fat)}
                        </AppText>
                      </View>
                      <AppText tone="muted">{open ? '▴' : '▾'}</AppText>
                    </Pressable>
                    {open ? (
                      <View style={{ gap: theme.spacing.sm }}>
                        {meal.items.map((item) => (
                          <AppText key={item.id} tone="muted" variant="caption">{item.foodName} · {item.quantity} {item.unit} · {Math.round(item.calories)} kcal</AppText>
                        ))}
                        <AppButton
                          label={t('nutrition.logPlannedMeal')}
                          loading={logMeal.isPending}
                          onPress={() => logMeal.mutate({ plannedMealId: meal.id, logDate: localDate(), clientRequestId: `${meal.id}:${localDate()}` })}
                          variant="secondary"
                        />
                      </View>
                    ) : null}
                  </View>
                );
              })}
              {plannedTotals ? (
                <View style={{ backgroundColor: theme.colors.surfaceMuted, borderRadius: theme.radius.lg, gap: 4, padding: theme.spacing.md }}>
                  <AppText variant="label">{t('nutrition.plannedDailyTotal')}</AppText>
                  <AppText tone="muted" variant="caption">
                    {Math.round(plannedTotals.calories)} kcal · P {Math.round(plannedTotals.protein)}g · C {Math.round(plannedTotals.carbs)}g · F {Math.round(plannedTotals.fat)}g
                  </AppText>
                  <AppText tone="muted" variant="caption">{t('nutrition.plannedVsConsumed')}</AppText>
                </View>
              ) : null}
            </View>
          ) : null}

          {tab === 'shopping' ? (
            <View style={{ gap: theme.spacing.sm }}>
              {(shopping.data ?? []).map((item) => (
                <Pressable
                  key={item.id}
                  onPress={() => setPurchased.mutate({ id: item.id, isPurchased: !item.isPurchased })}
                  style={{ alignItems: 'center', backgroundColor: theme.colors.surface, borderColor: theme.colors.border, borderRadius: theme.radius.lg, borderWidth: 1, flexDirection: 'row', gap: theme.spacing.md, padding: theme.spacing.md }}
                >
                  <View style={{ alignItems: 'center', borderColor: item.isPurchased ? theme.colors.accent : theme.colors.border, borderRadius: 999, borderWidth: 2, height: 22, justifyContent: 'center', width: 22 }}>
                    {item.isPurchased ? <AppText style={{ color: theme.colors.accent, fontSize: 12 }}>✓</AppText> : null}
                  </View>
                  <View style={{ flex: 1 }}>
                    <AppText style={{ textDecorationLine: item.isPurchased ? 'line-through' : 'none' }}>{item.name}</AppText>
                    <AppText tone="muted" variant="caption">{item.quantityLabel}</AppText>
                  </View>
                </Pressable>
              ))}
              <AppTextInput onChangeText={setManualName} placeholder={t('nutrition.shoppingItem')} value={manualName} />
              <AppTextInput onChangeText={setManualQty} placeholder={t('nutrition.shoppingQty')} value={manualQty} />
              <AppButton
                label={t('nutrition.addShoppingItem')}
                loading={addItem.isPending}
                onPress={() => {
                  if (!manualName.trim() || !manualQty.trim()) return;
                  addItem.mutate({ name: manualName.trim(), quantityLabel: manualQty.trim() }, { onSuccess: () => { setManualName(''); setManualQty(''); } });
                }}
                variant="secondary"
              />
            </View>
          ) : null}

          {tab === 'customize' && plan.data ? (
            <View style={{ gap: theme.spacing.md }}>
              <AppText tone="muted">{t('nutrition.customizeHint')}</AppText>
              {plan.data.meals.flatMap((meal) => meal.items.map((item) => (
                <View key={item.id} style={{ backgroundColor: theme.colors.surface, borderColor: theme.colors.border, borderRadius: theme.radius.lg, borderWidth: 1, gap: theme.spacing.sm, padding: theme.spacing.md }}>
                  <AppText variant="label">{item.foodName}</AppText>
                  <AppText tone="muted" variant="caption">{Math.round(item.calories)} kcal · P {Math.round(item.protein)} → after replace shown before save</AppText>
                  <AppButton
                    label={t('nutrition.replaceWithTofu')}
                    loading={replace.isPending}
                    onPress={() => replace.mutate({
                      itemId: item.id,
                      foodName: 'Tofu',
                      quantity: item.quantity,
                      unit: item.unit,
                      calories: Math.max(80, item.calories - 40),
                      protein: Math.max(8, item.protein - 2),
                      carbohydrates: item.carbohydrates,
                      fat: Math.max(4, item.fat - 4),
                    })}
                    variant="secondary"
                  />
                </View>
              )))}
            </View>
          ) : null}
        </ScrollView>
      </ScreenState>
    </FeatureGate>
  );
}
