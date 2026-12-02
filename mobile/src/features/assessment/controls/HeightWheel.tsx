import { useEffect, useRef } from 'react';
import { useTranslation } from 'react-i18next';
import { View } from 'react-native';
import { FormField } from '../../../components/forms/FormField';
import { AppText } from '../../../components/ui/AppText';
import type { UnitSystem } from '../../fitness/types';
import { cmToTotalInches, formatFeetInches, formatMeasure, parseStoredCm, totalInchesToCm } from '../units';
import { NumericWheel } from './NumericWheel';
import { SegmentedToggle } from './SegmentedToggle';

type HeightWheelProps = {
  storedCm: string;
  unit: UnitSystem;
  onStoredCm: (value: string) => void;
  onUnitChange: (unit: UnitSystem) => void;
  error?: string;
  required?: boolean;
};

export function HeightWheel({ storedCm, unit, onStoredCm, onUnitChange, error, required }: HeightWheelProps) {
  const { t } = useTranslation();
  const seeded = useRef(false);
  const cm = Math.min(220, Math.max(120, Math.round(parseStoredCm(storedCm, 170))));
  const inches = Math.min(87, Math.max(48, cmToTotalInches(parseStoredCm(storedCm, 170))));

  useEffect(() => {
    if (!seeded.current && !storedCm.trim()) {
      seeded.current = true;
      onStoredCm(formatMeasure(cm));
    }
  }, [cm, onStoredCm, storedCm]);

  return (
    <FormField error={error} label={t('assessment.height')} required={required}>
      <View style={{ gap: 12 }}>
        <SegmentedToggle
          onChange={(value) => onUnitChange(value as UnitSystem)}
          options={[
            { value: 'Metric', label: t('assessment.unitCm') },
            { value: 'Imperial', label: t('assessment.unitFtIn') },
          ]}
          value={unit}
        />
        {unit === 'Metric' ? (
          <NumericWheel
            accessibilityLabel={t('assessment.height')}
            formatLabel={(value) => `${value} cm`}
            max={220}
            min={120}
            onChange={(value) => onStoredCm(formatMeasure(value))}
            step={1}
            value={cm}
          />
        ) : (
          <NumericWheel
            accessibilityLabel={t('assessment.height')}
            formatLabel={(value) => formatFeetInches(value)}
            max={87}
            min={48}
            onChange={(value) => onStoredCm(formatMeasure(totalInchesToCm(value)))}
            step={1}
            value={inches}
          />
        )}
        <AppText tone="muted" variant="caption" style={{ textAlign: 'center' }}>
          {unit === 'Metric' ? `${cm} cm` : formatFeetInches(inches)}
        </AppText>
      </View>
    </FormField>
  );
}
