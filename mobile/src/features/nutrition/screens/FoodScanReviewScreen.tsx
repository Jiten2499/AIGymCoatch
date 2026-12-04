import { useNavigation, useRoute, type RouteProp } from '@react-navigation/native';
import type { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Pressable, ScrollView, View } from 'react-native';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { FeatureGate } from '../../../components/access/FeatureGate';
import { AppText } from '../../../components/ui/AppText';
import { AppTextInput } from '../../../components/ui/AppTextInput';
import { featureCodes } from '../../../constants/access';
import { errorText } from '../../../services/api/problem';
import { useConfirmFoodScan } from '../api/queries';
import { FoodCategoryIcon } from '../components/FoodCategoryIcon';
import { MealSelector } from '../components/MealSelector';
import { QuantityStepper } from '../components/QuantityStepper';
import { StickyPrimaryAction } from '../components/StickyPrimaryAction';
import type { FoodScanCandidate, FoodScanConfirmItem, MealType } from '../types';

type EditableItem = {
  key: string;
  foodName: string;
  foodId: string | null;
  quantity: number;
  unit: string;
  weightGrams: number;
  calories: number;
  protein: number;
  carbohydrates: number;
  fat: number;
  notes: string;
  matchStatus: string;
  nutritionFromCatalogue: boolean;
  caloriesPer100g: number | null;
  proteinPer100g: number | null;
  carbsPer100g: number | null;
  fatPer100g: number | null;
};

function toEditable(items: FoodScanCandidate[]): EditableItem[] {
  return items.map((item, index) => {
    const weight = item.estimatedWeightGrams && item.estimatedWeightGrams > 0
      ? item.estimatedWeightGrams
      : Math.max(1, item.estimatedQuantity) * 100;
    const matched = item.candidates.find((candidate) => candidate.id === item.matchedFoodId) ?? item.candidates[0];
    return {
      key: `${item.detectedName}-${index}`,
      foodName: item.matchedFoodName ?? item.detectedName,
      foodId: item.matchedFoodId,
      quantity: item.estimatedQuantity > 0 ? item.estimatedQuantity : 1,
      unit: item.unit || 'g',
      weightGrams: weight,
      calories: item.calories ?? 0,
      protein: item.protein ?? 0,
      carbohydrates: item.carbohydrates ?? 0,
      fat: item.fat ?? 0,
      notes: item.notes ?? '',
      matchStatus: item.matchStatus,
      nutritionFromCatalogue: item.nutritionFromCatalogue,
      caloriesPer100g: matched?.caloriesPer100g ?? null,
      proteinPer100g: matched?.proteinPer100g ?? null,
      carbsPer100g: matched?.carbohydratesPer100g ?? null,
      fatPer100g: matched?.fatPer100g ?? null,
    };
  });
}

function scaleFromCatalogue(item: EditableItem, grams: number): EditableItem {
  if (!item.nutritionFromCatalogue || item.caloriesPer100g == null) {
    return { ...item, weightGrams: grams };
  }
  const ratio = grams / 100;
  return {
    ...item,
    weightGrams: grams,
    calories: Math.round(item.caloriesPer100g * ratio * 100) / 100,
    protein: Math.round((item.proteinPer100g ?? 0) * ratio * 100) / 100,
    carbohydrates: Math.round((item.carbsPer100g ?? 0) * ratio * 100) / 100,
    fat: Math.round((item.fatPer100g ?? 0) * ratio * 100) / 100,
  };
}

export function FoodScanReviewScreen() {
  const theme = useTheme();
  const { t } = useTranslation();
  const navigation = useNavigation<NativeStackNavigationProp<AppStackParamList>>();
  const route = useRoute<RouteProp<AppStackParamList, 'FoodScanReview'>>();
  const confirm = useConfirmFoodScan();
  const [mealType, setMealType] = useState<MealType>(route.params.mealType);
  const [items, setItems] = useState(() => toEditable(route.params.analysis.detectedFoods));
  const [skippedClarification, setSkippedClarification] = useState(false);
  const questions = route.params.analysis.clarificationQuestions;

  const totals = useMemo(() => items.reduce(
    (acc, item) => ({
      calories: acc.calories + item.calories,
      protein: acc.protein + item.protein,
      carbohydrates: acc.carbohydrates + item.carbohydrates,
      fat: acc.fat + item.fat,
    }),
    { calories: 0, protein: 0, carbohydrates: 0, fat: 0 },
  ), [items]);

  const save = () => {
    if (confirm.isPending || items.length === 0) return;
    const payload: FoodScanConfirmItem[] = items.map((item) => ({
      foodName: item.foodName.trim(),
      foodId: item.foodId,
      quantity: item.quantity,
      unit: item.unit,
      weightGrams: item.weightGrams,
      calories: item.calories,
      protein: item.protein,
      carbohydrates: item.carbohydrates,
      fat: item.fat,
      notes: item.notes || null,
    }));
    confirm.mutate({
      logDate: route.params.date,
      mealType,
      clientRequestId: `food-scan:${Date.now()}`,
      items: payload,
    }, {
      onSuccess: () => navigation.navigate('Tabs', { screen: 'Nutrition' }),
    });
  };

  return (
    <FeatureGate code={featureCodes.nutrition}>
      <View style={{ backgroundColor: theme.colors.background, flex: 1 }}>
        <ScrollView contentContainerStyle={{ gap: theme.spacing.lg, padding: theme.spacing.xl, paddingBottom: theme.spacing.xxl }}>
          <AppText tone="muted">{t('nutrition.reviewSubtitle')}</AppText>

          {route.params.analysis.analysisStatus === 'NoFoodDetected' || items.length === 0 ? (
            <View style={{ backgroundColor: theme.colors.surface, borderColor: theme.colors.border, borderRadius: theme.radius.lg, borderWidth: 1, gap: theme.spacing.md, padding: theme.spacing.lg }}>
              <AppText>{t('nutrition.scanNoFood')}</AppText>
              <Pressable onPress={() => navigation.navigate('FoodSearch', { mealType, date: route.params.date })}>
                <AppText tone="accent">{t('nutrition.searchFood')}</AppText>
              </Pressable>
            </View>
          ) : null}

          {questions.length > 0 && !skippedClarification ? (
            <View style={{ backgroundColor: theme.colors.surface, borderColor: theme.colors.border, borderRadius: theme.radius.lg, borderWidth: 1, gap: theme.spacing.sm, padding: theme.spacing.md }}>
              <AppText variant="label">{t('nutrition.clarificationTitle')}</AppText>
              {questions.map((question) => (
                <AppText key={question.question} tone="muted" variant="caption">• {question.question}</AppText>
              ))}
              <Pressable onPress={() => setSkippedClarification(true)}>
                <AppText tone="accent">{t('nutrition.skipClarification')}</AppText>
              </Pressable>
            </View>
          ) : null}

          <MealSelector
            label={t('nutrition.selectMeal')}
            mealLabel={(meal) => t(`nutrition.mealTypeValue.${meal}`)}
            onChange={setMealType}
            selectLabel={t('nutrition.selectMeal')}
            value={mealType}
          />
          <AppText tone="muted" variant="caption">{route.params.date}</AppText>

          {items.map((item, index) => (
            <View key={item.key} style={{ backgroundColor: theme.colors.surface, borderColor: theme.colors.border, borderRadius: theme.radius.lg, borderWidth: 1, gap: theme.spacing.sm, padding: theme.spacing.md }}>
              <View style={{ alignItems: 'center', flexDirection: 'row', gap: theme.spacing.md }}>
                <FoodCategoryIcon kind="meal" size="md" />
                <View style={{ flex: 1, gap: 2 }}>
                  <AppTextInput
                    accessibilityLabel={t('nutrition.foodName')}
                    onChangeText={(value) => setItems((current) => current.map((row, rowIndex) => rowIndex === index ? { ...row, foodName: value } : row))}
                    value={item.foodName}
                  />
                  <AppText tone="muted" variant="caption">{item.matchStatus}{item.notes ? ` · ${item.notes}` : ''}</AppText>
                </View>
                <Pressable onPress={() => setItems((current) => current.filter((_, rowIndex) => rowIndex !== index))}>
                  <AppText tone="danger">✕</AppText>
                </Pressable>
              </View>
              <AppText variant="caption">{t('nutrition.servingSize')} (g)</AppText>
              <QuantityStepper
                max={1000}
                min={10}
                onChange={(grams) => setItems((current) => current.map((row, rowIndex) => rowIndex === index ? scaleFromCatalogue(row, grams) : row))}
                step={10}
                value={item.weightGrams}
              />
              {!item.nutritionFromCatalogue ? (
                <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: theme.spacing.sm }}>
                  {([
                    ['calories', item.calories],
                    ['protein', item.protein],
                    ['carbohydrates', item.carbohydrates],
                    ['fat', item.fat],
                  ] as const).map(([field, value]) => (
                    <View key={field} style={{ flexBasis: '47%', flexGrow: 1 }}>
                      <AppText variant="caption">{t(`nutrition.${field}`)}</AppText>
                      <AppTextInput
                        keyboardType="decimal-pad"
                        onChangeText={(text) => setItems((current) => current.map((row, rowIndex) => rowIndex === index ? { ...row, [field]: Number(text) || 0 } : row))}
                        value={String(value)}
                      />
                    </View>
                  ))}
                </View>
              ) : (
                <AppText tone="muted" variant="caption">
                  {Math.round(item.calories)} kcal · P {Math.round(item.protein)} · C {Math.round(item.carbohydrates)} · F {Math.round(item.fat)}
                </AppText>
              )}
            </View>
          ))}

          <View style={{ backgroundColor: theme.colors.surfaceMuted, borderRadius: theme.radius.lg, gap: 4, padding: theme.spacing.md }}>
            <AppText variant="label">{t('nutrition.estimatedTotals')}</AppText>
            <AppText>
              {Math.round(totals.calories)} kcal · P {Math.round(totals.protein)}g · C {Math.round(totals.carbohydrates)}g · F {Math.round(totals.fat)}g
            </AppText>
            <AppText tone="muted" variant="caption">{t('nutrition.estimateDisclaimer')}</AppText>
          </View>

          {confirm.isError ? <AppText tone="danger">{errorText(confirm.error, t('common.offline'))}</AppText> : null}
          {confirm.isSuccess ? <AppText tone="accent">{t('nutrition.saved')}</AppText> : null}
        </ScrollView>
        <StickyPrimaryAction
          disabled={confirm.isPending || items.length === 0}
          label={t('nutrition.confirmLogMeal')}
          loading={confirm.isPending}
          onPress={save}
        />
      </View>
    </FeatureGate>
  );
}
