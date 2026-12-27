import { describe, expect, it } from '@jest/globals';
import { loginSchema, registerSchema } from './schemas';

const registration = { email: 'ada@example.com', password: 'Abcde1!x', firstName: 'Ada', lastName: 'Lovelace', phone: '' };

describe('authentication validation', () => {
  it('accepts an eight-character registration password', () => {
    expect(registerSchema.safeParse(registration).success).toBe(true);
  });

  it('lists every failed password requirement', () => {
    const result = registerSchema.safeParse({ ...registration, password: 'abc' });
    expect(result.success).toBe(false);
    if (!result.success) {
      expect(result.error.issues.map((issue) => issue.message).join('\n')).toBe(
        'Password must be at least 8 characters.\nPassword must include an uppercase letter.\nPassword must include a number.\nPassword must include a special character.',
      );
    }
  });

  it('shows clear sign-in messages', () => {
    const empty = loginSchema.safeParse({ email: '', password: '' });
    expect(empty.success).toBe(false);
    if (!empty.success) {
      expect(empty.error.issues.map((issue) => issue.message)).toEqual(['Enter your email address.', 'Enter your password.']);
    }
    const invalid = loginSchema.safeParse({ email: 'ada', password: 'old' });
    expect(invalid.success).toBe(false);
    if (!invalid.success) {
      expect(invalid.error.issues[0]?.message).toBe('Enter a valid email address.');
    }
    expect(loginSchema.safeParse({ email: ' ada@example.com ', password: 'old' }).success).toBe(true);
  });
});
