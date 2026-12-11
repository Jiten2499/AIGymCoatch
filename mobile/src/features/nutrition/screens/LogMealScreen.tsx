import { zodResolver } from '@hookform/resolvers/zod';
import { useNavigation, useRoute, type RouteProp } from '@react-navigation/native';
import type { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { useLayoutEffect, useMemo, useState } from 'react';
import { Controller, useForm, type Control } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { KeyboardAvoidingView, Platform, Pressable, ScrollView, View } from 'react-native';
import { z } from 'zod';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { FeatureGate } from '../../../components/access/FeatureGate';
import { FormField } from '../../../components/forms/FormField';
import { AppText } from '../../../components/ui/AppText';
import { AppTextInput } from '../../../components/ui/AppTextInput';
import { featureCodes } from '../../../constants/access';
import { errorText } from '../../../services/api/problem';
import { useWorkspaceFeatures } from '../../licensing/api/featureQuery';
import { useCreateNutritionLog, useUpdateNutritionLog } from '../api/queries';
import { AiNutritionUpgradeDialog } from '../components/AiNutritionUpgradeDialog';
import { FoodCategoryIcon, type FoodIconKind } from '../components/FoodCategoryIcon';
import { MealSelector } from '../components/MealSelector';
import { QuantityStepper } from '../components/QuantityStepper';
import { StickyPrimaryAction } from '../components/StickyPrimaryAction';
import { isCalendarDate, localDate } from '../dates';
import { mealTypes, type MealType } from '../types';

type LogValues = {
  logDate: string;
  mealType: string;
  foodName: string;
  unit: string;
  calories: string;
  protein: string;
  carbohydrates: string;
  fat: string;
  notes?: string;
};

function nonNegative(value: string): boolean {
  const parsed = Number(value);
  return value.trim() !== '' && Number.isFinite(parsed) && parsed >= 0;
}

function macroString(value: number): string {
  return Number.isInteger(value) ? String(value) : String(value);
}

function defaultsFromParams(
  params: NonNullable<RouteProp<AppStackParamList, 'LogMeal'>['params']>,
  fallbackDate: string,
  fallbackMeal: MealType,
): LogValues {
  return {
    logDate: params.date || fallbackDate,
    mealType: (params.mealType && mealTypes.includes(params.mealType as MealType) ? params.mealType : fallbackMeal),
    foodName: params.foodName ?? '',
    unit: params.unit || 'serving',
    calories: params.calories == null ? '' : macroString(params.calories),
    protein: params.protein == null ? '' : macroString(params.protein),
    carbohydrates: params.carbohydrates == null ? '' : macroString(params.carbohydrates),
    fat: params.fat == null ? '' : macroString(params.fat),
    notes: params.notes ?? '',
  };
}

export function LogMealScreen() {
  const theme = useTheme();
  const { t } = useTranslation();
  const navigation = useNavigation<NativeStackNavigationProp<AppStackParamList>>();
  const route = useRoute<RouteProp<AppStackParamList, 'LogMeal'>>();
  const create = useCreateNutritionLog();
  const update = useUpdateNutritionLog();
  const features = useWorkspaceFeatures();
  const params = route.params;
  const logId = params?.logId;
  const isEditing = Boolean(logId && params?.foodName);
  const initialMeal = (params?.mealType && mealTypes.includes(params.mealType as MealType)
    ? params.mealType
    : 'Breakfast') as MealType;
  const initialDate = params?.date ?? localDate();
  const [quantity, setQuantity] = useState(params?.quantity && params.quantity > 0 ? params.quantity : 1);
  const [mode, setMode] = useState<'quick' | 'custom'>(params?.notes ? 'custom' : 'quick');
  const [upgradeVisible, setUpgradeVisible] = useState(false);
  const canScanFood = features.data?.[featureCodes.aiNutrition] === true;
  const savePending = create.isPending || update.isPending;
  const saveError = create.error ?? update.error;
  const saveSuccess = create.isSuccess || update.isSuccess;

  useLayoutEffect(() => {
    navigation.setOptions({ title: isEditing ? t('nutrition.editFood') : t('nutrition.logFood') });
  }, [isEditing, navigation, t]);

  const schema = useMemo(() => z.object({
    logDate: z.string().refine(isCalendarDate, t('nutrition.dateInvalid')),
    mealType: z.string().refine((value): value is MealType => mealTypes.includes(value as MealType), t('journey.required')),
    foodName: z.string().trim().min(1, t('nutrition.nameRequired')).max(200, t('nutrition.nameRequired')),
    unit: z.string().trim().min(1, t('nutrition.unitRequired')).max(32, t('nutrition.unitRequired')),
    calories: z.string().refine(nonNegative, t('journey.invalidNumber')),
    protein: z.string().refine(nonNegative, t('journey.invalidNumber')),
    carbohydrates: z.string().refine(nonNegative, t('journey.invalidNumber')),
    fat: z.string().refine(nonNegative, t('journey.invalidNumber')),
    notes: z.string().max(500).optional(),
  }), [t]);

  const form = useForm<LogValues>({
    resolver: zodResolver(schema),
    defaultValues: isEditing && params
      ? defaultsFromParams(params, initialDate, initialMeal)
      : {
          logDate: initialDate,
          mealType: initialMeal,
          foodName: '',
          unit: 'serving',
          calories: '',
          protein: '',
          carbohydrates: '',
          fat: '',
          notes: '',
        },
  });

  const submit = form.handleSubmit((values) => {
    if (savePending) return;
    const payload = {
      mealType: values.mealType as MealType,
      foodName: values.foodName.trim(),
      quantity,
      unit: values.unit.trim(),
      calories: Number(values.calories),
      protein: Number(values.protein),
      carbohydrates: Number(values.carbohydrates),
      fat: Number(values.fat),
      notes: values.notes?.trim() || null,
    };

    if (isEditing && logId) {
      update.mutate(
        { id: logId, body: payload },
        { onSuccess: () => navigation.goBack() },
      );
      return;
    }

    const clientRequestId = `${Date.now()}-${values.foodName.trim().slice(0, 24)}`;
    create.mutate({
      ...payload,
      logDate: values.logDate,
      source: 'QuickAdd',
      clientRequestId,
    });
  });

  const selectedMeal = form.watch('mealType');
  const unit = form.watch('unit');
  const mealValue = (mealTypes.includes(selectedMeal as MealType) ? selectedMeal : '') as MealType | '';
  const gramMode = unit.trim().toLowerCase() === 'g' || unit.trim().toLowerCase() === 'gram' || unit.trim().toLowerCase() === 'grams';
  const openFoodScan = () => {
    if (!canScanFood) {
      setUpgradeVisible(true);
      return;
    }
    navigation.navigate('FoodScan', { mealType: mealValue || initialMeal, date: form.getValues('logDate') });
  };

  const actions: { id: string; label: string; icon: FoodIconKind; onPress: () => void; selected?: boolean; primary?: boolean; locked?: boolean }[] = [
    { id: 'scan', label: t('nutrition.aiFoodScan'), icon: 'scan', primary: true, locked: !canScanFood, onPress: openFoodScan },
    { id: 'search', label: t('nutrition.searchFood'), icon: 'search', onPress: () => navigation.navigate('FoodSearch', { mealType: mealValue || initialMeal, date: form.getValues('logDate') }) },
    { id: 'quick', label: t('nutrition.quickAdd'), icon: 'quick', selected: true, onPress: () => setMode('quick') },
    { id: 'foods', label: t('nutrition.myFoods'), icon: 'foods', onPress: () => navigation.navigate('FoodSearch', { mealType: mealValue || initialMeal, date: form.getValues('logDate'), filter: 'my' }) },
  ];

  return (
    <FeatureGate code={featureCodes.nutrition}>
      <KeyboardAvoidingView behavior={Platform.OS === 'ios' ? 'padding' : undefined} style={{ backgroundColor: theme.colors.background, flex: 1 }}>
        <ScrollView contentContainerStyle={{ gap: theme.spacing.lg, padding: theme.spacing.xl, paddingBottom: theme.spacing.xxl }} keyboardShouldPersistTaps="handled">
          <AppText tone="muted">{isEditing ? t('nutrition.editFoodSubtitle') : t('nutrition.logFoodSubtitle')}</AppText>

          {!isEditing ? (
            <>
              <View style={{ flexDirection: 'row', gap: theme.spacing.sm }}>
                {actions.map((action) => (
                  <Pressable
                    key={action.id}
                    accessibilityLabel={action.label}
                    accessibilityRole="button"
                    accessibilityState={action.locked ? { disabled: false } : undefined}
                    onPress={action.onPress}
                    style={{
                      alignItems: 'center',
                      backgroundColor: action.locked
                        ? theme.colors.surfaceMuted
                        : action.primary || action.selected
                          ? theme.colors.accent
                          : theme.colors.surface,
                      borderColor: theme.colors.border,
                      borderRadius: theme.radius.lg,
                      borderWidth: action.primary || action.selected || action.locked ? 0 : 1,
                      flex: 1,
                      gap: theme.spacing.xs,
                      minHeight: 84,
                      opacity: action.locked ? 0.75 : 1,
                      padding: theme.spacing.sm,
                    }}
                  >
                    <FoodCategoryIcon accent={!action.locked && Boolean(action.primary || action.selected)} kind={action.icon} size="sm" />
                    <AppText numberOfLines={2} style={{ color: !action.locked && (action.primary || action.selected) ? theme.colors.onAccent : theme.colors.text, fontSize: 11, fontWeight: '600', textAlign: 'center' }}>{action.label}</AppText>
                  </Pressable>
                ))}
              </View>

              <View style={{ flexDirection: 'row', gap: theme.spacing.sm }}>
                {(['quick', 'custom'] as const).map((item) => (
                  <Pressable
                    key={item}
                    onPress={() => setMode(item)}
                    style={{ backgroundColor: mode === item ? theme.colors.accent : theme.colors.surfaceMuted, borderRadius: theme.radius.pill, flex: 1, paddingVertical: theme.spacing.sm }}
                  >
                    <AppText style={{ color: mode === item ? theme.colors.onAccent : theme.colors.text, fontWeight: '600', textAlign: 'center' }} variant="caption">
                      {item === 'quick' ? t('nutrition.quickAdd') : t('nutrition.customFood')}
                    </AppText>
                  </Pressable>
                ))}
              </View>
            </>
          ) : null}

          <View style={{ gap: theme.spacing.sm }}>
            <AppText variant="label">{t('nutrition.mealInformation')}</AppText>
            <MealSelector
              label={t('nutrition.selectMeal')}
              mealLabel={(meal) => t(`nutrition.mealTypeValue.${meal}`)}
              onChange={(meal) => form.setValue('mealType', meal, { shouldValidate: true })}
              selectLabel={t('nutrition.selectMeal')}
              value={mealValue}
            />
            {form.formState.errors.mealType ? <AppText tone="danger" variant="caption">{form.formState.errors.mealType.message}</AppText> : null}
          </View>

          <View style={{ gap: theme.spacing.sm }}>
            <AppText variant="label">{t('nutrition.foodInformation')}</AppText>
            <TextField control={form.control} label={t('nutrition.foodName')} name="foodName" />
            <AppText tone="muted" variant="caption">{t('nutrition.quantity')}</AppText>
            <QuantityStepper
              max={gramMode ? 2000 : 20}
              min={gramMode ? 1 : 0.5}
              onChange={setQuantity}
              step={gramMode ? 10 : 0.5}
              value={quantity}
            />
            <TextField control={form.control} label={t('nutrition.unit')} name="unit" />
            {mode === 'custom' || isEditing ? <TextField control={form.control} label={t('nutrition.notes')} name="notes" required={false} /> : null}
          </View>

          <View style={{ gap: theme.spacing.sm }}>
            <AppText variant="label">{t('nutrition.nutritionInformation')}</AppText>
            <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: theme.spacing.sm }}>
              <HalfField control={form.control} label={t('nutrition.calories')} name="calories" />
              <HalfField control={form.control} label={t('nutrition.protein')} name="protein" />
              <HalfField control={form.control} label={t('nutrition.carbohydrates')} name="carbohydrates" />
              <HalfField control={form.control} label={t('nutrition.fat')} name="fat" />
            </View>
          </View>

          {saveError ? <AppText accessibilityRole="alert" tone="danger">{errorText(saveError, t('common.offline'))}</AppText> : null}
          {saveSuccess && !isEditing ? <AppText tone="accent">{t('nutrition.saved')}</AppText> : null}
        </ScrollView>
        <StickyPrimaryAction
          disabled={savePending}
          label={isEditing ? t('nutrition.saveChanges') : t('nutrition.saveAndLog')}
          loading={savePending}
          onPress={() => { void submit(); }}
        />
        <AiNutritionUpgradeDialog
          onBuyPlan={() => navigation.navigate('PersonalPlans')}
          onClose={() => setUpgradeVisible(false)}
          visible={upgradeVisible}
        />
      </KeyboardAvoidingView>
    </FeatureGate>
  );
}

function TextField({ control, name, label, required = true }: { control: Control<LogValues>; name: keyof LogValues; label: string; required?: boolean }) {
  return (
    <Controller
      control={control}
      name={name}
      render={({ field, fieldState }) => (
        <FormField error={fieldState.error?.message} label={label} required={required}>
          <AppTextInput accessibilityLabel={label} onBlur={field.onBlur} onChangeText={field.onChange} value={String(field.value ?? '')} />
        </FormField>
      )}
    />
  );
}

function HalfField({ control, name, label }: { control: Control<LogValues>; name: 'calories' | 'protein' | 'carbohydrates' | 'fat'; label: string }) {
  return (
    <View style={{ flexBasis: '47%', flexGrow: 1 }}>
      <Controller
        control={control}
        name={name}
        render={({ field, fieldState }) => (
          <FormField error={fieldState.error?.message} label={label} required>
            <AppTextInput accessibilityLabel={label} keyboardType="decimal-pad" onBlur={field.onBlur} onChangeText={field.onChange} value={field.value} />
          </FormField>
        )}
      />
    </View>
  );
}
