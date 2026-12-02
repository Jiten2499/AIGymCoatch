import { useTranslation } from 'react-i18next';
import { View } from 'react-native';
import { AppButton } from '../../../components/ui/AppButton';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import type { DraftEditor, NutritionStepId } from '../wizard';

type Props = DraftEditor & { onEdit: (step: NutritionStepId) => void };

export function NutritionReviewStep({ draft, onEdit }: Props) {
  const { t } = useTranslation();
  const sections: Array<{ step: NutritionStepId; title: string; lines: string[] }> = [
    {
      step: 'diet',
      title: t('assessment.wizard.diet'),
      lines: [draft.diet.dietType ? t(`assessment.diets.${draft.diet.dietType}`) : t('assessment.missing'), draft.diet.preferredCuisines.join(', ') || t('assessment.missing')],
    },
    {
      step: 'habits',
      title: t('assessment.wizard.habits'),
      lines: [
        draft.diet.mealsPerDay ? t('assessment.mealsCount', { count: draft.diet.mealsPerDay }) : t('assessment.missing'),
        draft.diet.cookingAvailability ? t(`assessment.cookingOptions.${draft.diet.cookingAvailability}`) : t('assessment.missing'),
      ],
    },
    {
      step: 'restrictions',
      title: t('assessment.wizard.restrictions'),
      lines: [
        draft.health.foodAllergies.length ? draft.health.foodAllergies.join(', ') : t('assessment.missing'),
        draft.diet.foodsToAvoid || t('assessment.missing'),
      ],
    },
    {
      step: 'lifestyle',
      title: t('assessment.wizard.lifestyle'),
      lines: [
        draft.lifestyle.dailyWaterLitres ? t('assessment.waterValue', { count: draft.lifestyle.dailyWaterLitres }) : t('assessment.missing'),
        draft.lifestyle.stressLevel ? t(`assessment.stressOptions.${draft.lifestyle.stressLevel}`) : t('assessment.missing'),
      ],
    },
  ];

  return (
    <View style={{ gap: 12 }}>
      <AppText variant="title">{t('assessment.reviewTitle')}</AppText>
      <AppText tone="muted">{t('assessment.reviewHint')}</AppText>
      {sections.map((section) => (
        <AppCard key={section.step}>
          <View style={{ flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between', gap: 12 }}>
            <AppText variant="label">{section.title}</AppText>
            <AppButton label={t('assessment.edit')} onPress={() => onEdit(section.step)} variant="secondary" />
          </View>
          {section.lines.map((line, index) => <AppText key={`${section.step}-${index}`} tone="muted">{line}</AppText>)}
        </AppCard>
      ))}
    </View>
  );
}
