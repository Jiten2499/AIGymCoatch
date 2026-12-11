import { useFocusEffect, useNavigation } from '@react-navigation/native';
import type { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { useCallback, useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ActivityIndicator, Pressable, ScrollView, View } from 'react-native';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { FeatureGate } from '../../../components/access/FeatureGate';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppButton } from '../../../components/ui/AppButton';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { featureCodes } from '../../../constants/access';
import { errorText } from '../../../services/api/problem';
import { formatNumber } from '../../../services/localization/format';
import { useWorkspaceFeatures } from '../../licensing/api/featureQuery';
import { useCalculateNutritionGoals, useNutritionGoals, useSaveNutritionGoals } from '../api/queries';
import { AiNutritionUpgradeDialog } from '../components/AiNutritionUpgradeDialog';
import { FoodCategoryIcon } from '../components/FoodCategoryIcon';
import { NutritionGoalsManualSheet, reconcileManualTargets, type ManualTargets } from '../components/NutritionGoalsManualSheet';
import { AssessmentSummaryCard, GoalSelectorCard, MetaRow } from '../components/NutritionGoalsSections';
import { StickyPrimaryAction } from '../components/StickyPrimaryAction';
import type { DietaryPreference, NutritionGoalKind, NutritionGoalPace, NutritionGoalsCalculation, NutritionGoalsExplanation } from '../types';

type DraftTargets = {
  calories: number;
  protein: number;
  carbs: number;
  fat: number;
  water: number;
  meals: number;
  mode: 'Automatic' | 'Manual';
  overrides: string[];
  explanation: NutritionGoalsExplanation | null;
  bmr: number | null;
  tdee: number | null;
  adjustment: number | null;
  recommended: number | null;
  recommendedProtein: number | null;
  recommendedCarbs: number | null;
  recommendedFat: number | null;
  recommendedWater: number | null;
  algorithm: string | null;
  warnings: string[];
  assumptions: string[];
  aiProvider: string | null;
  aiModel: string | null;
  aiPromptVersion: string | null;
  aiAssessmentSnapshotJson: string | null;
  aiRawRecommendationJson: string | null;
  aiValidatedRecommendationJson: string | null;
  aiValidationStatus: string | null;
  aiGeneratedAt: string | null;
};

function defaultPace(goal: NutritionGoalKind): NutritionGoalPace {
  if (goal === 'LoseFat') return 'Gentle';
  if (goal === 'BuildMuscle') return 'Gradual';
  return 'Maintain';
}

function applyCalculation(calc: NutritionGoalsCalculation, meals: number): DraftTargets | null {
  if (!calc.succeeded || calc.dailyCalorieTarget == null || calc.proteinGrams == null || calc.carbohydrateGrams == null || calc.fatGrams == null || calc.waterTargetMl == null) {
    return null;
  }
  return {
    calories: calc.dailyCalorieTarget,
    protein: calc.proteinGrams,
    carbs: calc.carbohydrateGrams,
    fat: calc.fatGrams,
    water: calc.waterTargetMl,
    meals,
    mode: 'Automatic',
    overrides: [],
    explanation: calc.explanation,
    bmr: calc.bmr,
    tdee: calc.tdee,
    adjustment: calc.calorieAdjustment,
    recommended: calc.recommendedCalories,
    recommendedProtein: calc.proteinGrams,
    recommendedCarbs: calc.carbohydrateGrams,
    recommendedFat: calc.fatGrams,
    recommendedWater: calc.waterTargetMl,
    algorithm: calc.algorithmVersion,
    warnings: calc.warnings ?? [],
    assumptions: calc.assumptions ?? [],
    aiProvider: calc.aiProvider ?? null,
    aiModel: calc.aiModel ?? null,
    aiPromptVersion: calc.promptVersion ?? null,
    aiAssessmentSnapshotJson: calc.assessmentSnapshotJson ?? null,
    aiRawRecommendationJson: calc.rawRecommendationJson ?? null,
    aiValidatedRecommendationJson: calc.validatedRecommendationJson ?? null,
    aiValidationStatus: calc.validationStatus ?? null,
    aiGeneratedAt: calc.generatedAt ?? null,
  };
}

export function NutritionProfileScreen() {
  const theme = useTheme();
  const { t, i18n } = useTranslation();
  const navigation = useNavigation<NativeStackNavigationProp<AppStackParamList>>();
  const features = useWorkspaceFeatures();
  const goals = useNutritionGoals();
  const calculate = useCalculateNutritionGoals();
  const save = useSaveNutritionGoals();
  const aiEnabled = features.data?.[featureCodes.aiNutrition] === true;
  const [goal, setGoal] = useState<NutritionGoalKind>('MaintainWeight');
  const [pace, setPace] = useState<NutritionGoalPace>('Maintain');
  const [draft, setDraft] = useState<DraftTargets | null>(null);
  const [manualOpen, setManualOpen] = useState(false);
  const [manual, setManual] = useState<ManualTargets>({ calories: '', protein: '', carbs: '', fat: '', water: '', meals: '' });
  const [manualError, setManualError] = useState<string | null>(null);
  const [calcError, setCalcError] = useState<string | null>(null);
  const [upgradeVisible, setUpgradeVisible] = useState(false);

  useFocusEffect(useCallback(() => { void goals.refetch(); }, [goals.refetch]));

  useEffect(() => {
    if (!goals.data) return;
    const nextGoal = goals.data.nutritionGoal
      ?? (goals.data.assessment.primaryGoal === 'WeightLoss' ? 'LoseFat' : goals.data.assessment.primaryGoal === 'MuscleGain' ? 'BuildMuscle' : 'MaintainWeight');
    const nextPace = goals.data.goalPace ?? defaultPace(nextGoal);
    setGoal(nextGoal);
    setPace(nextPace);
    setDraft({
      calories: goals.data.profile.dailyCalorieTarget,
      protein: goals.data.profile.proteinTarget,
      carbs: goals.data.profile.carbTarget,
      fat: goals.data.profile.fatTarget,
      water: goals.data.profile.waterTargetMl,
      meals: goals.data.assessment.mealsPerDay ?? goals.data.profile.mealFrequency,
      mode: goals.data.calculationMode,
      overrides: goals.data.manualOverrideFields,
      explanation: goals.data.explanation,
      bmr: goals.data.bmr,
      tdee: goals.data.tdee,
      adjustment: goals.data.calorieAdjustment,
      recommended: goals.data.recommendedCalories,
      recommendedProtein: goals.data.recommendedProteinGrams,
      recommendedCarbs: goals.data.recommendedCarbGrams,
      recommendedFat: goals.data.recommendedFatGrams,
      recommendedWater: goals.data.recommendedWaterMl,
      algorithm: goals.data.calculationAlgorithmVersion,
      warnings: [],
      assumptions: [],
      aiProvider: null,
      aiModel: null,
      aiPromptVersion: null,
      aiAssessmentSnapshotJson: null,
      aiRawRecommendationJson: null,
      aiValidatedRecommendationJson: null,
      aiValidationStatus: null,
      aiGeneratedAt: null,
    });
  }, [goals.data]);

  const allowedPaces = useMemo(() => {
    if (goal === 'LoseFat') return ['Gentle', 'Moderate'] as NutritionGoalPace[];
    if (goal === 'BuildMuscle') return ['Gradual', 'Moderate'] as NutritionGoalPace[];
    return ['Maintain'] as NutritionGoalPace[];
  }, [goal]);

  const runCalculate = useCallback(async (nextGoal: NutritionGoalKind, nextPace: NutritionGoalPace) => {
    if (!aiEnabled) {
      setUpgradeVisible(true);
      return;
    }
    const assessment = goals.data?.assessment;
    if (!assessment?.canCalculateAutomatic || (assessment.missingFields?.length ?? 0) > 0) {
      const labels = (assessment?.missingFields ?? [])
        .map((field) => t(`nutrition.goals.missingField.${field}`, { defaultValue: field }))
        .filter(Boolean);
      setCalcError(
        labels.length > 0
          ? t('nutrition.goals.missingAssessmentForAiWithFields', { fields: labels.join(', ') })
          : t('nutrition.goals.missingAssessmentForAi'),
      );
      return;
    }
    setCalcError(null);
    try {
      const result = await calculate.mutateAsync({ goal: nextGoal, pace: nextPace });
      if (!result.succeeded) {
        if (result.failureCode === 'nutrition.assessment_incomplete') {
          const labels = (result.missingFields ?? [])
            .map((field) => t(`nutrition.goals.missingField.${field}`, { defaultValue: field }))
            .filter(Boolean);
          setCalcError(
            labels.length > 0
              ? t('nutrition.goals.missingAssessmentForAiWithFields', { fields: labels.join(', ') })
              : t('nutrition.goals.missingAssessmentForAi'),
          );
          return;
        }
        setCalcError(result.failureMessage ?? t('nutrition.goals.calculationFailed'));
        return;
      }
      const meals = goals.data?.assessment.mealsPerDay ?? goals.data?.profile.mealFrequency ?? 3;
      const next = applyCalculation(result, meals);
      if (next) setDraft(next);
    } catch (error) {
      setCalcError(errorText(error, t('common.offline')));
    }
  }, [aiEnabled, calculate, goals.data, t]);

  const openManual = () => {
    if (!draft) return;
    setManual({
      calories: String(draft.calories),
      protein: String(draft.protein),
      carbs: String(draft.carbs),
      fat: String(draft.fat),
      water: String(draft.water),
      meals: String(draft.meals),
    });
    setManualOpen(true);
  };

  const applyManual = () => {
    const reconciled = reconcileManualTargets(manual);
    const calories = Number(reconciled.next.calories);
    const protein = Number(reconciled.next.protein);
    const carbs = reconciled.carbs;
    const fat = Number(reconciled.next.fat);
    const water = Number(reconciled.next.water);
    const meals = Number(reconciled.next.meals);
    if (carbs == null || ![calories, protein, fat, water, meals].every((value) => Number.isFinite(value))) {
      setManualError(t('nutrition.goals.macrosInconsistent'));
      setManual(reconciled.next);
      return;
    }
    setManualError(null);
    setDraft((current) => (current ? {
      ...current,
      calories,
      protein,
      carbs,
      fat,
      water,
      meals,
      mode: 'Manual',
      overrides: ['calories', 'protein', 'carbs', 'fat', 'water', 'meals'],
    } : current));
    setManualOpen(false);
  };

  const restoreAutomatic = () => {
    setManualOpen(false);
    setManualError(null);
    if (draft?.recommended != null && draft.recommendedProtein != null && draft.recommendedCarbs != null && draft.recommendedFat != null && draft.recommendedWater != null) {
      setDraft((current) => (current ? {
        ...current,
        calories: draft.recommended!,
        protein: draft.recommendedProtein!,
        carbs: draft.recommendedCarbs!,
        fat: draft.recommendedFat!,
        water: draft.recommendedWater!,
        mode: 'Automatic',
        overrides: [],
      } : current));
      return;
    }
    if (!aiEnabled) {
      setUpgradeVisible(true);
      return;
    }
    void runCalculate(goal, pace);
  };

  const submit = () => {
    if (!draft || !goals.data || save.isPending) return;
    save.mutate({
      calculationMode: draft.mode,
      nutritionGoal: goal,
      goalPace: pace,
      dailyCalorieTarget: draft.calories,
      proteinTarget: draft.protein,
      carbTarget: draft.carbs,
      fatTarget: draft.fat,
      waterTargetMl: draft.water,
      mealFrequency: draft.meals,
      dietaryPreference: (goals.data.assessment.dietaryPreference ?? goals.data.profile.dietaryPreference) as DietaryPreference,
      manualOverrideFields: draft.overrides,
      bmr: draft.bmr,
      tdee: draft.tdee,
      calorieAdjustment: draft.adjustment,
      recommendedCalories: draft.recommended,
      recommendedProteinGrams: draft.recommendedProtein,
      recommendedCarbGrams: draft.recommendedCarbs,
      recommendedFatGrams: draft.recommendedFat,
      recommendedWaterMl: draft.recommendedWater,
      calculationAlgorithmVersion: draft.algorithm,
      explanation: draft.explanation,
      aiProvider: draft.aiProvider,
      aiModel: draft.aiModel,
      aiPromptVersion: draft.aiPromptVersion,
      aiAssessmentSnapshotJson: draft.aiAssessmentSnapshotJson,
      aiRawRecommendationJson: draft.aiRawRecommendationJson,
      aiValidatedRecommendationJson: draft.aiValidatedRecommendationJson,
      aiValidationStatus: draft.aiValidationStatus,
      aiGeneratedAt: draft.aiGeneratedAt,
    }, { onSuccess: () => navigation.goBack() });
  };

  const assessment = goals.data?.assessment;

  return (
    <FeatureGate code={featureCodes.nutrition}>
      <ScreenState error={goals.isError ? errorText(goals.error, t('common.offline')) : null} loading={goals.isLoading} onRetry={() => void goals.refetch()}>
        <View style={{ backgroundColor: theme.colors.background, flex: 1 }}>
          <ScrollView contentContainerStyle={{ gap: theme.spacing.lg, padding: theme.spacing.xl, paddingBottom: theme.spacing.xxl + 72 }}>
            <View style={{ gap: theme.spacing.xs }}>
              <AppText variant="title">{t('nutrition.goals.title')}</AppText>
              <AppText tone="muted">{t('nutrition.goals.subtitle')}</AppText>
              <AppText tone="muted" variant="caption">{t('nutrition.goals.disclaimer')}</AppText>
            </View>

            <AssessmentSummaryCard
              assessment={assessment}
              language={i18n.language}
              needsRecalculation={Boolean(goals.data?.needsRecalculation)}
              onEdit={() => navigation.navigate('FitnessAssessmentIntro')}
            />

            <GoalSelectorCard
              allowedPaces={allowedPaces}
              blocksAggressive={Boolean(assessment?.blocksAggressiveGoals)}
              goal={goal}
              onSelectGoal={(next) => {
                const nextPace = defaultPace(next);
                setGoal(next);
                setPace(nextPace);
                if (!aiEnabled || draft?.mode === 'Manual') {
                  setCalcError(t('nutrition.goals.manualWillNotAutoOverwrite'));
                  return;
                }
                void runCalculate(next, nextPace);
              }}
              onSelectPace={(next) => {
                setPace(next);
                if (!aiEnabled || draft?.mode === 'Manual') {
                  setCalcError(t('nutrition.goals.manualWillNotAutoOverwrite'));
                  return;
                }
                void runCalculate(goal, next);
              }}
              pace={pace}
            />
            {assessment?.safetyFlags?.length ? (
              <AppCard>
                <AppText variant="label">{t('nutrition.goals.professionalGuidance')}</AppText>
                {assessment.safetyFlags.map((flag) => (
                  <AppText key={flag} tone="danger" variant="caption">
                    {t(`nutrition.goals.safetyFlag.${flag}`, { defaultValue: flag })}
                  </AppText>
                ))}
              </AppCard>
            ) : null}

            <AppCard>
              <View style={{ alignItems: 'center', flexDirection: 'row', justifyContent: 'space-between' }}>
                <AppText variant="label">{t('nutrition.goals.dailyTargets')}</AppText>
                {draft?.mode === 'Automatic'
                  ? <AppText tone="accent" variant="caption">{t('nutrition.goals.calculatedBadge')}</AppText>
                  : <AppText tone="muted" variant="caption">{t('nutrition.goals.manualBadge')}</AppText>}
              </View>
              {calculate.isPending ? <AppText tone="muted">{t('nutrition.goals.calculating')}</AppText> : null}
              {draft ? (
                <View style={{ gap: theme.spacing.sm }}>
                  <AppText style={{ fontSize: 32, fontWeight: '700' }}>{formatNumber(draft.calories, i18n.language)} kcal</AppText>
                  <AppText tone="muted">{t('nutrition.goals.recommendedIntake')}</AppText>
                  {draft.tdee != null ? <AppText tone="muted" variant="caption">{t('nutrition.goals.maintenanceCalories', { value: formatNumber(draft.tdee, i18n.language) })}</AppText> : null}
                  {draft.recommended != null ? <AppText tone="muted" variant="caption">{t('nutrition.goals.recommendedCalories', { value: formatNumber(draft.recommended, i18n.language) })}</AppText> : null}
                  <MetaRow label={t('nutrition.protein')} value={`${formatNumber(draft.protein, i18n.language)} g`} />
                  <MetaRow label={t('nutrition.carbohydrates')} value={`${formatNumber(draft.carbs, i18n.language)} g`} />
                  <MetaRow label={t('nutrition.fat')} value={`${formatNumber(draft.fat, i18n.language)} g`} />
                  <MetaRow label={t('nutrition.waterTargetMl')} value={`${formatNumber(draft.water, i18n.language)} ml`} />
                  {draft.warnings.map((warning) => (
                    <AppText key={warning} tone="danger" variant="caption">{warning}</AppText>
                  ))}
                  {draft.assumptions.map((item) => (
                    <AppText key={item} tone="muted" variant="caption">{item}</AppText>
                  ))}
                </View>
              ) : <AppText tone="muted">{t(aiEnabled ? 'nutrition.goals.calculateHint' : 'nutrition.goals.manualHint')}</AppText>}
              <Pressable
                accessibilityLabel={t('nutrition.goals.recalculate')}
                accessibilityRole="button"
                accessibilityState={{ busy: calculate.isPending, disabled: calculate.isPending }}
                disabled={calculate.isPending}
                onPress={() => {
                  if (!aiEnabled) {
                    setUpgradeVisible(true);
                    return;
                  }
                  void runCalculate(goal, pace);
                }}
                style={{
                  alignItems: 'center',
                  backgroundColor: aiEnabled ? theme.colors.accent : theme.colors.surfaceMuted,
                  borderRadius: theme.radius.lg,
                  flexDirection: 'row',
                  gap: theme.spacing.md,
                  marginTop: theme.spacing.sm,
                  minHeight: 64,
                  opacity: aiEnabled ? (calculate.isPending ? 0.85 : 1) : 0.8,
                  paddingHorizontal: theme.spacing.lg,
                  paddingVertical: theme.spacing.md,
                }}
              >
                <View
                  style={{
                    alignItems: 'center',
                    backgroundColor: aiEnabled ? theme.colors.onAccent : theme.colors.surface,
                    borderRadius: 14,
                    height: 40,
                    justifyContent: 'center',
                    width: 40,
                  }}
                >
                  {calculate.isPending
                    ? <ActivityIndicator color={theme.colors.accent} />
                    : <FoodCategoryIcon bare color={theme.colors.accent} kind="ai" size="sm" />}
                </View>
                <View style={{ flex: 1, gap: 2 }}>
                  <AppText style={{ color: aiEnabled ? theme.colors.onAccent : theme.colors.text, fontWeight: '700' }}>
                    {calculate.isPending ? t('nutrition.goals.calculating') : t('nutrition.goals.recalculate')}
                  </AppText>
                  <AppText
                    numberOfLines={2}
                    style={{ color: aiEnabled ? theme.colors.onAccent : theme.colors.muted, fontSize: 12, opacity: aiEnabled ? 0.9 : 1 }}
                  >
                    {aiEnabled ? t('nutrition.goals.recalculateHint') : t('nutrition.aiGoalsRequiresSubscription')}
                  </AppText>
                </View>
              </Pressable>
            </AppCard>

            <AppButton label={t('nutrition.goals.adjustManually')} onPress={openManual} variant="secondary" />
            {calcError ? <AppText accessibilityRole="alert" tone="danger">{calcError}</AppText> : null}
            {save.isError ? <AppText accessibilityRole="alert" tone="danger">{errorText(save.error, t('common.offline'))}</AppText> : null}
          </ScrollView>

          <StickyPrimaryAction disabled={!draft || save.isPending} label={t('nutrition.goals.save')} loading={save.isPending} onPress={submit} />
          <NutritionGoalsManualSheet
            error={manualError}
            onApply={applyManual}
            onChange={setManual}
            onClose={() => { setManualOpen(false); setManualError(null); }}
            onRestoreAutomatic={restoreAutomatic}
            showRestore={Boolean(assessment?.canCalculateAutomatic || draft?.recommended != null)}
            values={manual}
            visible={manualOpen}
          />
          <AiNutritionUpgradeDialog
            icon="ai"
            message={t('nutrition.aiGoalsRequiresSubscription')}
            onBuyPlan={() => navigation.navigate('PersonalPlans')}
            onClose={() => setUpgradeVisible(false)}
            title={t('nutrition.goals.recalculate')}
            visible={upgradeVisible}
          />
        </View>
      </ScreenState>
    </FeatureGate>
  );
}
