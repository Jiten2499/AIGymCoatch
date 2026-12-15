import { palette } from '../../../theme';
import type { ThemeColors } from '../../../theme';

export type ReviewTone = 'success' | 'warning' | 'info';

const amber = '#f5b942';

/** Accent colour for a feedback card. Colour is never the only cue; every card also has a title and glyph. */
export function toneColor(colors: ThemeColors, tone: ReviewTone): string {
  if (tone === 'success') {
    return colors.success;
  }
  return tone === 'warning' ? amber : palette.violet;
}

/** 12% tint of a #rrggbb colour used for card backgrounds. */
export function tint(color: string): string {
  return `${color}1f`;
}
