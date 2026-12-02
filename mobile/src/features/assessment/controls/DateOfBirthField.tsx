import DateTimePicker, { type DateTimePickerEvent } from '@react-native-community/datetimepicker';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Modal, Platform, Pressable, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { FormField } from '../../../components/forms/FormField';
import { AppButton } from '../../../components/ui/AppButton';
import { AppText } from '../../../components/ui/AppText';
import { displayDateOnly, earliestBirthDate, formatDateOnly, latestBirthDate, parseDateOnly } from './dateOnly';

type DateOfBirthFieldProps = {
  value: string;
  onChange: (value: string) => void;
  error?: string;
  required?: boolean;
};

export function DateOfBirthField({ value, onChange, error, required }: DateOfBirthFieldProps) {
  const theme = useTheme();
  const { t, i18n } = useTranslation();
  const [open, setOpen] = useState(false);
  const selected = parseDateOnly(value) ?? new Date(1995, 0, 1);
  const max = latestBirthDate();
  const min = earliestBirthDate();

  const apply = (event: DateTimePickerEvent, date?: Date) => {
    if (Platform.OS === 'android') {
      setOpen(false);
    }
    if (event.type === 'dismissed' || !date) {
      return;
    }
    const next = date > max ? max : date < min ? min : date;
    onChange(formatDateOnly(next));
  };

  return (
    <FormField error={error} label={t('assessment.dateOfBirth')} required={required}>
      <Pressable
        accessibilityHint={t('assessment.changeDate')}
        accessibilityLabel={value ? displayDateOnly(value, i18n.language) : t('assessment.pickDate')}
        accessibilityRole="button"
        onPress={() => setOpen(true)}
        style={{
          alignItems: 'center',
          backgroundColor: theme.colors.surface,
          borderColor: error ? theme.colors.danger : theme.colors.border,
          borderRadius: theme.radius.lg,
          borderWidth: 1,
          flexDirection: 'row',
          gap: theme.spacing.md,
          minHeight: theme.control.minTouch,
          paddingHorizontal: theme.spacing.lg,
        }}
      >
        <AppText tone="accent" variant="label">📅</AppText>
        <AppText style={{ flex: 1 }}>{value ? displayDateOnly(value, i18n.language) : t('assessment.pickDate')}</AppText>
        <AppText tone="accent" variant="label">{t('assessment.changeDate')}</AppText>
      </Pressable>
      {open && Platform.OS === 'android' ? (
        <DateTimePicker display="calendar" maximumDate={max} minimumDate={min} mode="date" onChange={apply} value={selected} />
      ) : null}
      {Platform.OS === 'ios' ? (
        <Modal animationType="slide" onRequestClose={() => setOpen(false)} transparent visible={open}>
          <Pressable onPress={() => setOpen(false)} style={{ backgroundColor: theme.colors.overlay, flex: 1, justifyContent: 'flex-end' }}>
            <Pressable onPress={(event) => event.stopPropagation()} style={{ backgroundColor: theme.colors.surface, borderTopLeftRadius: theme.radius.lg, borderTopRightRadius: theme.radius.lg, gap: theme.spacing.md, padding: theme.spacing.xl }}>
              <AppText variant="title">{t('assessment.dateOfBirth')}</AppText>
              <DateTimePicker display="spinner" maximumDate={max} minimumDate={min} mode="date" onChange={apply} value={selected} />
              <AppButton label={t('assessment.done')} onPress={() => setOpen(false)} />
            </Pressable>
          </Pressable>
        </Modal>
      ) : null}
    </FormField>
  );
}
