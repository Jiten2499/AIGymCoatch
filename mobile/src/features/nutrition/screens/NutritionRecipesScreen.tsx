import { useNavigation } from '@react-navigation/native';
import type { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { FlatList, Pressable, View } from 'react-native';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { FeatureGate } from '../../../components/access/FeatureGate';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppText } from '../../../components/ui/AppText';
import { AppTextInput } from '../../../components/ui/AppTextInput';
import { featureCodes } from '../../../constants/access';
import { errorText } from '../../../services/api/problem';
import { useRecipes } from '../api/queries';
import { FoodFilterChips } from '../components/FoodFilterChips';

const tagIds = ['all', 'High Protein', 'Vegetarian', 'Vegan', 'Low Carb', 'Breakfast'] as const;

export function NutritionRecipesScreen() {
  const theme = useTheme();
  const { t } = useTranslation();
  const navigation = useNavigation<NativeStackNavigationProp<AppStackParamList>>();
  const [search, setSearch] = useState('');
  const [tagId, setTagId] = useState<string>('all');
  const tag = tagId === 'all' ? null : tagId;
  const recipes = useRecipes(search.trim(), tag);
  const chipOptions = useMemo(
    () => tagIds.map((id) => ({ id, label: id === 'all' ? t('nutrition.all') : id })),
    [t],
  );

  return (
    <FeatureGate code={featureCodes.nutrition}>
      <ScreenState
        error={recipes.isError ? errorText(recipes.error, t('common.offline')) : null}
        loading={recipes.isLoading && !recipes.data}
        onRetry={() => void recipes.refetch()}
      >
        <View style={{ backgroundColor: theme.colors.background, flex: 1, gap: theme.spacing.md, paddingHorizontal: theme.spacing.xl, paddingTop: theme.spacing.md }}>
          <AppTextInput
            accessibilityLabel={t('nutrition.searchRecipes')}
            onChangeText={setSearch}
            placeholder={t('nutrition.searchRecipes')}
            value={search}
          />
          <FoodFilterChips onChange={setTagId} options={chipOptions} value={tagId} />
          <FlatList
            data={recipes.data?.items ?? []}
            keyExtractor={(item) => item.id}
            showsVerticalScrollIndicator={false}
            contentContainerStyle={{ gap: theme.spacing.sm, paddingBottom: theme.spacing.xxl }}
            ListEmptyComponent={<AppText tone="muted">{t('nutrition.noRecipes')}</AppText>}
            renderItem={({ item }) => {
              const minutes = item.preparationTimeMinutes + item.cookingTimeMinutes;
              return (
                <Pressable
                  accessibilityRole="button"
                  accessibilityLabel={item.name}
                  onPress={() => navigation.navigate('NutritionRecipeDetail', { recipeId: item.id })}
                  style={{
                    backgroundColor: theme.colors.surface,
                    borderColor: theme.colors.border,
                    borderRadius: theme.radius.lg,
                    borderWidth: 1,
                    gap: theme.spacing.xs,
                    paddingHorizontal: theme.spacing.md,
                    paddingVertical: theme.spacing.md,
                  }}
                >
                  <View style={{ alignItems: 'center', flexDirection: 'row', gap: theme.spacing.sm }}>
                    <AppText numberOfLines={2} style={{ flex: 1, fontWeight: '700' }} variant="label">{item.name}</AppText>
                    <AppText accessibilityLabel={item.isFavorite ? t('nutrition.favorites') : undefined} style={{ fontSize: 18 }}>
                      {item.isFavorite ? '♥' : '♡'}
                    </AppText>
                  </View>
                  <AppText tone="muted" variant="caption">
                    {Math.round(item.caloriesPerServing)} kcal · P {Math.round(item.proteinPerServing)} g · {minutes} min
                  </AppText>
                </Pressable>
              );
            }}
          />
        </View>
      </ScreenState>
    </FeatureGate>
  );
}
