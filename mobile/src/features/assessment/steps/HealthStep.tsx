import { useTranslation } from 'react-i18next';
import { View } from 'react-native';
import { ChoiceGroup } from '../../../components/forms/ChoiceGroup';
import { FormField } from '../../../components/forms/FormField';
import { AppText } from '../../../components/ui/AppText';
import { AppTextInput } from '../../../components/ui/AppTextInput';
import { CommaListField } from '../AssessmentFields';
import { OptionChips } from '../controls/OptionChips';
import { MultiSelectChips } from '../MultiSelectChips';
import { weekDays } from '../types';
import { issueMessage, type DraftEditor } from '../wizard';

export function HealthStep({ draft, issues, patch }: DraftEditor) {
  const { t } = useTranslation();
  const yesNo = [{ value: 'Yes', label: t('assessment.yes') }, { value: 'No', label: t('assessment.no') }];
  return (
    <View style={{ gap: 16 }}>
      <AppText variant="title">{t('assessment.wizard.training')}</AppText>
      <AppText tone="muted">{t('assessment.healthPrivacy')}</AppText>
      <ChoiceGroup label={t('assessment.hasConditions')} onChange={(value) => patch((current) => ({ ...current, health: { ...current.health, hasMedicalConditions: value === 'Yes' } }))} options={yesNo} value={draft.health.hasMedicalConditions == null ? '' : draft.health.hasMedicalConditions ? 'Yes' : 'No'} />
      {draft.health.hasMedicalConditions ? <CommaListField label={t('assessment.conditions')} onChange={(values) => patch((current) => ({ ...current, health: { ...current.health, medicalConditions: values } }))} values={draft.health.medicalConditions} /> : null}
      <ChoiceGroup label={t('assessment.hasInjuries')} onChange={(value) => patch((current) => ({ ...current, health: { ...current.health, hasInjuries: value === 'Yes' } }))} options={yesNo} value={draft.health.hasInjuries == null ? '' : draft.health.hasInjuries ? 'Yes' : 'No'} />
      {draft.health.hasInjuries ? <FormField label={t('assessment.injuryDetails')}><AppTextInput multiline onChangeText={(value) => patch((current) => ({ ...current, health: { ...current.health, injuryDetails: value } }))} value={draft.health.injuryDetails} /></FormField> : null}
      <FormField label={t('assessment.limitations')}><AppTextInput multiline onChangeText={(value) => patch((current) => ({ ...current, health: { ...current.health, physicalLimitations: value } }))} value={draft.health.physicalLimitations} /></FormField>
      <CommaListField label={t('assessment.allergies')} onChange={(values) => patch((current) => ({ ...current, health: { ...current.health, foodAllergies: values } }))} values={draft.health.foodAllergies} />
      <FormField label={t('assessment.intolerances')}><AppTextInput multiline onChangeText={(value) => patch((current) => ({ ...current, health: { ...current.health, foodIntolerances: value } }))} value={draft.health.foodIntolerances} /></FormField>
      <FormField label={t('assessment.medications')}><AppTextInput multiline onChangeText={(value) => patch((current) => ({ ...current, health: { ...current.health, medications: value } }))} value={draft.health.medications} /></FormField>
      <FormField label={t('assessment.doctorRestrictions')}><AppTextInput multiline onChangeText={(value) => patch((current) => ({ ...current, health: { ...current.health, doctorRestrictions: value } }))} value={draft.health.doctorRestrictions} /></FormField>
      <FormField label={t('assessment.healthNotes')}><AppTextInput multiline onChangeText={(value) => patch((current) => ({ ...current, health: { ...current.health, additionalNotes: value } }))} value={draft.health.additionalNotes} /></FormField>
      <AppText variant="label">{t('assessment.safetyFlagsTitle')}</AppText>
      <AppText tone="muted" variant="caption">{t('assessment.safetyFlagsHint')}</AppText>
      {([
        ['isPregnant', 'isPregnant'],
        ['isBreastfeeding', 'isBreastfeeding'],
        ['hasKidneyDisease', 'hasKidneyDisease'],
        ['hasHeartFailure', 'hasHeartFailure'],
        ['hasPrescribedFluidRestriction', 'hasPrescribedFluidRestriction'],
        ['hasEatingDisorderConcern', 'hasEatingDisorderConcern'],
      ] as const).map(([key, labelKey]) => (
        <ChoiceGroup
          key={key}
          label={t(`assessment.safetyFlags.${labelKey}`)}
          onChange={(value) => patch((current) => ({ ...current, health: { ...current.health, [key]: value === 'Yes' } }))}
          options={yesNo}
          value={draft.health[key] == null ? '' : draft.health[key] ? 'Yes' : 'No'}
        />
      ))}
      <ChoiceGroup label={t('assessment.location')} onChange={(value) => patch((current) => ({ ...current, workout: { ...current.workout, location: value } }))} options={['Gym', 'Home', 'Outdoor', 'Mixed'].map((value) => ({ value, label: t(`assessment.locations.${value}`) }))} value={draft.workout.location} />
      <FormField label={t('assessment.experience')}><AppTextInput onChangeText={(value) => patch((current) => ({ ...current, workout: { ...current.workout, experience: value } }))} value={draft.workout.experience} /></FormField>
      <OptionChips
        error={issueMessage(issues, 'daysPerWeek') ? t(issueMessage(issues, 'daysPerWeek') ?? '') : undefined}
        label={t('assessment.daysPerWeek')}
        onChange={(value) => patch((current) => ({ ...current, workout: { ...current.workout, daysPerWeek: Number.parseInt(value, 10) } }))}
        options={[1, 2, 3, 4, 5, 6, 7].map((value) => ({ value: String(value), label: String(value) }))}
        value={draft.workout.daysPerWeek?.toString() ?? ''}
      />
      <MultiSelectChips label={t('assessment.preferredDays')} onChange={(values) => patch((current) => ({ ...current, workout: { ...current.workout, preferredDays: values } }))} options={weekDays.map((value) => ({ value, label: t(`assessment.days.${value}`) }))} values={draft.workout.preferredDays} />
      <OptionChips
        label={t('assessment.duration')}
        onChange={(value) => patch((current) => ({ ...current, workout: { ...current.workout, durationMinutes: Number.parseInt(value, 10) } }))}
        options={[20, 30, 45, 60, 90].map((value) => ({ value: String(value), label: t('assessment.minutes', { count: value }) }))}
        value={draft.workout.durationMinutes?.toString() ?? ''}
      />
      <OptionChips
        label={t('assessment.preferredTime')}
        onChange={(value) => patch((current) => ({ ...current, workout: { ...current.workout, preferredTime: value } }))}
        options={['Morning', 'Afternoon', 'Evening', 'Flexible'].map((value) => ({ value, label: t(`assessment.times.${value}`) }))}
        value={draft.workout.preferredTime}
      />
      <MultiSelectChips label={t('assessment.equipment')} onChange={(values) => patch((current) => ({ ...current, workout: { ...current.workout, equipment: values } }))} options={['FullGym', 'Dumbbells', 'Barbells', 'ResistanceBands', 'Treadmill', 'ExerciseBike', 'PullUpBar', 'BodyweightOnly', 'Other'].map((value) => ({ value, label: t(`assessment.equipmentOptions.${value}`) }))} values={draft.workout.equipment} />
      <MultiSelectChips label={t('assessment.styles')} onChange={(values) => patch((current) => ({ ...current, workout: { ...current.workout, trainingStyles: values } }))} options={['Strength', 'Cardio', 'HIIT', 'Yoga', 'Functional', 'Bodyweight'].map((value) => ({ value, label: t(`assessment.styleOptions.${value}`) }))} values={draft.workout.trainingStyles} />
      <CommaListField label={t('assessment.muscleGroups')} onChange={(values) => patch((current) => ({ ...current, workout: { ...current.workout, preferredMuscleGroups: values } }))} values={draft.workout.preferredMuscleGroups} />
      <FormField label={t('assessment.avoidExercises')}><AppTextInput multiline onChangeText={(value) => patch((current) => ({ ...current, workout: { ...current.workout, exercisesToAvoid: value } }))} value={draft.workout.exercisesToAvoid} /></FormField>
      <FormField label={t('assessment.cardio')}><AppTextInput onChangeText={(value) => patch((current) => ({ ...current, workout: { ...current.workout, cardioPreference: value } }))} value={draft.workout.cardioPreference} /></FormField>
      <FormField label={t('assessment.restDays')}><AppTextInput onChangeText={(value) => patch((current) => ({ ...current, workout: { ...current.workout, restDayPreference: value } }))} value={draft.workout.restDayPreference} /></FormField>
    </View>
  );
}
