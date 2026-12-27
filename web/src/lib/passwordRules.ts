export const passwordMinLength = 8;

const uppercase = new RegExp("\\p{Lu}", "u");
const lowercase = new RegExp("\\p{Ll}", "u");
const digit = new RegExp("\\p{Nd}", "u");
const letterOrDigit = new RegExp("[\\p{L}\\p{Nd}]", "u");

export function passwordRules(password: string) {
  const characters = password.split("");
  return [
    { key: "length", label: `At least ${passwordMinLength} characters`, error: `Password must be at least ${passwordMinLength} characters.`, met: password.length >= passwordMinLength },
    { key: "uppercase", label: "One uppercase letter (A-Z)", error: "Password must include an uppercase letter.", met: characters.some((character) => uppercase.test(character)) },
    { key: "lowercase", label: "One lowercase letter (a-z)", error: "Password must include a lowercase letter.", met: characters.some((character) => lowercase.test(character)) },
    { key: "number", label: "One number (0-9)", error: "Password must include a number.", met: characters.some((character) => digit.test(character)) },
    { key: "special", label: "One special character (for example ! @ # $)", error: "Password must include a special character.", met: characters.some((character) => !letterOrDigit.test(character)) },
  ];
}

export function passwordErrors(password: string): string[] {
  if (!password) {
    return ["Enter a password."];
  }
  return passwordRules(password).filter((rule) => !rule.met).map((rule) => rule.error);
}

export function newPasswordErrors(password: string, confirm: string): string[] {
  const errors = passwordErrors(password);
  if (!confirm) {
    errors.push("Confirm your password.");
  } else if (password !== confirm) {
    errors.push("Passwords do not match.");
  }
  return errors;
}
