import { useNavigation, useRoute, type RouteProp } from '@react-navigation/native';
import type { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Image, Pressable, ScrollView, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppButton } from '../../../components/ui/AppButton';
import { AppText } from '../../../components/ui/AppText';
import { featureCodes } from '../../../constants/access';
import { errorText } from '../../../services/api/problem';
import { useWorkspaceFeatures } from '../../licensing/api/featureQuery';
import { useAnalyzeFoodScan } from '../api/queries';
import { FoodCategoryIcon } from '../components/FoodCategoryIcon';
import { MealSelector } from '../components/MealSelector';
import { StickyPrimaryAction } from '../components/StickyPrimaryAction';
import { localDate } from '../dates';
import { pickFoodPhoto, type PickedFoodPhoto } from '../foodScanPhoto';
import { mealTypes, type MealType } from '../types';

export function FoodScanScreen() {
  const theme = useTheme();
  const { t } = useTranslation();
  const insets = useSafeAreaInsets();
  const navigation = useNavigation<NativeStackNavigationProp<AppStackParamList>>();
  const route = useRoute<RouteProp<AppStackParamList, 'FoodScan'>>();
  const features = useWorkspaceFeatures();
  const analyze = useAnalyzeFoodScan();
  const initialMeal = (route.params?.mealType && mealTypes.includes(route.params.mealType as MealType)
    ? route.params.mealType
    : 'Lunch') as MealType;
  const [mealType, setMealType] = useState<MealType>(initialMeal);
  const [photo, setPhoto] = useState<PickedFoodPhoto | null>(null);
  const [pickError, setPickError] = useState<string | null>(null);
  const [phase, setPhase] = useState<'ready' | 'uploading' | 'identifying' | 'matching' | 'calculating'>('ready');

  if (features.isLoading) {
    return <ScreenState loading />;
  }

  if (features.isError) {
    return <ScreenState error={errorText(features.error, t('common.offline'))} onRetry={() => void features.refetch()} />;
  }

  if (features.data?.[featureCodes.aiNutrition] !== true) {
    return (
      <View style={{ backgroundColor: theme.colors.background, flex: 1, gap: theme.spacing.lg, justifyContent: 'center', padding: theme.spacing.xl }}>
        <AppText variant="title">{t('nutrition.aiFoodScan')}</AppText>
        <AppText tone="muted">{t('nutrition.scanRequiresSubscription')}</AppText>
        <AppButton label={t('nutrition.buyGrowFitPlan')} onPress={() => navigation.navigate('PersonalPlans')} />
        <AppButton label={t('common.cancel')} onPress={() => navigation.goBack()} variant="secondary" />
      </View>
    );
  }

  const pick = async (source: 'camera' | 'library') => {
    setPickError(null);
    const result = await pickFoodPhoto(source);
    if (!result) return;
    if ('error' in result) {
      setPickError(t(`nutrition.scanPhotoError.${result.error}`));
      return;
    }
    setPhoto(result);
  };

  const submit = async () => {
    if (!photo || analyze.isPending) return;
    setPhase('uploading');
    const timers = [
      setTimeout(() => setPhase('identifying'), 400),
      setTimeout(() => setPhase('matching'), 1800),
      setTimeout(() => setPhase('calculating'), 2800),
    ];
    try {
      const result = await analyze.mutateAsync({
        uri: photo.uri,
        mimeType: photo.mimeType,
        fileName: photo.fileName,
        mealType,
      });
      navigation.replace('FoodScanReview', {
        analysis: result,
        mealType,
        date: route.params?.date ?? localDate(),
      });
    } catch {
      setPhase('ready');
    } finally {
      timers.forEach(clearTimeout);
    }
  };

  const phaseLabel = {
    ready: t('nutrition.scanReady'),
    uploading: t('nutrition.scanUploading'),
    identifying: t('nutrition.scanIdentifying'),
    matching: t('nutrition.scanMatching'),
    calculating: t('nutrition.scanCalculating'),
  }[phase];

  return (
    <View style={{ backgroundColor: theme.colors.background, flex: 1 }}>
      <ScrollView contentContainerStyle={{ gap: theme.spacing.lg, padding: theme.spacing.xl, paddingBottom: theme.spacing.xxl + insets.bottom }}>
        <AppText tone="muted">{t('nutrition.scanSubtitle')}</AppText>

        <MealSelector
          label={t('nutrition.selectMeal')}
          mealLabel={(meal) => t(`nutrition.mealTypeValue.${meal}`)}
          onChange={setMealType}
          selectLabel={t('nutrition.selectMeal')}
          value={mealType}
        />

        <View style={{ flexDirection: 'row', gap: theme.spacing.sm }}>
          <Pressable
            accessibilityRole="button"
            onPress={() => { void pick('camera'); }}
            style={{ alignItems: 'center', backgroundColor: theme.colors.accent, borderRadius: theme.radius.lg, flex: 1, gap: theme.spacing.sm, minHeight: 96, justifyContent: 'center', padding: theme.spacing.md }}
          >
            <FoodCategoryIcon accent kind="scan" size="md" />
            <AppText style={{ color: theme.colors.onAccent, fontWeight: '700', textAlign: 'center' }}>{t('nutrition.takePhoto')}</AppText>
          </Pressable>
          <Pressable
            accessibilityRole="button"
            onPress={() => { void pick('library'); }}
            style={{ alignItems: 'center', backgroundColor: theme.colors.surface, borderColor: theme.colors.border, borderRadius: theme.radius.lg, borderWidth: 1, flex: 1, gap: theme.spacing.sm, minHeight: 96, justifyContent: 'center', padding: theme.spacing.md }}
          >
            <FoodCategoryIcon kind="foods" size="md" />
            <AppText style={{ fontWeight: '700', textAlign: 'center' }}>{t('nutrition.chooseGallery')}</AppText>
          </Pressable>
        </View>

        {photo ? (
          <View style={{ gap: theme.spacing.sm }}>
            <Image accessibilityIgnoresInvertColors source={{ uri: photo.uri }} style={{ backgroundColor: theme.colors.surfaceMuted, borderRadius: theme.radius.lg, height: 220, width: '100%' }} />
            <AppButton label={t('nutrition.retakePhoto')} onPress={() => setPhoto(null)} variant="secondary" />
          </View>
        ) : (
          <View style={{ backgroundColor: theme.colors.surface, borderColor: theme.colors.border, borderRadius: theme.radius.lg, borderWidth: 1, gap: theme.spacing.sm, padding: theme.spacing.lg }}>
            <AppText variant="label">{t('nutrition.scanTipsTitle')}</AppText>
            {[t('nutrition.scanTip1'), t('nutrition.scanTip2'), t('nutrition.scanTip3'), t('nutrition.scanTip4'), t('nutrition.scanTip5')].map((tip) => (
              <AppText key={tip} tone="muted" variant="caption">• {tip}</AppText>
            ))}
          </View>
        )}

        <AppText tone="muted" variant="caption">{t('nutrition.scanPrivacy')}</AppText>
        {pickError ? <AppText tone="danger">{pickError}</AppText> : null}
        {analyze.isError ? <AppText accessibilityRole="alert" tone="danger">{errorText(analyze.error, t('nutrition.scanUnavailable'))}</AppText> : null}
        {analyze.isPending ? <AppText tone="accent">{phaseLabel}</AppText> : null}
      </ScrollView>
      <StickyPrimaryAction
        disabled={!photo || analyze.isPending}
        label={analyze.isPending ? phaseLabel : t('nutrition.analyzeFood')}
        loading={analyze.isPending}
        onPress={() => { void submit(); }}
      />
    </View>
  );
}
