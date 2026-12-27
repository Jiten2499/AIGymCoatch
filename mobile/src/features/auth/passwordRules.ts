export const passwordMinLength = 8;

function unicode(pattern: string): RegExp | null {
  try {
    return new RegExp(pattern, 'u');
  } catch {
    return null;
  }
}

const uppercase = unicode('\\p{Lu}');
const lowercase = unicode('\\p{Ll}');
const digit = unicode('\\p{Nd}');
const letterOrDigit = unicode('[\\p{L}\\p{Nd}]');

function isUpper(character: string): boolean {
  return uppercase ? uppercase.test(character) : character !== character.toLowerCase() && character === character.toUpperCase();
}

function isLower(character: string): boolean {
  return lowercase ? lowercase.test(character) : character !== character.toUpperCase() && character === character.toLowerCase();
}

function isDigit(character: string): boolean {
  return digit ? digit.test(character) : /[0-9]/.test(character);
}

function isSpecial(character: string): boolean {
  if (letterOrDigit) {
    return !letterOrDigit.test(character);
  }
  const code = character.charCodeAt(0);
  return code < 128 ? !/[A-Za-z0-9]/.test(character) : false;
}

export function passwordRules(password: string) {
  const characters = password.split('');
  return [
    { key: 'length', label: `At least ${passwordMinLength} characters`, error: `Password must be at least ${passwordMinLength} characters.`, met: password.length >= passwordMinLength },
    { key: 'uppercase', label: 'One uppercase letter (A-Z)', error: 'Password must include an uppercase letter.', met: characters.some(isUpper) },
    { key: 'lowercase', label: 'One lowercase letter (a-z)', error: 'Password must include a lowercase letter.', met: characters.some(isLower) },
    { key: 'number', label: 'One number (0-9)', error: 'Password must include a number.', met: characters.some(isDigit) },
    { key: 'special', label: 'One special character (for example ! @ # $)', error: 'Password must include a special character.', met: characters.some(isSpecial) },
  ] as const;
}

export function passwordErrors(password: string): string[] {
  if (!password) {
    return ['Enter a password.'];
  }
  return passwordRules(password).filter((rule) => !rule.met).map((rule) => rule.error);
}
