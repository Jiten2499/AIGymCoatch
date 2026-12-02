import { useTranslation } from 'react-i18next';
import { View } from 'react-native';
import { ChoiceGroup } from '../../../components/forms/ChoiceGroup';
import { FormField } from '../../../components/forms/FormField';
import { AppText } from '../../../components/ui/AppText';
import { AppTextInput } from '../../../components/ui/AppTextInput';
import { activityLevels } from '../../fitness/types';
import { CardGrid } from '../AssessmentFields';
import { OptionChips } from '../controls/OptionChips';
import { SelectionCard } from '../SelectionCard';
import type { DraftEditor } from '../wizard';

const activityIcons: Record<string, string> = {
  Sedentary: '🪑',
  Light: '🚶',
  Moderate: '🚴',
  Active: '🏃',
  VeryActive: '⚡',
};

export function LifestyleStep({ draft, patch }: DraftEditor) {
  const { t } = useTranslation();
  return (
    <View style={{ gap: 16 }}>
      <AppText variant="title">{t('assessment.wizard.activity')}</AppText>
      <AppText tone="muted">{t('assessment.activityIntro')}</AppText>
      <AppText variant="label">{t('assessment.activityLevel')}</AppText>
      <CardGrid>
        {activityLevels.map((value) => (
          <SelectionCard
            description={t(`assessment.activityHints.${value}`)}
            icon={activityIcons[value]}
            key={value}
            onPress={() => patch((current) => ({ ...current, lifestyle: { ...current.lifestyle, activityLevel: value } }))}
            selected={draft.lifestyle.activityLevel === value}
            title={t(`journey.activityLevel.${value}`)}
          />
        ))}
      </CardGrid>
      <FormField label={t('assessment.occupation')}>
        <AppTextInput onChangeText={(value) => patch((current) => ({ ...current, lifestyle: { ...current.lifestyle, occupation: value } }))} value={draft.lifestyle.occupation} />
      </FormField>
      <ChoiceGroup label={t('assessment.workType')} onChange={(value) => patch((current) => ({ ...current, lifestyle: { ...current.lifestyle, workType: value } }))} options={['Sitting', 'Standing', 'PhysicallyActive', 'Mixed'].map((value) => ({ value, label: t(`assessment.workTypes.${value}`) }))} value={draft.lifestyle.workType} />
      <OptionChips
        label={t('assessment.sleepHours')}
        onChange={(value) => patch((current) => ({ ...current, lifestyle: { ...current.lifestyle, averageSleepHours: Number.parseFloat(value) } }))}
        options={[5, 6, 7, 8, 9].map((value) => ({ value: String(value), label: `${value}h` }))}
        value={draft.lifestyle.averageSleepHours?.toString() ?? ''}
      />
      <ChoiceGroup label={t('assessment.sleepQuality')} onChange={(value) => patch((current) => ({ ...current, lifestyle: { ...current.lifestyle, sleepQuality: value } }))} options={['Poor', 'Average', 'Good', 'Excellent'].map((value) => ({ value, label: t(`assessment.sleepOptions.${value}`) }))} value={draft.lifestyle.sleepQuality} />
      <ChoiceGroup label={t('assessment.stress')} onChange={(value) => patch((current) => ({ ...current, lifestyle: { ...current.lifestyle, stressLevel: value } }))} options={['Low', 'Moderate', 'High'].map((value) => ({ value, label: t(`assessment.stressOptions.${value}`) }))} value={draft.lifestyle.stressLevel} />
      <FormField label={t('assessment.schedule')}>
        <AppTextInput onChangeText={(value) => patch((current) => ({ ...current, lifestyle: { ...current.lifestyle, preferredWorkoutSchedule: value } }))} value={draft.lifestyle.preferredWorkoutSchedule} />
      </FormField>
    </View>
  );
}
