import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Pressable, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';
import type { NutritionLog, NutritionMealGroup } from '../types';
import { FoodCategoryIcon } from './FoodCategoryIcon';

export function MealSummaryCard({
  meal,
  title,
  onAddPress,
  onLogPress,
  addLabel,
}: {
  meal: NutritionMealGroup;
  title: string;
  onAddPress: () => void;
  onLogPress: (log: NutritionLog) => void;
  addLabel: string;
}) {
  const theme = useTheme();
  const { t } = useTranslation();
  const [expanded, setExpanded] = useState(false);
  const logged = meal.loggedItemCount > 0;
  const planned = meal.hasPlan;
  // Checkmark means food was logged for this meal, not that plan calories were met.
  const complete = logged;
  const preview = meal.logs.map((log) => log.foodName).slice(0, 2).join(', ');

  return (
    <View
      style={{
        backgroundColor: theme.colors.surface,
        borderColor: theme.colors.border,
        borderRadius: theme.radius.lg,
        borderWidth: 1,
        gap: theme.spacing.sm,
        paddingHorizontal: theme.spacing.md,
        paddingVertical: theme.spacing.md,
      }}
    >
      <Pressable
        accessibilityRole="button"
        accessibilityState={{ expanded }}
        accessibilityLabel={`${title}${complete ? ', completed' : ''}`}
        onPress={() => setExpanded((current) => !current)}
        style={{ alignItems: 'center', flexDirection: 'row', gap: theme.spacing.md }}
      >
        <FoodCategoryIcon kind="meal" size="md" />
        <View style={{ flex: 1, gap: 2, minWidth: 0 }}>
          <AppText numberOfLines={1} style={{ fontWeight: '700' }} variant="label">{title}</AppText>
          <AppText numberOfLines={1} tone="muted" variant="caption">
            {logged
              ? (expanded
                ? t('nutrition.mealLoggedHint', { count: meal.loggedItemCount })
                : (preview || t('nutrition.mealLoggedHint', { count: meal.loggedItemCount })))
              : planned
                ? t('nutrition.plannedNotLogged')
                : addLabel}
          </AppText>
          <AppText tone="muted" variant="caption">
            {Math.round(meal.loggedCalories)} kcal{meal.plannedCalories != null ? ` · Plan ${Math.round(meal.plannedCalories)}` : ''}
          </AppText>
        </View>
        <View
          style={{
            alignItems: 'center',
            borderColor: complete ? theme.colors.accent : theme.colors.border,
            borderRadius: 999,
            borderWidth: 2,
            height: 24,
            justifyContent: 'center',
            width: 24,
          }}
        >
          {complete ? <AppText style={{ color: theme.colors.accent, fontSize: 12, fontWeight: '700' }}>✓</AppText> : null}
        </View>
      </Pressable>

      {expanded ? (
        <>
          {meal.logs.map((log) => (
            <Pressable
              key={log.id}
              accessibilityRole="button"
              accessibilityLabel={`${log.foodName}, ${Math.round(log.calories)} kcal`}
              onPress={() => onLogPress(log)}
              style={{
                backgroundColor: theme.colors.surfaceMuted,
                borderRadius: theme.radius.md,
                gap: 2,
                paddingHorizontal: theme.spacing.md,
                paddingVertical: theme.spacing.sm,
              }}
            >
              <AppText numberOfLines={1} style={{ fontWeight: '600' }}>{log.foodName}</AppText>
              <AppText tone="muted" variant="caption">
                {log.quantity} {log.unit} · {Math.round(log.calories)} kcal
              </AppText>
            </Pressable>
          ))}

          <Pressable
            accessibilityRole="button"
            accessibilityLabel={addLabel}
            onPress={onAddPress}
            style={{
              alignItems: 'center',
              borderColor: theme.colors.border,
              borderRadius: theme.radius.md,
              borderStyle: 'dashed',
              borderWidth: 1,
              paddingVertical: theme.spacing.sm,
            }}
          >
            <AppText style={{ fontWeight: '600' }} tone="accent">+ {addLabel}</AppText>
          </Pressable>
        </>
      ) : null}
    </View>
  );
}
