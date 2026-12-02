import { useEffect, useRef } from 'react';
import { useTranslation } from 'react-i18next';
import { View } from 'react-native';
import { FormField } from '../../../components/forms/FormField';
import { AppText } from '../../../components/ui/AppText';
import type { UnitSystem } from '../../fitness/types';
import { formatMeasure, parseStoredKg, weightToDisplay, weightToStored } from '../units';
import { NumericWheel } from './NumericWheel';
import { SegmentedToggle } from './SegmentedToggle';

type WeightWheelProps = {
  label: string;
  storedKg: string;
  unit: UnitSystem;
  onStoredKg: (value: string) => void;
  onUnitChange?: (unit: UnitSystem) => void;
  error?: string;
  required?: boolean;
  showUnitToggle?: boolean;
  seedIfEmpty?: boolean;
};

export function WeightWheel({ label, storedKg, unit, onStoredKg, onUnitChange, error, required, showUnitToggle = false, seedIfEmpty = false }: WeightWheelProps) {
  const { t } = useTranslation();
  const seeded = useRef(false);
  const kg = Math.min(180, Math.max(35, Math.round(parseStoredKg(storedKg, 70) * 2) / 2));
  const display = Number.parseFloat(weightToDisplay(String(kg), unit) || (unit === 'Metric' ? String(kg) : '154'));
  const wheelValue = unit === 'Metric' ? kg : Math.min(400, Math.max(80, Math.round(display)));

  useEffect(() => {
    if (seedIfEmpty && !seeded.current && !storedKg.trim()) {
      seeded.current = true;
      onStoredKg(formatMeasure(kg));
    }
  }, [kg, onStoredKg, seedIfEmpty, storedKg]);

  return (
    <FormField error={error} label={label} required={required}>
      <View style={{ gap: 12 }}>
        {showUnitToggle && onUnitChange ? (
          <SegmentedToggle
            onChange={(value) => onUnitChange(value as UnitSystem)}
            options={[
              { value: 'Metric', label: t('assessment.unitKg') },
              { value: 'Imperial', label: t('assessment.unitLb') },
            ]}
            value={unit}
          />
        ) : null}
        <NumericWheel
          accessibilityLabel={label}
          formatLabel={(value) => `${value} ${unit === 'Metric' ? 'kg' : 'lb'}`}
          max={unit === 'Metric' ? 180 : 400}
          min={unit === 'Metric' ? 35 : 80}
          onChange={(value) => onStoredKg(unit === 'Metric' ? formatMeasure(value) : weightToStored(String(value), 'Imperial'))}
          step={unit === 'Metric' ? 0.5 : 1}
          value={wheelValue}
        />
        <AppText tone="muted" variant="caption" style={{ textAlign: 'center' }}>
          {unit === 'Metric' ? `${formatMeasure(kg)} kg` : `${wheelValue} lb`}
        </AppText>
      </View>
    </FormField>
  );
}
