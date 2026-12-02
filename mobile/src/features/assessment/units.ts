import type { AssessmentDraft } from './types';

const cmPerInch = 2.54;
const poundsPerKg = 2.2046226218;

export function formatMeasure(value: number) {
  const rounded = Math.round(value * 10) / 10;
  return Number.isInteger(rounded) ? String(rounded) : rounded.toFixed(1);
}

export function lengthToDisplay(cm: string, unit: AssessmentDraft['measurementUnit']) {
  if (unit === 'Metric' || !cm.trim()) {
    return cm;
  }
  const parsed = Number.parseFloat(cm);
  return Number.isFinite(parsed) ? formatMeasure(parsed / cmPerInch) : '';
}

export function lengthToStored(display: string, unit: AssessmentDraft['measurementUnit']) {
  if (!display.trim()) {
    return '';
  }
  const parsed = Number.parseFloat(display);
  if (!Number.isFinite(parsed)) {
    return '';
  }
  return unit === 'Metric' ? formatMeasure(parsed) : formatMeasure(parsed * cmPerInch);
}

export function weightToDisplay(kg: string, unit: AssessmentDraft['measurementUnit']) {
  if (unit === 'Metric' || !kg.trim()) {
    return kg;
  }
  const parsed = Number.parseFloat(kg);
  return Number.isFinite(parsed) ? formatMeasure(parsed * poundsPerKg) : '';
}

export function weightToStored(display: string, unit: AssessmentDraft['measurementUnit']) {
  if (!display.trim()) {
    return '';
  }
  const parsed = Number.parseFloat(display);
  if (!Number.isFinite(parsed)) {
    return '';
  }
  return unit === 'Metric' ? formatMeasure(parsed) : formatMeasure(parsed / poundsPerKg);
}

export function lengthNumberToDisplay(cm: number | null, unit: AssessmentDraft['measurementUnit']) {
  return cm == null ? '' : lengthToDisplay(String(cm), unit);
}

export function lengthNumberToStored(display: string, unit: AssessmentDraft['measurementUnit']) {
  const stored = lengthToStored(display, unit);
  if (!stored) {
    return null;
  }
  const parsed = Number.parseFloat(stored);
  return Number.isFinite(parsed) ? parsed : null;
}

export function cmToTotalInches(cm: number) {
  return Math.round(cm / cmPerInch);
}

export function totalInchesToCm(inches: number) {
  return Math.round(inches * cmPerInch * 10) / 10;
}

export function formatFeetInches(totalInches: number) {
  const feet = Math.floor(totalInches / 12);
  const inches = totalInches % 12;
  return `${feet}' ${inches}"`;
}

export function parseStoredCm(value: string, fallback = 170) {
  const parsed = Number.parseFloat(value);
  return Number.isFinite(parsed) ? parsed : fallback;
}

export function parseStoredKg(value: string, fallback = 70) {
  const parsed = Number.parseFloat(value);
  return Number.isFinite(parsed) ? parsed : fallback;
}
