import { useTranslation } from 'react-i18next';
import { View } from 'react-native';
import { FormField } from '../../../components/forms/FormField';
import { AppText } from '../../../components/ui/AppText';
import { AppTextInput } from '../../../components/ui/AppTextInput';
import { CommaListField } from '../AssessmentFields';
import { MultiSelectChips } from '../MultiSelectChips';
import type { DraftEditor } from '../wizard';

const commonAllergies = ['Peanuts', 'TreeNuts', 'Dairy', 'Gluten', 'Eggs', 'Shellfish', 'Soy', 'Sesame'] as const;

export function NutritionRestrictionsStep({ draft, patch }: DraftEditor) {
  const { t } = useTranslation();
  const known = commonAllergies.filter((item) => draft.health.foodAllergies.includes(item));
  const custom = draft.health.foodAllergies.filter((item) => !commonAllergies.includes(item as (typeof commonAllergies)[number]));
  return (
    <View style={{ gap: 16 }}>
      <AppText variant="title">{t('assessment.wizard.restrictions')}</AppText>
      <AppText tone="muted">{t('assessment.restrictionsIntro')}</AppText>
      <MultiSelectChips
        label={t('assessment.commonAllergies')}
        onChange={(values) => patch((current) => ({
          ...current,
          health: {
            ...current.health,
            foodAllergies: [...values, ...current.health.foodAllergies.filter((item) => !commonAllergies.includes(item as (typeof commonAllergies)[number]))],
          },
        }))}
        options={commonAllergies.map((value) => ({ value, label: t(`assessment.allergyOptions.${value}`) }))}
        values={known}
      />
      <CommaListField
        label={t('assessment.allergiesOther')}
        onChange={(values) => patch((current) => ({
          ...current,
          health: {
            ...current.health,
            foodAllergies: [...current.health.foodAllergies.filter((item) => commonAllergies.includes(item as (typeof commonAllergies)[number])), ...values],
          },
        }))}
        values={custom}
      />
      <FormField label={t('assessment.intolerances')}><AppTextInput multiline onChangeText={(value) => patch((current) => ({ ...current, health: { ...current.health, foodIntolerances: value } }))} value={draft.health.foodIntolerances} /></FormField>
      <FormField label={t('assessment.foodsLiked')}><AppTextInput multiline onChangeText={(value) => patch((current) => ({ ...current, diet: { ...current.diet, foodsLiked: value } }))} value={draft.diet.foodsLiked} /></FormField>
      <FormField label={t('assessment.foodsDisliked')}><AppTextInput multiline onChangeText={(value) => patch((current) => ({ ...current, diet: { ...current.diet, foodsDisliked: value } }))} value={draft.diet.foodsDisliked} /></FormField>
      <FormField label={t('assessment.foodsAvoid')}><AppTextInput multiline onChangeText={(value) => patch((current) => ({ ...current, diet: { ...current.diet, foodsToAvoid: value } }))} value={draft.diet.foodsToAvoid} /></FormField>
      <FormField label={t('assessment.medications')}><AppTextInput multiline onChangeText={(value) => patch((current) => ({ ...current, health: { ...current.health, medications: value } }))} value={draft.health.medications} /></FormField>
      <FormField label={t('assessment.doctorRestrictions')}><AppTextInput multiline onChangeText={(value) => patch((current) => ({ ...current, health: { ...current.health, doctorRestrictions: value } }))} value={draft.health.doctorRestrictions} /></FormField>
    </View>
  );
}
