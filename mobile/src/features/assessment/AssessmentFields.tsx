import { useEffect, useRef, useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { View } from 'react-native';
import { FormField } from '../../components/forms/FormField';
import { AppTextInput } from '../../components/ui/AppTextInput';
import type { UnitSystem } from '../fitness/types';
import { lengthToDisplay, lengthToStored, weightToDisplay, weightToStored } from './units';

type MeasureFieldProps = {
  label: string;
  stored: string;
  unit: UnitSystem;
  kind: 'length' | 'weight';
  required?: boolean;
  error?: string;
  onStored: (value: string) => void;
};

export function MeasureField({ label, stored, unit, kind, required, error, onStored }: MeasureFieldProps) {
  const toDisplay = kind === 'length' ? lengthToDisplay : weightToDisplay;
  const toStored = kind === 'length' ? lengthToStored : weightToStored;
  const [text, setText] = useState(() => toDisplay(stored, unit));
  const storedRef = useRef(stored);
  storedRef.current = stored;

  useEffect(() => {
    setText(toDisplay(storedRef.current, unit));
  }, [toDisplay, unit]);

  return (
    <FormField error={error} label={label} required={required}>
      <AppTextInput
        accessibilityLabel={label}
        invalid={Boolean(error)}
        keyboardType="decimal-pad"
        onChangeText={(value) => {
          setText(value);
          if (!value.trim() || Number.isFinite(Number.parseFloat(value))) {
            onStored(toStored(value, unit));
          }
        }}
        value={text}
      />
    </FormField>
  );
}

type CommaListFieldProps = {
  label: string;
  values: string[];
  onChange: (values: string[]) => void;
};

export function CommaListField({ label, values, onChange }: CommaListFieldProps) {
  const [text, setText] = useState(values.join(', '));
  return (
    <FormField label={label}>
      <AppTextInput
        accessibilityLabel={label}
        multiline
        onChangeText={(value) => {
          setText(value);
          onChange(value.split(',').map((item) => item.trim()).filter(Boolean));
        }}
        value={text}
      />
    </FormField>
  );
}

export function NumberField({ label, value, error, onChange }: { label: string; value: number | null; error?: string; onChange: (value: number | null) => void }) {
  const { t } = useTranslation();
  const [text, setText] = useState(value == null ? '' : String(value));
  return (
    <FormField error={error ? t(error) : undefined} label={label}>
      <AppTextInput
        accessibilityLabel={label}
        invalid={Boolean(error)}
        keyboardType="decimal-pad"
        onChangeText={(next) => {
          setText(next);
          if (!next.trim()) {
            onChange(null);
            return;
          }
          const parsed = Number.parseFloat(next);
          if (Number.isFinite(parsed)) {
            onChange(parsed);
          }
        }}
        value={text}
      />
    </FormField>
  );
}

export function CardGrid({ children }: { children: ReactNode }) {
  return <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: 12 }}>{children}</View>;
}
