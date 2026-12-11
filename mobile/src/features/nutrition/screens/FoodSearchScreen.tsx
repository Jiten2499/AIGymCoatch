import { useNavigation, useRoute, type RouteProp } from '@react-navigation/native';
import type { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Pressable, ScrollView, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { FeatureGate } from '../../../components/access/FeatureGate';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppButton } from '../../../components/ui/AppButton';
import { AppText } from '../../../components/ui/AppText';
import { featureCodes } from '../../../constants/access';
import { errorText } from '../../../services/api/problem';
import { useWorkspaceFeatures } from '../../licensing/api/featureQuery';
import { ChatSearchField } from '../../chat/components/ChatSearchField';
import { useFoodSearch } from '../api/queries';
import { AiNutritionUpgradeDialog } from '../components/AiNutritionUpgradeDialog';
import { FoodCategoryIcon } from '../components/FoodCategoryIcon';
import { FoodFilterChips } from '../components/FoodFilterChips';
import { FoodListItem } from '../components/FoodListItem';
import { MealSelector } from '../components/MealSelector';
import { localDate } from '../dates';
import { foodDetailParamsFromCatalogue } from '../foodServing';
import { mealTypes, type MealType } from '../types';

export function FoodSearchScreen() {
  const theme = useTheme();
  const { t } = useTranslation();
  const insets = useSafeAreaInsets();
  const navigation = useNavigation<NativeStackNavigationProp<AppStackParamList>>();
  const route = useRoute<RouteProp<AppStackParamList, 'FoodSearch'>>();
  const [term, setTerm] = useState('');
  const [debounced, setDebounced] = useState('');
  const [filter, setFilter] = useState(route.params?.filter ?? 'all');
  const initialMeal = (route.params?.mealType && mealTypes.includes(route.params.mealType as MealType)
    ? route.params.mealType
    : 'Breakfast') as MealType;
  const [mealType, setMealType] = useState<MealType>(initialMeal);
  const [upgradeVisible, setUpgradeVisible] = useState(false);
  const features = useWorkspaceFeatures();
  const canScanFood = features.data?.[featureCodes.aiNutrition] === true;
  const search = useFoodSearch(debounced);

  const openFoodScan = () => {
    if (!canScanFood) {
      setUpgradeVisible(true);
      return;
    }
    navigation.navigate('FoodScan', { mealType, date: route.params?.date ?? localDate() });
  };

  useEffect(() => {
    const timer = setTimeout(() => setDebounced(term.trim()), 300);
    return () => clearTimeout(timer);
  }, [term]);

  const filters = [
    { id: 'all', label: t('nutrition.all') },
    { id: 'recent', label: t('nutrition.recent') },
    { id: 'favorites', label: t('nutrition.favorites') },
    { id: 'my', label: t('nutrition.myFoods') },
    { id: 'high-protein', label: t('nutrition.highProtein') },
    { id: 'low-carb', label: t('nutrition.lowCarb') },
    { id: 'vegetarian', label: t('nutrition.vegetarian') },
    { id: 'vegan', label: t('nutrition.vegan') },
  ];

  const openQuickAdd = () => navigation.navigate('LogMeal', { mealType, date: route.params?.date ?? localDate() });

  return (
    <FeatureGate code={featureCodes.nutrition}>
      <ScreenState error={search.isError ? errorText(search.error, t('common.offline')) : null} loading={search.isLoading && !search.data} onRetry={() => void search.refetch()}>
        <ScrollView
          contentContainerStyle={{
            gap: theme.spacing.lg,
            paddingBottom: Math.max(insets.bottom, theme.spacing.xxl),
            paddingHorizontal: theme.spacing.xl,
            paddingTop: theme.spacing.md,
          }}
          keyboardShouldPersistTaps="handled"
          style={{ backgroundColor: theme.colors.background, flex: 1 }}
        >
          <AppText tone="muted">{t('nutrition.logFoodSubtitle')}</AppText>

          <MealSelector
            label={t('nutrition.selectMeal')}
            mealLabel={(meal) => t(`nutrition.mealTypeValue.${meal}`)}
            onChange={setMealType}
            selectLabel={t('nutrition.selectMeal')}
            value={mealType}
          />

          <View style={{ alignItems: 'center', flexDirection: 'row', gap: theme.spacing.sm }}>
            <View style={{ flex: 1 }}>
              <ChatSearchField
                accessibilityLabel={t('nutrition.searchFood')}
                clearLabel={t('chat.clearSearch')}
                onChangeText={setTerm}
                placeholder={t('nutrition.searchFoodPlaceholder')}
                value={term}
              />
            </View>
            <Pressable
              accessibilityLabel={t('nutrition.filters')}
              accessibilityRole="button"
              onPress={() => setFilter((current) => (current === 'all' ? 'high-protein' : 'all'))}
              style={{
                alignItems: 'center',
                backgroundColor: theme.colors.surface,
                borderColor: theme.colors.border,
                borderRadius: theme.radius.lg,
                borderWidth: 1,
                height: 48,
                justifyContent: 'center',
                width: 48,
              }}
            >
              <FoodCategoryIcon kind="progress" size="sm" />
            </Pressable>
          </View>

          <FoodFilterChips onChange={setFilter} options={filters} value={filter} />

          {search.data?.available && (search.data.items?.length ?? 0) > 0 ? (
            <View style={{ gap: theme.spacing.sm }}>
              {search.data.items.map((food) => (
                <FoodListItem
                  key={food.id}
                  addLabel={t('nutrition.addFood')}
                  macros={`${Math.round(food.caloriesPer100g)} kcal · P ${Math.round(food.proteinPer100g)} · C ${Math.round(food.carbohydratesPer100g)} · F ${Math.round(food.fatPer100g)}`}
                  name={food.name}
                  onAdd={() => navigation.navigate(
                    'NutritionFoodDetail',
                    foodDetailParamsFromCatalogue(food, mealType, route.params?.date ?? localDate()),
                  )}
                  subtitle={`${food.category}${food.preparation ? ` · ${food.preparation}` : ''} · ${food.defaultServingGrams} g / ${food.defaultUnit}`}
                />
              ))}
            </View>
          ) : (
            <View
              style={{
                alignItems: 'center',
                backgroundColor: theme.colors.surface,
                borderColor: theme.colors.border,
                borderRadius: theme.radius.lg,
                borderWidth: 1,
                gap: theme.spacing.md,
                paddingHorizontal: theme.spacing.lg,
                paddingVertical: theme.spacing.xl,
              }}
            >
              <FoodCategoryIcon kind="search" size="lg" />
              <AppText style={{ textAlign: 'center' }} variant="label">
                {search.data?.reason || t('nutrition.catalogueUnavailable')}
              </AppText>
              <AppText style={{ textAlign: 'center' }} tone="muted" variant="caption">
                {t('nutrition.catalogueHint')}
              </AppText>
              <View style={{ alignSelf: 'stretch', gap: theme.spacing.sm, marginTop: theme.spacing.sm }}>
                <AppButton label={t('nutrition.useQuickAdd')} onPress={openQuickAdd} />
                <AppButton label={t('nutrition.aiFoodScan')} onPress={openFoodScan} variant="secondary" />
                <AppButton label={t('nutrition.scanBarcode')} onPress={() => navigation.navigate('FoodBarcode')} variant="secondary" />
              </View>
            </View>
          )}
        </ScrollView>
      </ScreenState>
      <AiNutritionUpgradeDialog
        onBuyPlan={() => navigation.navigate('PersonalPlans')}
        onClose={() => setUpgradeVisible(false)}
        visible={upgradeVisible}
      />
    </FeatureGate>
  );
}
