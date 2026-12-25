"use client";

import Link from "next/link";
import { useId, useRef, useState, type ReactNode } from "react";
import {
  ContactSubmitError,
  countryCodes,
  emptyContactDraft,
  enquiryTypes,
  messageLimits,
  submitContactEnquiry,
  validateContact,
  type ContactDraft,
  type ContactErrors,
} from "../lib/contactEnquiries";

export function ContactForm() {
  const [draft, setDraft] = useState<ContactDraft>(emptyContactDraft);
  const [errors, setErrors] = useState<ContactErrors>({});
  const [pending, setPending] = useState(false);
  const [failure, setFailure] = useState<string | null>(null);
  const [receipt, setReceipt] = useState<string | null>(null);
  const inFlight = useRef(false);
  const formId = useId();

  function update(patch: Partial<ContactDraft>) {
    setDraft((current) => ({ ...current, ...patch }));
    setErrors((current) => {
      const next = { ...current };
      for (const key of Object.keys(patch) as (keyof ContactDraft)[]) delete next[key];
      return next;
    });
  }

  async function submit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (inFlight.current) return;
    const found = validateContact(draft);
    setErrors(found);
    setFailure(null);
    const firstInvalid = Object.keys(found)[0];
    if (firstInvalid) {
      document.getElementById(`${formId}-${firstInvalid}`)?.focus();
      return;
    }
    inFlight.current = true;
    setPending(true);
    try {
      const result = await submitContactEnquiry(draft);
      setReceipt(result.enquiryNumber);
      setDraft(emptyContactDraft);
    } catch (caught) {
      setFailure(caught instanceof ContactSubmitError ? caught.message : "We could not send your enquiry right now. Please try again shortly.");
    } finally {
      inFlight.current = false;
      setPending(false);
    }
  }

  if (receipt) {
    return (
      <div className="grid gap-4" role="status">
        <span aria-hidden className="grid size-12 place-items-center rounded-full bg-accent text-xl font-bold text-background">✓</span>
        <h2 className="text-2xl font-semibold">Thank you. Your enquiry is with our team.</h2>
        <p className="leading-7 text-muted">
          We have received your message and will get back to you as soon as possible. Your reference number is{" "}
          <strong className="text-foreground">{receipt}</strong>.
        </p>
        <button className="min-h-11 justify-self-start rounded-full border border-line px-5 font-semibold" onClick={() => setReceipt(null)} type="button">
          Send another enquiry
        </button>
      </div>
    );
  }

  const field = (name: keyof ContactDraft) => ({
    id: `${formId}-${name}`,
    "aria-invalid": errors[name] ? true : undefined,
    "aria-describedby": errors[name] ? `${formId}-${name}-error` : undefined,
  });

  return (
    <form className="grid gap-5" noValidate onSubmit={submit}>
      <div>
        <h2 className="text-2xl font-semibold">Send us a message</h2>
        <p className="mt-1 text-sm text-muted">Fields marked * are required.</p>
      </div>
      <div className="grid gap-5 sm:grid-cols-2">
        <Field error={errors.fullName} id={`${formId}-fullName`} label="Full name *">
          <input {...field("fullName")} autoComplete="name" className="field" maxLength={120} onChange={(event) => update({ fullName: event.target.value })} value={draft.fullName} />
        </Field>
        <Field error={errors.email} id={`${formId}-email`} label="Business email *">
          <input {...field("email")} autoComplete="email" className="field" inputMode="email" maxLength={320} onChange={(event) => update({ email: event.target.value })} type="email" value={draft.email} />
        </Field>
      </div>
      <Field error={errors.phone} id={`${formId}-phone`} label="Phone number *">
        <div className="grid grid-cols-[minmax(0,7.5rem)_minmax(0,1fr)] gap-2 sm:grid-cols-[minmax(0,11rem)_minmax(0,1fr)]">
          <select aria-label="Country code" autoComplete="tel-country-code" className="field" onChange={(event) => update({ countryCode: event.target.value })} value={draft.countryCode}>
            {countryCodes.map(([code, label]) => <option key={code} value={code}>{label}</option>)}
          </select>
          <input {...field("phone")} autoComplete="tel-national" className="field" inputMode="tel" maxLength={20} onChange={(event) => update({ phone: event.target.value })} placeholder="98765 43210" type="tel" value={draft.phone} />
        </div>
      </Field>
      <div className="grid gap-5 sm:grid-cols-2">
        <Field error={errors.businessName} id={`${formId}-businessName`} label="Gym / business name">
          <input {...field("businessName")} autoComplete="organization" className="field" maxLength={160} onChange={(event) => update({ businessName: event.target.value })} value={draft.businessName} />
        </Field>
        <Field error={errors.enquiryType} id={`${formId}-enquiryType`} label="Enquiry type *">
          <select {...field("enquiryType")} className="field" onChange={(event) => update({ enquiryType: event.target.value })} value={draft.enquiryType}>
            <option value="">Choose an enquiry type</option>
            {enquiryTypes.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
          </select>
        </Field>
      </div>
      <Field error={errors.message} id={`${formId}-message`} label="Message *">
        <textarea {...field("message")} className="field min-h-36 resize-y py-3" maxLength={messageLimits.max} onChange={(event) => update({ message: event.target.value })} rows={6} value={draft.message} />
        <span className="text-right text-xs text-muted">{draft.message.length} / {messageLimits.max}</span>
      </Field>
      <div aria-hidden className="absolute -left-[9999px] h-px w-px overflow-hidden">
        <label htmlFor={`${formId}-website`}>Website</label>
        <input autoComplete="off" id={`${formId}-website`} onChange={(event) => update({ website: event.target.value })} tabIndex={-1} value={draft.website} />
      </div>
      <div className="grid gap-1">
        <label className="flex items-start gap-3 text-sm leading-6" htmlFor={`${formId}-privacyConsent`}>
          <input {...field("privacyConsent")} checked={draft.privacyConsent} className="mt-1 size-4 shrink-0 accent-[var(--accent)]" onChange={(event) => update({ privacyConsent: event.target.checked })} type="checkbox" />
          <span>
            I agree that Growventur may store and use these details to respond to my enquiry, as described in the{" "}
            <Link className="font-semibold text-accent underline-offset-4 hover:underline" href="/growfit/privacy">privacy policy</Link>. *
          </span>
        </label>
        {errors.privacyConsent ? <p className="text-sm text-[#ff9b8f]" id={`${formId}-privacyConsent-error`}>{errors.privacyConsent}</p> : null}
      </div>
      {failure ? <p className="rounded-2xl border border-[#ff9b8f]/40 bg-[#ff9b8f]/10 px-4 py-3 text-sm" role="alert">{failure}</p> : null}
      <button aria-busy={pending} className="min-h-12 rounded-full bg-accent px-6 font-semibold text-background transition-opacity disabled:cursor-not-allowed disabled:opacity-60" disabled={pending} type="submit">
        {pending ? "Sending your enquiry..." : "Send enquiry"}
      </button>
    </form>
  );
}

function Field({ id, label, error, children }: { id: string; label: string; error?: string; children: ReactNode }) {
  return (
    <div className="grid content-start gap-1.5">
      <label className="text-sm font-medium" htmlFor={id}>{label}</label>
      {children}
      {error ? <p className="text-sm text-[#ff9b8f]" id={`${id}-error`}>{error}</p> : null}
    </div>
  );
}
