import { displayDateOnly, formatDateOnly, parseDateOnly } from './dateOnly';
import { cmToTotalInches, formatFeetInches, totalInchesToCm } from '../units';

describe('assessment interactive controls helpers', () => {
  it('keeps date-only values free of timezone shifts', () => {
    expect(formatDateOnly(parseDateOnly('1995-04-14')!)).toBe('1995-04-14');
    expect(displayDateOnly('1995-04-14', 'en-GB')).toContain('1995');
    expect(parseDateOnly('not-a-date')).toBeNull();
  });

  it('converts height between centimetres and inches', () => {
    expect(cmToTotalInches(177.8)).toBe(70);
    expect(totalInchesToCm(70)).toBe(177.8);
    expect(formatFeetInches(70)).toBe('5\' 10"');
  });
});
