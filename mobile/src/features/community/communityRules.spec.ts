import { describe, expect, it } from '@jest/globals';
import { canPublish, captionProblem, relativeTime, shareText } from './communityRules';

describe('community rules', () => {
  it('requires a caption for a general post and accepts a workout attachment', () => {
    expect(captionProblem('   ', true)).toBe('empty');
    expect(captionProblem('a'.repeat(501), false)).toBe('long');
    expect(canPublish('', 'none')).toBe(false);
    expect(canPublish('', 'workout')).toBe(true);
    expect(canPublish('Stronger', 'none')).toBe(true);
  });

  it('formats a short relative time and a share message without private notes', () => {
    expect(relativeTime(new Date(Date.now() - 5 * 60000).toISOString())).toBe('5 min ago');
    expect(shareText('Done', 'Upper Body')).toBe('Done\nUpper Body');
    expect(shareText('  ', null)).toBe('');
  });
});
