import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ScrollView, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { FeatureGate } from '../../../components/access/FeatureGate';
import { FormField } from '../../../components/forms/FormField';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppButton } from '../../../components/ui/AppButton';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { AppTextInput } from '../../../components/ui/AppTextInput';
import { featureCodes } from '../../../constants/access';
import { formatDate } from '../../../services/localization/format';
import { errorText } from '../../../services/api/problem';
import { useFitnessProfile, useMeasurements, useRecordMeasurement } from '../../fitness/api/queries';
import type { Measurement } from '../../fitness/types';

type FormState = {
  weight: string;
  bodyFatPercentage: string;
  chest: string;
  waist: string;
  hip: string;
  arm: string;
  thigh: string;
  notes: string;
};

const emptyForm = (): FormState => ({
  weight: '',
  bodyFatPercentage: '',
  chest: '',
  waist: '',
  hip: '',
  arm: '',
  thigh: '',
  notes: '',
});

function parseOptional(value: string, min: number, max: number): number | null | 'invalid' {
  const trimmed = value.trim();
  if (!trimmed) {
    return null;
  }
  const parsed = Number(trimmed);
  if (!Number.isFinite(parsed) || parsed < min || parsed > max) {
    return 'invalid';
  }
  return parsed;
}

export function MeasurementsScreen() {
  const theme = useTheme();
  const { t, i18n } = useTranslation();
  const measurements = useMeasurements();
  const profile = useFitnessProfile();
  const save = useRecordMeasurement();
  const [form, setForm] = useState<FormState>(emptyForm);
  const [formError, setFormError] = useState<string | null>(null);
  const items = measurements.data?.items ?? [];
  const latest = items[0] ?? null;
  const lengthUnit = profile.data?.unitSystem === 'Imperial' ? 'in' : 'cm';
  const weightUnit = profile.data?.unitSystem === 'Imperial' ? 'lb' : 'kg';

  useEffect(() => {
    if (!save.isSuccess) {
      return;
    }
    setForm(emptyForm());
  }, [save.isSuccess]);

  const setField = (key: keyof FormState, value: string) => {
    setForm((current) => ({ ...current, [key]: value }));
  };

  const submit = () => {
    const weight = parseOptional(form.weight, 1, 500);
    const bodyFatPercentage = parseOptional(form.bodyFatPercentage, 1, 70);
    const chest = parseOptional(form.chest, 1, 500);
    const waist = parseOptional(form.waist, 1, 500);
    const hip = parseOptional(form.hip, 1, 500);
    const arm = parseOptional(form.arm, 1, 500);
    const thigh = parseOptional(form.thigh, 1, 500);

    if ([weight, bodyFatPercentage, chest, waist, hip, arm, thigh].includes('invalid')) {
      setFormError(t('journey.invalidNumber'));
      return;
    }

    const hasAny = [weight, bodyFatPercentage, chest, waist, hip, arm, thigh].some((value) => value != null);
    if (!hasAny) {
      setFormError(t('journey.measurementNeedOne'));
      return;
    }

    setFormError(null);
    const today = new Date().toISOString().slice(0, 10);
    save.mutate({
      unitSystem: profile.data?.unitSystem ?? 'Metric',
      measurementDate: today,
      weight: weight === 'invalid' ? null : weight,
      bodyFatPercentage: bodyFatPercentage === 'invalid' ? null : bodyFatPercentage,
      chest: chest === 'invalid' ? null : chest,
      waist: waist === 'invalid' ? null : waist,
      hip: hip === 'invalid' ? null : hip,
      arm: arm === 'invalid' ? null : arm,
      thigh: thigh === 'invalid' ? null : thigh,
      notes: form.notes.trim() || null,
    });
  };

  return (
    <FeatureGate code={featureCodes.workoutPlans}>
      <ScreenState error={measurements.isError ? errorText(measurements.error, t('common.offline')) : null} loading={measurements.isLoading} onRetry={() => void measurements.refetch()}>
        <ScrollView contentContainerStyle={{ gap: theme.spacing.lg, padding: theme.spacing.xl, paddingBottom: theme.spacing.xl * 2 }}>
          <View style={{ gap: theme.spacing.xs }}>
            <AppText variant="title">{t('journey.measurements')}</AppText>
            <AppText tone="muted">{t('journey.measurementsSubtitle')}</AppText>
          </View>
          {latest ? <MeasurementCard item={latest} locale={i18n.language} title={t('journey.latest')} /> : <AppText tone="muted">{t('journey.measurementsEmpty')}</AppText>}
          <AppCard>
            <AppText variant="label">{t('journey.logMeasurements')}</AppText>
            <AppText tone="muted" variant="caption">{t('journey.measurementOptionalHint')}</AppText>
            <FormField label={`${t('journey.weight')} (${weightUnit})`}>
              <AppTextInput accessibilityLabel={t('journey.weight')} keyboardType="decimal-pad" onChangeText={(value) => setField('weight', value)} value={form.weight} />
            </FormField>
            <FormField label={t('journey.bodyFat')}>
              <AppTextInput accessibilityLabel={t('journey.bodyFat')} keyboardType="decimal-pad" onChangeText={(value) => setField('bodyFatPercentage', value)} value={form.bodyFatPercentage} />
            </FormField>
            <FormField label={`${t('journey.chest')} (${lengthUnit})`}>
              <AppTextInput accessibilityLabel={t('journey.chest')} keyboardType="decimal-pad" onChangeText={(value) => setField('chest', value)} value={form.chest} />
            </FormField>
            <FormField label={`${t('journey.waist')} (${lengthUnit})`}>
              <AppTextInput accessibilityLabel={t('journey.waist')} keyboardType="decimal-pad" onChangeText={(value) => setField('waist', value)} value={form.waist} />
            </FormField>
            <FormField label={`${t('journey.hip')} (${lengthUnit})`}>
              <AppTextInput accessibilityLabel={t('journey.hip')} keyboardType="decimal-pad" onChangeText={(value) => setField('hip', value)} value={form.hip} />
            </FormField>
            <FormField label={`${t('journey.arm')} (${lengthUnit})`}>
              <AppTextInput accessibilityLabel={t('journey.arm')} keyboardType="decimal-pad" onChangeText={(value) => setField('arm', value)} value={form.arm} />
            </FormField>
            <FormField label={`${t('journey.thigh')} (${lengthUnit})`}>
              <AppTextInput accessibilityLabel={t('journey.thigh')} keyboardType="decimal-pad" onChangeText={(value) => setField('thigh', value)} value={form.thigh} />
            </FormField>
            <FormField label={t('journey.measurementNotes')}>
              <AppTextInput accessibilityLabel={t('journey.measurementNotes')} onChangeText={(value) => setField('notes', value)} value={form.notes} />
            </FormField>
            {formError ? <AppText accessibilityRole="alert" tone="danger">{formError}</AppText> : null}
            {save.isError ? <AppText accessibilityRole="alert" tone="danger">{errorText(save.error, t('common.offline'))}</AppText> : null}
            {save.isSuccess ? <AppText tone="accent">{t('journey.saved')}</AppText> : null}
            <AppButton label={t('journey.saveMeasurement')} loading={save.isPending} onPress={submit} />
          </AppCard>
          <View style={{ gap: theme.spacing.sm }}>
            <AppText variant="label">{t('journey.measurementHistory')}</AppText>
            {items.map((item) => <MeasurementCard item={item} key={item.id} locale={i18n.language} />)}
          </View>
        </ScrollView>
      </ScreenState>
    </FeatureGate>
  );
}

function MeasurementCard({ item, locale, title }: { item: Measurement; locale: string; title?: string }) {
  const { t } = useTranslation();
  const fields = [
    item.weight !== null ? `${t('journey.weight')}: ${item.weight}` : null,
    item.bodyFatPercentage !== null ? `${t('journey.bodyFat')}: ${item.bodyFatPercentage}` : null,
    item.chest !== null ? `${t('journey.chest')}: ${item.chest}` : null,
    item.waist !== null ? `${t('journey.waist')}: ${item.waist}` : null,
    item.hip !== null ? `${t('journey.hip')}: ${item.hip}` : null,
    item.arm !== null ? `${t('journey.arm')}: ${item.arm}` : null,
    item.thigh !== null ? `${t('journey.thigh')}: ${item.thigh}` : null,
  ].filter(Boolean);
  return (
    <AppCard>
      {title ? <AppText variant="label">{title}</AppText> : null}
      <AppText>{formatDate(new Date(`${item.measurementDate}T00:00:00`), locale)}</AppText>
      {fields.map((field) => <AppText key={field}>{field}</AppText>)}
      {item.notes ? <AppText tone="muted">{item.notes}</AppText> : null}
    </AppCard>
  );
}
