import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { KeyboardAvoidingView, Platform, ScrollView, View } from 'react-native';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { ChoiceGroup } from '../../../components/forms/ChoiceGroup';
import { FormField } from '../../../components/forms/FormField';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppButton } from '../../../components/ui/AppButton';
import { AppText } from '../../../components/ui/AppText';
import { AppTextInput } from '../../../components/ui/AppTextInput';
import { errorText } from '../../../services/api/problem';
import { useSessionStore } from '../../../store/sessionStore';
import { useWorkspaceProfile } from '../../profile/workspaceProfile.queries';
import { useFitnessAssessment, useSaveFitnessAssessment } from '../api/assessment.queries';
import { DateOfBirthField } from '../controls/DateOfBirthField';
import { HeightWheel } from '../controls/HeightWheel';
import { WeightWheel } from '../controls/WeightWheel';
import { ageYears, bodyMassIndex, emptyDraft, fromAssessment, toPayload } from '../draft';
import type { AssessmentDraft } from '../types';
import { applyWorkspaceBasics } from '../workspaceBasics';
import { issuesFor } from '../wizard';

type Props = NativeStackScreenProps<AppStackParamList, 'AssessmentProfile'>;

export function AssessmentProfileScreen({ navigation }: Props) {
  const theme = useTheme();
  const { t } = useTranslation();
  const tenantId = useSessionStore((state) => state.currentTenant?.id ?? '');
  const assessment = useFitnessAssessment();
  const workspace = useWorkspaceProfile();
  const save = useSaveFitnessAssessment();
  const [draft, setDraft] = useState<AssessmentDraft>(emptyDraft);
  const [hydrated, setHydrated] = useState(false);
  const [issues, setIssues] = useState<string[]>([]);
  const hasRecord = useRef(false);

  useEffect(() => {
    setHydrated(false);
    hasRecord.current = false;
    setDraft(emptyDraft());
  }, [tenantId]);

  useEffect(() => {
    if (hydrated || assessment.isLoading || workspace.isLoading) {
      return;
    }
    const base = assessment.data ? fromAssessment(assessment.data) : emptyDraft();
    if (assessment.data) {
      hasRecord.current = true;
    }
    setDraft(applyWorkspaceBasics(base, workspace.data));
    setHydrated(true);
  }, [assessment.data, assessment.isLoading, hydrated, workspace.data, workspace.isLoading]);

  const patch = (updater: (current: AssessmentDraft) => AssessmentDraft) => setDraft(updater);
  const age = ageYears(draft.dateOfBirth);
  const bmi = bodyMassIndex(draft.heightCm, draft.currentWeightKg);
  const setUnit = (unit: AssessmentDraft['measurementUnit']) => patch((current) => ({ ...current, measurementUnit: unit }));

  const saveProfile = () => {
    const found = issuesFor('workout', 'body', draft);
    if (found.length > 0) {
      setIssues(found.map((item) => t(item.message)));
      return;
    }
    setIssues([]);
    save.mutate(
      { body: toPayload({ ...draft, currentStep: Math.max(1, draft.currentStep) }, {}), create: !hasRecord.current },
      {
        onSuccess: () => {
          hasRecord.current = true;
          navigation.goBack();
        },
      },
    );
  };

  return (
    <ScreenState error={assessment.isError ? errorText(assessment.error, t('common.offline')) : null} loading={!hydrated} onRetry={() => void assessment.refetch()}>
      <KeyboardAvoidingView behavior={Platform.OS === 'ios' ? 'padding' : undefined} style={{ flex: 1 }}>
        <ScrollView contentContainerStyle={{ gap: theme.spacing.lg, padding: theme.spacing.xl }} keyboardShouldPersistTaps="handled">
          <AppText variant="title">{t('assessment.sharedProfile')}</AppText>
          <AppText tone="muted">{t('assessment.profileIntro')}</AppText>
          <DateOfBirthField onChange={(value) => patch((current) => ({ ...current, dateOfBirth: value }))} required value={draft.dateOfBirth} />
          {age != null ? <AppText tone="muted">{t('assessment.age', { count: age })}</AppText> : null}
          <ChoiceGroup label={t('assessment.gender')} onChange={(value) => patch((current) => ({ ...current, gender: value }))} options={['Male', 'Female', 'Other', 'PreferNotToSay'].map((value) => ({ value, label: t(`assessment.genders.${value}`) }))} value={draft.gender} />
          <HeightWheel onStoredCm={(value) => patch((current) => ({ ...current, heightCm: value }))} onUnitChange={setUnit} required storedCm={draft.heightCm} unit={draft.measurementUnit} />
          <WeightWheel label={t('assessment.currentWeight')} onStoredKg={(value) => patch((current) => ({ ...current, currentWeightKg: value }))} onUnitChange={setUnit} required seedIfEmpty showUnitToggle storedKg={draft.currentWeightKg} unit={draft.measurementUnit} />
          <WeightWheel label={t('assessment.targetWeight')} onStoredKg={(value) => patch((current) => ({ ...current, targetWeightKg: value }))} storedKg={draft.targetWeightKg} unit={draft.measurementUnit} />
          <FormField label={t('assessment.country')}>
            <AppTextInput onChangeText={(value) => patch((current) => ({ ...current, country: value }))} value={draft.country} />
          </FormField>
          {bmi != null ? <AppText tone="muted">{t('assessment.bmi', { value: bmi })}</AppText> : null}
          {issues.map((message) => <AppText key={message} accessibilityRole="alert" tone="danger">{message}</AppText>)}
          {save.isError ? <AppText accessibilityRole="alert" tone="danger">{errorText(save.error, t('assessment.saveFailed'))}</AppText> : null}
          <View style={{ gap: theme.spacing.sm }}>
            <AppButton label={t('assessment.saveProfile')} loading={save.isPending} onPress={saveProfile} />
            <AppButton label={t('common.cancel')} onPress={() => navigation.goBack()} variant="secondary" />
          </View>
        </ScrollView>
      </KeyboardAvoidingView>
    </ScreenState>
  );
}
