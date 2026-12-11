import { useNavigation, useRoute, type RouteProp } from '@react-navigation/native';
import type { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Pressable, ScrollView, View } from 'react-native';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { FeatureGate } from '../../../components/access/FeatureGate';
import { AppText } from '../../../components/ui/AppText';
import { featureCodes } from '../../../constants/access';
import { errorText } from '../../../services/api/problem';
import { useCreateNutritionLog } from '../api/queries';
import { FoodCategoryIcon } from '../components/FoodCategoryIcon';
import { MealSelector } from '../components/MealSelector';
import { QuantityStepper } from '../components/QuantityStepper';
import { StickyPrimaryAction } from '../components/StickyPrimaryAction';
import { localDate } from '../dates';
import { isWeightUnit } from '../foodServing';
import { mealTypes, type MealType } from '../types';

function scale(base: number, quantity: number, basis: number) {
  if (basis <= 0) return 0;
  return Math.round((base * quantity / basis) * 100) / 100;
}

export function NutritionFoodDetailScreen() {
  const theme = useTheme();
  const { t } = useTranslation();
  const navigation = useNavigation<NativeStackNavigationProp<AppStackParamList>>();
  const route = useRoute<RouteProp<AppStackParamList, 'NutritionFoodDetail'>>();
  const params = route.params;
  const save = useCreateNutritionLog();
  const basis = params.basisQuantity > 0 ? params.basisQuantity : 1;
  const weightMode = isWeightUnit(params.unit);
  const startingQuantity = params.initialQuantity && params.initialQuantity > 0
    ? params.initialQuantity
    : weightMode
      ? basis
      : 1;
  const [quantity, setQuantity] = useState(startingQuantity);
  const initialMeal = (params.mealType && mealTypes.includes(params.mealType as MealType) ? params.mealType : 'Lunch') as MealType;
  const [mealType, setMealType] = useState<MealType>(initialMeal);

  const macros = useMemo(() => ({
    calories: scale(params.calories, quantity, basis),
    protein: scale(params.protein, quantity, basis),
    carbohydrates: scale(params.carbohydrates, quantity, basis),
    fat: scale(params.fat, quantity, basis),
  }), [basis, params.calories, params.carbohydrates, params.fat, params.protein, quantity]);

  return (
    <FeatureGate code={featureCodes.nutrition}>
      <View style={{ backgroundColor: theme.colors.background, flex: 1 }}>
        <ScrollView contentContainerStyle={{ gap: theme.spacing.lg, padding: theme.spacing.xl, paddingBottom: theme.spacing.xxl }}>
          <View style={{ alignItems: 'center', gap: theme.spacing.md }}>
            <FoodCategoryIcon kind="grain" size="lg" />
            <AppText style={{ textAlign: 'center' }} variant="title">{params.foodName}</AppText>
            {params.category ? <AppText tone="muted">{params.category}</AppText> : null}
          </View>

          <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: theme.spacing.sm }}>
            {[
              [t('nutrition.calories'), `${macros.calories} kcal`],
              [t('nutrition.protein'), `${macros.protein} g`],
              [t('nutrition.carbohydrates'), `${macros.carbohydrates} g`],
              [t('nutrition.fat'), `${macros.fat} g`],
            ].map(([label, value]) => (
              <View key={String(label)} style={{ backgroundColor: theme.colors.surface, borderColor: theme.colors.border, borderRadius: theme.radius.lg, borderWidth: 1, flexBasis: '47%', flexGrow: 1, gap: 4, padding: theme.spacing.md }}>
                <AppText tone="muted" variant="caption">{label}</AppText>
                <AppText style={{ fontWeight: '700' }} variant="label">{value}</AppText>
              </View>
            ))}
          </View>

          <MealSelector
            label={t('nutrition.selectMeal')}
            mealLabel={(meal) => t(`nutrition.mealTypeValue.${meal}`)}
            onChange={setMealType}
            selectLabel={t('nutrition.selectMeal')}
            value={mealType}
          />

          <View style={{ gap: theme.spacing.sm }}>
            <AppText variant="label">{t('nutrition.servingSize')}</AppText>
            <AppText tone="muted">{params.unit}</AppText>
            <QuantityStepper
              max={weightMode ? 2000 : 20}
              min={weightMode ? 1 : 0.5}
              onChange={setQuantity}
              step={weightMode ? 10 : 0.5}
              value={quantity}
            />
            <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: theme.spacing.sm }}>
              {[0.5, 1, 1.5, 2].map((factor) => (
                <Pressable
                  key={factor}
                  onPress={() => setQuantity(Math.round(startingQuantity * factor * 100) / 100)}
                  style={{ backgroundColor: theme.colors.surfaceMuted, borderRadius: theme.radius.pill, paddingHorizontal: theme.spacing.md, paddingVertical: theme.spacing.sm }}
                >
                  <AppText variant="caption">{factor}x</AppText>
                </Pressable>
              ))}
            </View>
          </View>

          {save.isError ? <AppText tone="danger">{errorText(save.error, t('common.offline'))}</AppText> : null}
          {save.isSuccess ? <AppText tone="accent">{t('nutrition.saved')}</AppText> : null}
        </ScrollView>
        <StickyPrimaryAction
          disabled={save.isPending}
          label={t('nutrition.logThisFood')}
          loading={save.isPending}
          onPress={() => {
            if (save.isPending) return;
            save.mutate({
              logDate: params.date ?? localDate(),
              mealType,
              foodName: params.foodName,
              quantity,
              unit: params.unit,
              calories: macros.calories,
              protein: macros.protein,
              carbohydrates: macros.carbohydrates,
              fat: macros.fat,
              source: 'QuickAdd',
              clientRequestId: `${params.foodName}:${mealType}:${quantity}:${Date.now()}`,
            }, {
              onSuccess: () => navigation.navigate('Tabs', { screen: 'Nutrition' }),
            });
          }}
        />
      </View>
    </FeatureGate>
  );
}
