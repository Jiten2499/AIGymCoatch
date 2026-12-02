import { useTranslation } from 'react-i18next';
import { View } from 'react-native';
import { ChoiceGroup } from '../../../components/forms/ChoiceGroup';
import { FormField } from '../../../components/forms/FormField';
import { AppText } from '../../../components/ui/AppText';
import { AppTextInput } from '../../../components/ui/AppTextInput';
import { DateOfBirthField } from '../controls/DateOfBirthField';
import { HeightWheel } from '../controls/HeightWheel';
import { OptionChips } from '../controls/OptionChips';
import { WeightWheel } from '../controls/WeightWheel';
import { ageYears, hasSharedProfile } from '../draft';
import type { AssessmentDraft } from '../types';
import { lengthToDisplay, weightToDisplay } from '../units';
import { issueMessage, type DraftEditor } from '../wizard';

export function NutritionLifestyleStep({ draft, issues, patch }: DraftEditor) {
  const { t } = useTranslation();
  const imperial = draft.measurementUnit === 'Imperial';
  const shared = hasSharedProfile(draft);
  const setUnit = (unit: AssessmentDraft['measurementUnit']) => patch((current) => ({ ...current, measurementUnit: unit }));
  return (
    <View style={{ gap: 16 }}>
      <AppText variant="title">{t('assessment.wizard.lifestyle')}</AppText>
      <AppText tone="muted">{t('assessment.nutritionLifestyleIntro')}</AppText>
      {shared ? (
        <AppText tone="muted">
          {ageYears(draft.dateOfBirth) == null ? t('assessment.missing') : t('assessment.age', { count: ageYears(draft.dateOfBirth) ?? 0 })}
          {' · '}
          {lengthToDisplay(draft.heightCm, draft.measurementUnit) || '—'} {imperial ? 'in' : 'cm'}
          {' · '}
          {weightToDisplay(draft.currentWeightKg, draft.measurementUnit) || '—'} {imperial ? 'lb' : 'kg'}
        </AppText>
      ) : (
        <>
          <DateOfBirthField
            error={issueMessage(issues, 'dateOfBirth') ? t(issueMessage(issues, 'dateOfBirth') ?? '') : undefined}
            onChange={(value) => patch((current) => ({ ...current, dateOfBirth: value }))}
            required
            value={draft.dateOfBirth}
          />
          <HeightWheel
            error={issueMessage(issues, 'heightCm') ? t(issueMessage(issues, 'heightCm') ?? '') : undefined}
            onStoredCm={(value) => patch((current) => ({ ...current, heightCm: value }))}
            onUnitChange={setUnit}
            required
            storedCm={draft.heightCm}
            unit={draft.measurementUnit}
          />
          <WeightWheel
            error={issueMessage(issues, 'currentWeightKg') ? t(issueMessage(issues, 'currentWeightKg') ?? '') : undefined}
            label={t('assessment.currentWeight')}
            onStoredKg={(value) => patch((current) => ({ ...current, currentWeightKg: value }))}
            onUnitChange={setUnit}
            required
            seedIfEmpty
            showUnitToggle
            storedKg={draft.currentWeightKg}
            unit={draft.measurementUnit}
          />
        </>
      )}
      <OptionChips
        label={t('assessment.water')}
        onChange={(value) => patch((current) => ({ ...current, lifestyle: { ...current.lifestyle, dailyWaterLitres: Number.parseFloat(value) } }))}
        options={[1.5, 2, 2.5, 3, 3.5, 4].map((value) => ({ value: String(value), label: `${value} L` }))}
        value={draft.lifestyle.dailyWaterLitres?.toString() ?? ''}
      />
      <FormField label={t('assessment.occupation')}><AppTextInput onChangeText={(value) => patch((current) => ({ ...current, lifestyle: { ...current.lifestyle, occupation: value } }))} value={draft.lifestyle.occupation} /></FormField>
      <ChoiceGroup label={t('assessment.stress')} onChange={(value) => patch((current) => ({ ...current, lifestyle: { ...current.lifestyle, stressLevel: value } }))} options={['Low', 'Moderate', 'High'].map((value) => ({ value, label: t(`assessment.stressOptions.${value}`) }))} value={draft.lifestyle.stressLevel} />
      <OptionChips
        label={t('assessment.sleepHours')}
        onChange={(value) => patch((current) => ({ ...current, lifestyle: { ...current.lifestyle, averageSleepHours: Number.parseFloat(value) } }))}
        options={[5, 6, 7, 8, 9].map((value) => ({ value: String(value), label: `${value}h` }))}
        value={draft.lifestyle.averageSleepHours?.toString() ?? ''}
      />
    </View>
  );
}
