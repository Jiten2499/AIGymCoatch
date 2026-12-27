import { z } from 'zod';
import { passwordErrors } from './passwordRules';

const email = z.string().trim().superRefine((value, context) => {
  if (!value) {
    context.addIssue({ code: 'custom', message: 'Enter your email address.' });
  } else if (value.length > 256) {
    context.addIssue({ code: 'custom', message: 'Email address must be 256 characters or fewer.' });
  } else if (!z.email().safeParse(value).success) {
    context.addIssue({ code: 'custom', message: 'Enter a valid email address.' });
  }
});

function requiredName(label: string) {
  return z
    .string()
    .trim()
    .min(1, `Enter your ${label}.`)
    .max(100, `${label.charAt(0).toUpperCase()}${label.slice(1)} must be 100 characters or fewer.`);
}

export const loginSchema = z.object({
  email,
  password: z.string().min(1, 'Enter your password.'),
});

export const registerSchema = z.object({
  email,
  password: z.string().superRefine((value, context) => {
    const errors = passwordErrors(value);
    if (errors.length > 0) {
      context.addIssue({ code: 'custom', message: errors.join('\n') });
    }
  }),
  firstName: requiredName('first name'),
  lastName: requiredName('last name'),
  phone: z.string().trim().max(32, 'Phone number must be 32 characters or fewer.').optional(),
});

export const forgotSchema = z.object({
  email,
});

export type LoginValues = z.infer<typeof loginSchema>;
export type RegisterValues = z.infer<typeof registerSchema>;
export type ForgotValues = z.infer<typeof forgotSchema>;
