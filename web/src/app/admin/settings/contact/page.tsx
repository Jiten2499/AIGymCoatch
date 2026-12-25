"use client";

import Link from "next/link";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { PageState } from "../../../../components/AdminShell";
import { api, ApiError } from "../../../../lib/api";

type Settings = {
  notificationsEnabled: boolean;
  recipientEmail: string | null;
  ccRecipients: string[];
  subjectPrefix: string;
  acknowledgementEnabled: boolean;
  acknowledgementSubject: string;
  acknowledgementBody: string;
  emailDeliveryConfigured: boolean;
  updatedAt: string | null;
};

type Draft = Omit<Settings, "ccRecipients" | "recipientEmail" | "emailDeliveryConfigured" | "updatedAt"> & { recipientEmail: string; cc: string };

const emailPattern = /^[^@\s<>]+@[^@\s<>]+\.[^@\s<>]{2,}$/;

function splitRecipients(value: string) {
  return value.split(/[,;\n]/).map((item) => item.trim()).filter(Boolean);
}

export default function ContactSettingsPage() {
  const client = useQueryClient();
  const settings = useQuery({ queryKey: ["contact-enquiry-settings"], queryFn: () => api<Settings>("/platform/contact-enquiry-settings") });
  const [draft, setDraft] = useState<Draft | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const loaded = settings.data;
  const current: Draft | null = draft ?? (loaded ? { ...loaded, recipientEmail: loaded.recipientEmail ?? "", cc: loaded.ccRecipients.join(", ") } : null);

  const save = useMutation({
    mutationFn: (value: Draft) => api<Settings>("/platform/contact-enquiry-settings", {
      method: "PUT",
      body: JSON.stringify({ ...value, recipientEmail: value.recipientEmail.trim() || null, ccRecipients: splitRecipients(value.cc) }),
    }),
    onSuccess: async () => {
      setDraft(null);
      setError(null);
      setNotice("Contact and enquiry settings saved. New enquiries use them immediately.");
      await client.invalidateQueries({ queryKey: ["contact-enquiry-settings"] });
    },
    onError: (caught) => { setNotice(null); setError(caught instanceof ApiError ? caught.message : "The settings could not be saved."); },
  });
  const test = useMutation({
    mutationFn: () => api<{ recipients: string[] }>("/platform/contact-enquiry-settings/test-email", { method: "POST" }),
    onSuccess: (result) => { setError(null); setNotice(`Test email queued for ${result.recipients.join(", ")}. Check Email & Delivery for the delivery status.`); },
    onError: (caught) => { setNotice(null); setError(caught instanceof ApiError ? caught.message : "The test email could not be queued."); },
  });

  function update(patch: Partial<Draft>) {
    if (!current) return;
    setDraft({ ...current, ...patch });
    setNotice(null);
  }

  function submit(event: React.FormEvent) {
    event.preventDefault();
    if (!current) return;
    const recipient = current.recipientEmail.trim();
    if (current.notificationsEnabled && !recipient) return setError("Enter a primary recipient email to turn on notifications.");
    if (recipient && !emailPattern.test(recipient)) return setError("Enter a valid primary recipient email.");
    const invalidCc = splitRecipients(current.cc).find((item) => !emailPattern.test(item));
    if (invalidCc) return setError(`${invalidCc} is not a valid CC email address.`);
    if (splitRecipients(current.cc).length > 10) return setError("Add at most 10 CC recipients.");
    setError(null);
    save.mutate(current);
  }

  return (
    <section>
      <p className="text-sm text-muted">Settings &gt; Contact &amp; Enquiries</p>
      <h1 className="mt-2 text-3xl font-semibold">Contact &amp; Enquiries</h1>
      <p className="mt-2 max-w-3xl text-sm text-muted">
        Choose who is told about new Contact Us enquiries. Emails use the SMTP provider from <Link className="text-accent" href="/admin/email">Email &amp; Delivery</Link>. Enquiries are always saved, even when notifications are off.
      </p>
      <PageState error={settings.error instanceof ApiError ? settings.error.message : null} loading={settings.isLoading} onRetry={() => void settings.refetch()}>
        {current ? (
          <form className="mt-6 grid max-w-3xl gap-6" onSubmit={submit}>
            {loaded && !loaded.emailDeliveryConfigured ? <p className="rounded-2xl border border-[#ff9b8f]/40 bg-[#ff9b8f]/10 px-4 py-3 text-sm" role="alert">Email delivery is not configured or is disabled. Enquiries will be saved, but no emails will be sent until Email &amp; Delivery is set up.</p> : null}
            <fieldset className="grid gap-4 rounded-2xl border border-line bg-surface p-5">
              <legend className="px-1 font-semibold">Team notifications</legend>
              <label className="flex items-center gap-3 text-sm"><input checked={current.notificationsEnabled} className="size-4" onChange={(event) => update({ notificationsEnabled: event.target.checked })} type="checkbox" />Email the team when a new enquiry arrives</label>
              <label className="grid gap-1 text-sm">Primary recipient email
                <input className="field" onChange={(event) => update({ recipientEmail: event.target.value })} placeholder="sales@yourcompany.com" type="email" value={current.recipientEmail} />
              </label>
              <label className="grid gap-1 text-sm">CC recipients (optional)
                <textarea className="field min-h-20 py-2" onChange={(event) => update({ cc: event.target.value })} placeholder="Separate addresses with commas" value={current.cc} />
                <span className="text-xs text-muted">Each CC address receives its own copy. Up to 10 addresses.</span>
              </label>
              <label className="grid gap-1 text-sm">Email subject prefix
                <input className="field" maxLength={80} onChange={(event) => update({ subjectPrefix: event.target.value })} value={current.subjectPrefix} />
              </label>
            </fieldset>
            <fieldset className="grid gap-4 rounded-2xl border border-line bg-surface p-5">
              <legend className="px-1 font-semibold">Visitor acknowledgement</legend>
              <label className="flex items-center gap-3 text-sm"><input checked={current.acknowledgementEnabled} className="size-4" onChange={(event) => update({ acknowledgementEnabled: event.target.checked })} type="checkbox" />Send an automatic acknowledgement to the visitor</label>
              <label className="grid gap-1 text-sm">Acknowledgement subject
                <input className="field" maxLength={200} onChange={(event) => update({ acknowledgementSubject: event.target.value })} value={current.acknowledgementSubject} />
              </label>
              <label className="grid gap-1 text-sm">Acknowledgement message
                <textarea className="field min-h-40 py-3" maxLength={4000} onChange={(event) => update({ acknowledgementBody: event.target.value })} value={current.acknowledgementBody} />
                <span className="text-xs text-muted">Plain text. Use {"{name}"} for the visitor&apos;s name and {"{enquiryNumber}"} for the reference number. The internal recipient address is never included.</span>
              </label>
            </fieldset>
            {loaded?.updatedAt ? <p className="text-sm text-muted">Last saved {new Date(loaded.updatedAt).toLocaleString()}</p> : null}
            {error ? <p role="alert">{error}</p> : null}
            {notice ? <p role="status">{notice}</p> : null}
            <div className="flex flex-wrap gap-3">
              <button className="min-h-11 rounded-full bg-accent px-5 font-semibold text-background disabled:opacity-60" disabled={save.isPending} type="submit">{save.isPending ? "Saving..." : "Save settings"}</button>
              <button className="min-h-11 rounded-full border border-line px-5 disabled:opacity-60" disabled={test.isPending || draft !== null} onClick={() => test.mutate()} title={draft !== null ? "Save your changes before sending a test" : undefined} type="button">{test.isPending ? "Queuing..." : "Send test email"}</button>
            </div>
          </form>
        ) : null}
      </PageState>
    </section>
  );
}
