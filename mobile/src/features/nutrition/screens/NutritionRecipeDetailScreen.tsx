import { useRoute, type RouteProp } from '@react-navigation/native';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ScrollView, View } from 'react-native';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { FeatureGate } from '../../../components/access/FeatureGate';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppButton } from '../../../components/ui/AppButton';
import { AppText } from '../../../components/ui/AppText';
import { featureCodes } from '../../../constants/access';
import { errorText } from '../../../services/api/problem';
import { useLogRecipe, useRecipe, useToggleRecipeFavorite } from '../api/queries';
import { localDate } from '../dates';

export function NutritionRecipeDetailScreen() {
  const theme = useTheme();
  const { t } = useTranslation();
  const route = useRoute<RouteProp<AppStackParamList, 'NutritionRecipeDetail'>>();
  const recipe = useRecipe(route.params.recipeId);
  const favorite = useToggleRecipeFavorite();
  const log = useLogRecipe();
  const [servings, setServings] = useState(1);
  const data = recipe.data;

  return (
    <FeatureGate code={featureCodes.nutrition}>
      <ScreenState error={recipe.isError ? errorText(recipe.error, t('common.offline')) : null} loading={recipe.isLoading} onRetry={() => void recipe.refetch()}>
        {data ? (
          <ScrollView contentContainerStyle={{ gap: 12, padding: 20 }}>
            <AppText variant="title">{data.name}</AppText>
            {data.description ? <AppText tone="muted">{data.description}</AppText> : null}
            <AppText>
              {Math.round(data.caloriesPerServing * servings)} kcal · P {Math.round(data.proteinPerServing * servings)} · C {Math.round(data.carbPerServing * servings)} · F {Math.round(data.fatPerServing * servings)}
            </AppText>
            <View style={{ flexDirection: 'row', gap: 8 }}>
              <AppButton label="-" onPress={() => setServings((value) => Math.max(0.5, value - 0.5))} variant="secondary" />
              <AppText style={{ alignSelf: 'center' }}>{servings} {t('nutrition.servings')}</AppText>
              <AppButton label="+" onPress={() => setServings((value) => Math.min(10, value + 0.5))} variant="secondary" />
            </View>
            <AppText variant="label">{t('nutrition.ingredients')}</AppText>
            {data.ingredients.map((item) => (
              <AppText key={item.id} tone="muted">{item.name}: {(item.quantity * servings).toFixed(1)} {item.unit}</AppText>
            ))}
            <AppText variant="label">{t('nutrition.instructions')}</AppText>
            <AppText tone="muted">{data.instructions}</AppText>
            <AppButton
              label={data.isFavorite ? t('nutrition.unfavorite') : t('nutrition.favorite')}
              loading={favorite.isPending}
              onPress={() => favorite.mutate({ id: data.id, isFavorite: !data.isFavorite })}
              variant="secondary"
            />
            <AppButton
              label={t('nutrition.logRecipe')}
              loading={log.isPending}
              onPress={() => log.mutate({ id: data.id, logDate: localDate(), mealType: 'Lunch', servings, clientRequestId: `${data.id}:${localDate()}:${servings}` })}
            />
            {log.isSuccess ? <AppText style={{ color: theme.colors.accent }}>{t('nutrition.saved')}</AppText> : null}
            {log.isError ? <AppText tone="danger">{errorText(log.error, t('common.offline'))}</AppText> : null}
          </ScrollView>
        ) : null}
      </ScreenState>
    </FeatureGate>
  );
}
