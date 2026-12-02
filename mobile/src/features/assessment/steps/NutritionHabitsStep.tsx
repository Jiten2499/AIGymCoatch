import { useTranslation } from 'react-i18next';
import { View } from 'react-native';
import { ChoiceGroup } from '../../../components/forms/ChoiceGroup';
import { FormField } from '../../../components/forms/FormField';
import { AppText } from '../../../components/ui/AppText';
import { AppTextInput } from '../../../components/ui/AppTextInput';
import { NumberField } from '../AssessmentFields';
import { OptionChips } from '../controls/OptionChips';
import { issueMessage, type DraftEditor } from '../wizard';

export function NutritionHabitsStep({ draft, issues, patch }: DraftEditor) {
  const { t } = useTranslation();
  return (
    <View style={{ gap: 16 }}>
      <AppText variant="title">{t('assessment.wizard.habits')}</AppText>
      <AppText tone="muted">{t('assessment.habitsIntro')}</AppText>
      <OptionChips
        error={issueMessage(issues, 'mealsPerDay') ? t(issueMessage(issues, 'mealsPerDay') ?? '') : undefined}
        label={t('assessment.mealsPerDay')}
        onChange={(value) => patch((current) => ({ ...current, diet: { ...current.diet, mealsPerDay: Number.parseInt(value, 10) } }))}
        options={[2, 3, 4, 5, 6].map((value) => ({ value: String(value), label: String(value) }))}
        value={draft.diet.mealsPerDay?.toString() ?? ''}
      />
      <FormField label={t('assessment.mealTimings')}><AppTextInput onChangeText={(value) => patch((current) => ({ ...current, diet: { ...current.diet, preferredMealTimings: value } }))} value={draft.diet.preferredMealTimings} /></FormField>
      <ChoiceGroup label={t('assessment.cooking')} onChange={(value) => patch((current) => ({ ...current, diet: { ...current.diet, cookingAvailability: value } }))} options={['HomeCooking', 'EatingOutside', 'Both'].map((value) => ({ value, label: t(`assessment.cookingOptions.${value}`) }))} value={draft.diet.cookingAvailability} />
      <ChoiceGroup label={t('assessment.budget')} onChange={(value) => patch((current) => ({ ...current, diet: { ...current.diet, dailyFoodBudget: value } }))} options={['Low', 'Medium', 'High', 'Custom'].map((value) => ({ value, label: t(`assessment.budgetOptions.${value}`) }))} value={draft.diet.dailyFoodBudget} />
      {draft.diet.dailyFoodBudget === 'Custom' ? (
        <NumberField label={t('assessment.customBudget')} onChange={(value) => patch((current) => ({ ...current, diet: { ...current.diet, customBudgetAmount: value } }))} value={draft.diet.customBudgetAmount} />
      ) : null}
      <FormField label={t('assessment.supplements')}><AppTextInput multiline onChangeText={(value) => patch((current) => ({ ...current, diet: { ...current.diet, supplements: value } }))} value={draft.diet.supplements} /></FormField>
      <FormField label={t('assessment.proteinSources')}><AppTextInput multiline onChangeText={(value) => patch((current) => ({ ...current, diet: { ...current.diet, preferredProteinSources: value } }))} value={draft.diet.preferredProteinSources} /></FormField>
    </View>
  );
}
