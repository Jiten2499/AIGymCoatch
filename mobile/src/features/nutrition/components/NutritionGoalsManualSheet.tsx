import { Modal, Pressable, ScrollView, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { FormField } from '../../../components/forms/FormField';
import { AppButton } from '../../../components/ui/AppButton';
import { AppText } from '../../../components/ui/AppText';
import { AppTextInput } from '../../../components/ui/AppTextInput';

export type ManualTargets = {
  calories: string;
  protein: string;
  carbs: string;
  fat: string;
  water: string;
  meals: string;
};

export function carbohydrateFromRemainder(calories: number, protein: number, fat: number): number | null {
  const carbCalories = calories - protein * 4 - fat * 9;
  if (!Number.isFinite(carbCalories) || carbCalories < 0) {
    return null;
  }
  return Math.round((carbCalories / 4) * 100) / 100;
}

export function reconcileManualTargets(values: ManualTargets): { next: ManualTargets; carbs: number | null } {
  const calories = Number(values.calories);
  const protein = Number(values.protein);
  const fat = Number(values.fat);
  const carbs = carbohydrateFromRemainder(calories, protein, fat);
  return {
    carbs,
    next: {
      ...values,
      carbs: carbs == null ? values.carbs : String(carbs),
    },
  };
}

export function NutritionGoalsManualSheet({
  visible,
  values,
  onChange,
  onApply,
  onRestoreAutomatic,
  onClose,
  showRestore,
  error,
}: {
  visible: boolean;
  values: ManualTargets;
  onChange: (next: ManualTargets) => void;
  onApply: () => void;
  onRestoreAutomatic: () => void;
  onClose: () => void;
  showRestore: boolean;
  error?: string | null;
}) {
  const theme = useTheme();
  const { t } = useTranslation();
  const insets = useSafeAreaInsets();

  const updateField = (field: keyof ManualTargets, value: string) => {
    const merged = { ...values, [field]: value };
    if (field === 'calories' || field === 'protein' || field === 'fat') {
      onChange(reconcileManualTargets(merged).next);
      return;
    }
    onChange(merged);
  };

  return (
    <Modal animationType="slide" onRequestClose={onClose} transparent visible={visible}>
      <Pressable onPress={onClose} style={{ backgroundColor: theme.colors.overlay, flex: 1, justifyContent: 'flex-end' }}>
        <Pressable
          onPress={(event) => event.stopPropagation()}
          style={{
            backgroundColor: theme.colors.surface,
            borderColor: theme.colors.border,
            borderTopLeftRadius: theme.radius.lg,
            borderTopRightRadius: theme.radius.lg,
            borderTopWidth: 1,
            maxHeight: '85%',
            paddingBottom: Math.max(insets.bottom, theme.spacing.lg),
            paddingHorizontal: theme.spacing.xl,
            paddingTop: theme.spacing.lg,
          }}
        >
          <ScrollView contentContainerStyle={{ gap: theme.spacing.md }} keyboardShouldPersistTaps="handled">
            <AppText variant="title">{t('nutrition.goals.adjustManually')}</AppText>
            <AppText tone="muted" variant="caption">{t('nutrition.goals.carbsAuto')}</AppText>
            <Field label={`${t('nutrition.calorieTarget')} (kcal)`} onChange={(calories) => updateField('calories', calories)} value={values.calories} />
            <Field label={`${t('nutrition.proteinTarget')} (g)`} onChange={(protein) => updateField('protein', protein)} value={values.protein} />
            <Field label={`${t('nutrition.fatTarget')} (g)`} onChange={(fat) => updateField('fat', fat)} value={values.fat} />
            <Field label={`${t('nutrition.carbTarget')} (g)`} onChange={(carbs) => updateField('carbs', carbs)} value={values.carbs} />
            <Field label={`${t('nutrition.waterTargetMl')} (ml)`} onChange={(water) => updateField('water', water)} value={values.water} />
            <Field label={t('nutrition.mealsPerDay')} onChange={(meals) => updateField('meals', meals)} value={values.meals} />
            {error ? <AppText tone="danger">{error}</AppText> : null}
            <AppButton label={t('nutrition.goals.applyManual')} onPress={onApply} />
            {showRestore ? <AppButton label={t('nutrition.goals.restoreAutomatic')} onPress={onRestoreAutomatic} variant="secondary" /> : null}
            <AppButton label={t('common.cancel')} onPress={onClose} variant="secondary" />
          </ScrollView>
        </Pressable>
      </Pressable>
    </Modal>
  );
}

function Field({ label, value, onChange }: { label: string; value: string; onChange: (value: string) => void }) {
  return (
    <FormField label={label} required>
      <AppTextInput accessibilityLabel={label} keyboardType="decimal-pad" onChangeText={onChange} value={value} />
    </FormField>
  );
}
