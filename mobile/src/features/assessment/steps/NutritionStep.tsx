import { useEffect } from 'react';
import { useTranslation } from 'react-i18next';
import { View } from 'react-native';
import { ChoiceGroup } from '../../../components/forms/ChoiceGroup';
import { AppText } from '../../../components/ui/AppText';
import { CardGrid } from '../AssessmentFields';
import { MultiSelectChips } from '../MultiSelectChips';
import { SelectionCard } from '../SelectionCard';
import { issueMessage, type DraftEditor } from '../wizard';

const diets = ['Vegetarian', 'Vegan', 'Eggetarian', 'NonVegetarian', 'Pescatarian'] as const;
const dietIcons: Record<(typeof diets)[number], string> = {
  Vegetarian: '🥗',
  Vegan: '🌱',
  Eggetarian: '🥚',
  NonVegetarian: '🍗',
  Pescatarian: '🐟',
};

export function NutritionStep({ draft, issues, patch }: DraftEditor) {
  const { t } = useTranslation();
  const vegan = draft.diet.dietType === 'Vegan';
  useEffect(() => {
    if (vegan && (draft.diet.eggsAllowed === true || draft.diet.dairyConsumption === 'Yes')) {
      patch((current) => ({ ...current, diet: { ...current.diet, eggsAllowed: false, dairyConsumption: 'No' } }));
    }
  }, [draft.diet.dairyConsumption, draft.diet.eggsAllowed, patch, vegan]);
  return (
    <View style={{ gap: 16 }}>
      <AppText variant="title">{t('assessment.wizard.diet')}</AppText>
      <AppText tone="muted">{t('assessment.nutritionIntro')}</AppText>
      <CardGrid>
        {diets.map((value) => (
          <SelectionCard
            description={t(`assessment.dietHints.${value}`)}
            icon={dietIcons[value]}
            key={value}
            onPress={() => patch((current) => ({
              ...current,
              diet: {
                ...current.diet,
                dietType: value,
                eggsAllowed: value === 'Vegan' ? false : current.diet.eggsAllowed,
                dairyConsumption: value === 'Vegan' ? 'No' : current.diet.dairyConsumption,
              },
            }))}
            selected={draft.diet.dietType === value}
            title={t(`assessment.diets.${value}`)}
          />
        ))}
      </CardGrid>
      {issueMessage(issues, 'dietType') ? <AppText accessibilityRole="alert" tone="danger" variant="caption">{t(issueMessage(issues, 'dietType') ?? '')}</AppText> : null}
      {vegan ? <AppText tone="muted" variant="caption">{t('assessment.veganNote')}</AppText> : (
        <>
          <ChoiceGroup label={t('assessment.eggs')} onChange={(value) => patch((current) => ({ ...current, diet: { ...current.diet, eggsAllowed: value === 'Yes' } }))} options={[{ value: 'Yes', label: t('assessment.yes') }, { value: 'No', label: t('assessment.no') }]} value={draft.diet.eggsAllowed == null ? '' : draft.diet.eggsAllowed ? 'Yes' : 'No'} />
          <ChoiceGroup label={t('assessment.dairy')} onChange={(value) => patch((current) => ({ ...current, diet: { ...current.diet, dairyConsumption: value } }))} options={['Yes', 'No', 'Limited'].map((value) => ({ value, label: t(`assessment.dairyOptions.${value}`) }))} value={draft.diet.dairyConsumption} />
        </>
      )}
      <MultiSelectChips label={t('assessment.cuisines')} onChange={(values) => patch((current) => ({ ...current, diet: { ...current.diet, preferredCuisines: values } }))} options={['Nepali', 'Indian', 'Continental', 'Mediterranean', 'Asian', 'Other'].map((value) => ({ value, label: t(`assessment.cuisineOptions.${value}`) }))} values={draft.diet.preferredCuisines} />
    </View>
  );
}
