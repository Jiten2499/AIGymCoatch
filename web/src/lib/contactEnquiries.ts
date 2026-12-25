import { apiRoot } from "./api";

export const enquiryTypes = [
  ["General", "General enquiry"],
  ["ProductDemo", "Product demonstration"],
  ["Pricing", "Pricing and subscription"],
  ["Onboarding", "Gym onboarding"],
  ["TechnicalSupport", "Technical support"],
  ["Partnership", "Partnership"],
  ["Other", "Other"],
] as const;

export const enquiryStatuses = [
  ["New", "New"],
  ["InProgress", "In Progress"],
  ["Resolved", "Resolved"],
  ["Closed", "Closed"],
] as const;

export const countryCodes = [
  ["+91", "India (+91)"],
  ["+1", "United States / Canada (+1)"],
  ["+44", "United Kingdom (+44)"],
  ["+971", "United Arab Emirates (+971)"],
  ["+61", "Australia (+61)"],
  ["+65", "Singapore (+65)"],
  ["+966", "Saudi Arabia (+966)"],
  ["+974", "Qatar (+974)"],
  ["+64", "New Zealand (+64)"],
  ["+27", "South Africa (+27)"],
] as const;

export const messageLimits = { min: 10, max: 4000 } as const;

export type ContactDraft = {
  fullName: string;
  email: string;
  countryCode: string;
  phone: string;
  businessName: string;
  enquiryType: string;
  message: string;
  privacyConsent: boolean;
  website: string;
};

export type ContactErrors = Partial<Record<keyof ContactDraft, string>>;

export const emptyContactDraft: ContactDraft = {
  fullName: "",
  email: "",
  countryCode: "+91",
  phone: "",
  businessName: "",
  enquiryType: "",
  message: "",
  privacyConsent: false,
  website: "",
};

export function enquiryTypeLabel(value: string) {
  return enquiryTypes.find(([key]) => key === value)?.[1] ?? value;
}

export function enquiryStatusLabel(value: string) {
  return enquiryStatuses.find(([key]) => key === value)?.[1] ?? value;
}

export function fullPhone(draft: Pick<ContactDraft, "countryCode" | "phone">) {
  return `${draft.countryCode}${draft.phone.replace(/[\s\-().]/g, "")}`;
}

export function validateContact(draft: ContactDraft): ContactErrors {
  const errors: ContactErrors = {};
  const name = draft.fullName.trim();
  if (name.length < 2 || name.length > 120) errors.fullName = "Enter your full name.";
  else if (/[<>]|https?:\/\//i.test(name)) errors.fullName = "Your name cannot contain links or angle brackets.";
  if (!/^[^@\s<>]+@[^@\s<>]+\.[^@\s<>]{2,}$/.test(draft.email.trim())) errors.email = "Enter a valid business email address.";
  if (!/^\+[1-9]\d{7,14}$/.test(fullPhone(draft))) errors.phone = "Enter a valid phone number for the selected country code.";
  if (draft.businessName.trim().length > 160) errors.businessName = "Keep the business name under 160 characters.";
  else if (/[<>]/.test(draft.businessName)) errors.businessName = "The business name cannot contain angle brackets.";
  if (!enquiryTypes.some(([key]) => key === draft.enquiryType)) errors.enquiryType = "Choose an enquiry type.";
  const message = draft.message.trim();
  if (message.length < messageLimits.min || message.length > messageLimits.max) errors.message = `Write a message between ${messageLimits.min} and ${messageLimits.max} characters.`;
  else if ((message.match(/https?:\/\/|www\./gi) ?? []).length > 3) errors.message = "Include at most 3 links in your message.";
  if (!draft.privacyConsent) errors.privacyConsent = "Agree to the privacy policy so we can respond.";
  return errors;
}

export class ContactSubmitError extends Error {}

export function submitErrorMessage(status: number, detail: string | null) {
  if (status === 429) return "You have sent several enquiries in a short time. Please wait a few minutes and try again.";
  if (status === 400 && detail) return detail;
  return "We could not send your enquiry right now. Please try again shortly.";
}

export async function submitContactEnquiry(draft: ContactDraft): Promise<{ enquiryNumber: string }> {
  let response: Response;
  try {
    response = await fetch(`${apiRoot()}/public/contact-enquiries`, {
      method: "POST",
      headers: { Accept: "application/json", "Content-Type": "application/json" },
      body: JSON.stringify({
        fullName: draft.fullName.trim(),
        email: draft.email.trim(),
        phoneNumber: fullPhone(draft),
        businessName: draft.businessName.trim() || null,
        enquiryType: draft.enquiryType,
        message: draft.message.trim(),
        privacyConsent: draft.privacyConsent,
        website: draft.website,
      }),
    });
  } catch {
    throw new ContactSubmitError(submitErrorMessage(0, null));
  }
  if (!response.ok) {
    const problem = (await response.json().catch(() => null)) as { detail?: string; errors?: Record<string, string[]> } | null;
    const firstError = problem?.errors ? Object.values(problem.errors).flat()[0] : undefined;
    throw new ContactSubmitError(submitErrorMessage(response.status, firstError ?? problem?.detail ?? null));
  }
  return (await response.json()) as { enquiryNumber: string };
}
