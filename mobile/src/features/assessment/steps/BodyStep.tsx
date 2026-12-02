import { useTranslation } from 'react-i18next';
import { View } from 'react-native';
import { ChoiceGroup } from '../../../components/forms/ChoiceGroup';
import { FormField } from '../../../components/forms/FormField';
import { AppText } from '../../../components/ui/AppText';
import { AppTextInput } from '../../../components/ui/AppTextInput';
import { MeasureField, NumberField } from '../AssessmentFields';
import { DateOfBirthField } from '../controls/DateOfBirthField';
import { HeightWheel } from '../controls/HeightWheel';
import { WeightWheel } from '../controls/WeightWheel';
import { ageYears, bodyMassIndex } from '../draft';
import type { AssessmentDraft } from '../types';
import { issueMessage, type DraftEditor } from '../wizard';

const measureKeys = ['chestCm', 'waistCm', 'hipCm', 'leftArmCm', 'rightArmCm', 'thighCm'] as const;

export function BodyStep({ draft, issues, patch }: DraftEditor) {
  const { t } = useTranslation();
  const imperial = draft.measurementUnit === 'Imperial';
  const age = ageYears(draft.dateOfBirth);
  const bmi = bodyMassIndex(draft.heightCm, draft.currentWeightKg);
  const setUnit = (unit: AssessmentDraft['measurementUnit']) => patch((current) => ({ ...current, measurementUnit: unit }));

  return (
    <View style={{ gap: 16 }}>
      <AppText variant="title">{t('assessment.wizard.body')}</AppText>
      <AppText tone="muted">{t('assessment.profileIntro')}</AppText>
      <DateOfBirthField
        error={issueMessage(issues, 'dateOfBirth') ? t(issueMessage(issues, 'dateOfBirth') ?? '') : undefined}
        onChange={(value) => patch((current) => ({ ...current, dateOfBirth: value }))}
        required
        value={draft.dateOfBirth}
      />
      {age != null ? <AppText tone="muted">{t('assessment.age', { count: age })}</AppText> : null}
      <ChoiceGroup label={t('assessment.gender')} onChange={(value) => patch((current) => ({ ...current, gender: value }))} options={['Male', 'Female', 'Other', 'PreferNotToSay'].map((value) => ({ value, label: t(`assessment.genders.${value}`) }))} value={draft.gender} />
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
      <WeightWheel
        error={issueMessage(issues, 'targetWeightKg') ? t(issueMessage(issues, 'targetWeightKg') ?? '') : undefined}
        label={t('assessment.targetWeight')}
        onStoredKg={(value) => patch((current) => ({ ...current, targetWeightKg: value }))}
        storedKg={draft.targetWeightKg}
        unit={draft.measurementUnit}
      />
      <MeasureField kind="length" label={imperial ? t('assessment.waistIn') : t('assessment.waistCm')} onStored={(value) => patch((current) => ({ ...current, waistCircumferenceCm: value }))} stored={draft.waistCircumferenceCm} unit={draft.measurementUnit} />
      <FormField error={issueMessage(issues, 'bodyFatPercentage') ? t(issueMessage(issues, 'bodyFatPercentage') ?? '') : undefined} label={t('assessment.bodyFat')}>
        <AppTextInput invalid={Boolean(issueMessage(issues, 'bodyFatPercentage'))} keyboardType="decimal-pad" onChangeText={(value) => patch((current) => ({ ...current, bodyFatPercentage: value }))} value={draft.bodyFatPercentage} />
      </FormField>
      <FormField label={t('assessment.country')}>
        <AppTextInput onChangeText={(value) => patch((current) => ({ ...current, country: value }))} value={draft.country} />
      </FormField>
      {bmi != null ? <AppText tone="muted">{t('assessment.bmi', { value: bmi })}</AppText> : null}
      <AppText tone="muted" variant="caption">{t('assessment.bmiNote')}</AppText>
      <AppText variant="label">{t('assessment.steps.measurements')}</AppText>
      <AppText tone="muted" variant="caption">{t('assessment.measurementsOptional')}</AppText>
      {measureKeys.map((key) => (
        <MeasureField
          key={key}
          kind="length"
          label={imperial ? t(`assessment.measureIn.${key}`) : t(`assessment.measure.${key}`)}
          onStored={(value) => patch((current) => ({ ...current, measurements: { ...current.measurements, [key]: value ? Number.parseFloat(value) : null } }))}
          stored={draft.measurements[key]?.toString() ?? ''}
          unit={draft.measurementUnit}
        />
      ))}
      <NumberField error={issueMessage(issues, 'measurementBodyFat')} label={t('assessment.measure.bodyFatPercentage')} onChange={(value) => patch((current) => ({ ...current, measurements: { ...current.measurements, bodyFatPercentage: value } }))} value={draft.measurements.bodyFatPercentage} />
      <FormField label={t('assessment.fitnessNotes')}>
        <AppTextInput multiline onChangeText={(value) => patch((current) => ({ ...current, measurements: { ...current.measurements, fitnessNotes: value } }))} value={draft.measurements.fitnessNotes} />
      </FormField>
    </View>
  );
}
