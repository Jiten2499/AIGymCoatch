"use client";

import Link from "next/link";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useParams } from "next/navigation";
import { useState } from "react";
import { PageState } from "../../../../components/AdminShell";
import { api, ApiError } from "../../../../lib/api";
import { enquiryStatuses, enquiryStatusLabel, enquiryTypeLabel } from "../../../../lib/contactEnquiries";
import { deliveryLabel, notificationLabel, type ContactEnquiryAssignee, type ContactEnquiryDetail } from "../../../../lib/contactEnquiryAdmin";

export default function ContactEnquiryDetailPage() {
  const params = useParams<{ id: string }>();
  const client = useQueryClient();
  const [note, setNote] = useState("");
  const [notice, setNotice] = useState<string | null>(null);
  const detail = useQuery({ queryKey: ["contact-enquiry", params.id], queryFn: () => api<ContactEnquiryDetail>(`/platform/contact-enquiries/${params.id}`) });
  const assignees = useQuery({ queryKey: ["contact-enquiry-assignees"], queryFn: () => api<ContactEnquiryAssignee[]>("/platform/contact-enquiries/assignees") });
  const act = useMutation({
    mutationFn: ({ path, method, body }: { path: string; method: "PUT" | "POST"; body?: unknown; success: string }) =>
      api(`/platform/contact-enquiries/${params.id}/${path}`, { method, body: body === undefined ? undefined : JSON.stringify(body) }),
    onSuccess: async (_, variables) => {
      setNotice(variables.success);
      if (variables.path === "notes") setNote("");
      await client.invalidateQueries({ queryKey: ["contact-enquiry", params.id] });
      await client.invalidateQueries({ queryKey: ["contact-enquiries"] });
    },
    onError: (caught) => setNotice(caught instanceof ApiError ? caught.message : "The change could not be saved."),
  });
  const data = detail.data;
  const enquiry = data?.enquiry;

  return (
    <PageState error={detail.isError ? (detail.error instanceof ApiError ? detail.error.message : "The enquiry could not be loaded.") : null} loading={detail.isLoading} onRetry={() => void detail.refetch()}>
      <Link className="text-sm font-semibold text-accent" href="/admin/contact-enquiries">Contact Enquiries</Link>
      {data && enquiry ? (
        <div className="mt-4 grid gap-6">
          <div className="flex flex-wrap items-start justify-between gap-4">
            <div>
              <p className="text-sm text-muted">{enquiry.enquiryNumber} · submitted {new Date(enquiry.createdAt).toLocaleString()}</p>
              <h1 className="mt-1 text-3xl font-semibold">{enquiry.fullName}</h1>
              <p className="mt-1 text-muted">{enquiryTypeLabel(enquiry.enquiryType)}</p>
            </div>
            <span className="rounded-full border border-line px-4 py-2 text-sm font-semibold">{enquiryStatusLabel(enquiry.status)}</span>
          </div>
          {notice ? <p className="rounded-2xl border border-line bg-surface px-4 py-3 text-sm" role="status">{notice}</p> : null}
          <div className="grid gap-6 xl:grid-cols-[minmax(0,1.4fr)_minmax(0,1fr)]">
            <div className="grid gap-6">
              <section className="rounded-2xl border border-line bg-surface p-5">
                <h2 className="text-lg font-semibold">Submitted details</h2>
                <dl className="mt-4 grid gap-3 text-sm sm:grid-cols-2">
                  <Detail label="Email"><a className="text-accent" href={`mailto:${enquiry.email}`}>{enquiry.email}</a></Detail>
                  <Detail label="Phone"><a className="text-accent" href={`tel:${enquiry.phoneNumber}`}>{enquiry.phoneNumber}</a></Detail>
                  <Detail label="Business">{enquiry.businessName ?? "Not provided"}</Detail>
                  <Detail label="Enquiry type">{enquiryTypeLabel(enquiry.enquiryType)}</Detail>
                  <Detail label="Resolved">{data.resolvedAt ? new Date(data.resolvedAt).toLocaleString() : "Not yet"}</Detail>
                  <Detail label="Last updated">{new Date(data.updatedAt).toLocaleString()}</Detail>
                </dl>
                <h3 className="mt-6 text-sm text-muted">Message</h3>
                <p className="mt-2 rounded-xl border-l-4 border-accent bg-background px-4 py-3 leading-7 break-words whitespace-pre-wrap">{data.message}</p>
              </section>
              <section className="rounded-2xl border border-line bg-surface p-5">
                <h2 className="text-lg font-semibold">Internal notes</h2>
                <p className="mt-1 text-sm text-muted">Visible only to Super Admins. Visitors never see these notes.</p>
                <form className="mt-4 grid gap-3" onSubmit={(event) => { event.preventDefault(); if (note.trim()) act.mutate({ path: "notes", method: "POST", body: { body: note }, success: "Note added." }); }}>
                  <label className="sr-only" htmlFor="enquiry-note">New note</label>
                  <textarea className="field min-h-24 py-3" id="enquiry-note" maxLength={2000} onChange={(event) => setNote(event.target.value)} placeholder="Add an internal note" value={note} />
                  <button className="min-h-11 justify-self-start rounded-full bg-accent px-4 font-semibold text-background disabled:opacity-60" disabled={act.isPending || !note.trim()} type="submit">Add note</button>
                </form>
                <ol className="mt-5 grid gap-3">
                  {data.notes.length === 0 ? <li className="text-sm text-muted">No notes yet.</li> : null}
                  {data.notes.map((item) => (
                    <li className="rounded-xl border border-line p-4" key={item.id}>
                      <p className="text-xs text-muted">{item.authorName} · {new Date(item.createdAt).toLocaleString()}</p>
                      <p className="mt-2 text-sm leading-6 break-words whitespace-pre-wrap">{item.body}</p>
                    </li>
                  ))}
                </ol>
              </section>
            </div>
            <div className="grid content-start gap-6">
              <section className="rounded-2xl border border-line bg-surface p-5">
                <h2 className="text-lg font-semibold">Manage</h2>
                <label className="mt-4 grid gap-1 text-sm">Status
                  <select className="field" disabled={act.isPending} onChange={(event) => act.mutate({ path: "status", method: "PUT", body: { status: event.target.value }, success: `Status changed to ${enquiryStatusLabel(event.target.value)}.` })} value={enquiry.status}>
                    {enquiryStatuses.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
                  </select>
                </label>
                <label className="mt-4 grid gap-1 text-sm">Assigned to
                  <select className="field" disabled={act.isPending || assignees.isLoading} onChange={(event) => act.mutate({ path: "assignee", method: "PUT", body: { adminUserId: event.target.value || null }, success: event.target.value ? "Enquiry assigned." : "Assignment removed." })} value={enquiry.assignedAdminUserId ?? ""}>
                    <option value="">Unassigned</option>
                    {(assignees.data ?? []).map((admin) => <option key={admin.userId} value={admin.userId}>{admin.name || admin.email}</option>)}
                  </select>
                </label>
                <div className="mt-4 flex flex-wrap gap-3">
                  {enquiry.status !== "Resolved" ? <button className="min-h-11 rounded-full bg-accent px-4 font-semibold text-background disabled:opacity-60" disabled={act.isPending} onClick={() => act.mutate({ path: "status", method: "PUT", body: { status: "Resolved" }, success: "Marked as resolved." })} type="button">Mark resolved</button> : null}
                  {enquiry.status !== "Closed" ? <button className="min-h-11 rounded-full border border-line px-4 disabled:opacity-60" disabled={act.isPending} onClick={() => act.mutate({ path: "status", method: "PUT", body: { status: "Closed" }, success: "Enquiry closed." })} type="button">Close</button> : null}
                </div>
              </section>
              <section className="rounded-2xl border border-line bg-surface p-5">
                <div className="flex flex-wrap items-center justify-between gap-3">
                  <h2 className="text-lg font-semibold">Email notifications</h2>
                  <button className="min-h-11 rounded-full border border-line px-4 text-sm disabled:opacity-60" disabled={act.isPending} onClick={() => act.mutate({ path: "resend-notification", method: "POST", success: "Notification queued again." })} type="button">Resend notification</button>
                </div>
                <p className="mt-2 text-sm">Team notification: <strong>{notificationLabel(enquiry.emailNotificationStatus)}</strong>{enquiry.emailSentAt ? ` · sent ${new Date(enquiry.emailSentAt).toLocaleString()}` : ""}</p>
                <ol className="mt-4 grid gap-3">
                  {data.deliveries.length === 0 ? <li className="text-sm text-muted">No emails were queued for this enquiry.</li> : null}
                  {data.deliveries.map((item) => (
                    <li className="rounded-xl border border-line p-4 text-sm" key={item.id}>
                      <p className="font-semibold">{deliveryLabel(item.templateKey)} · {item.status}</p>
                      <p className="mt-1 break-all text-muted">{item.recipient}</p>
                      <p className="mt-1 text-xs text-muted">Queued {new Date(item.queuedAt).toLocaleString()}{item.sentAt ? ` · sent ${new Date(item.sentAt).toLocaleString()}` : ""} · attempts {item.attemptCount}</p>
                      {item.failureReason ? <p className="mt-1 text-xs text-[#ff9b8f]">{item.failureReason}</p> : null}
                    </li>
                  ))}
                </ol>
              </section>
            </div>
          </div>
        </div>
      ) : null}
    </PageState>
  );
}

function Detail({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div>
      <dt className="text-muted">{label}</dt>
      <dd className="mt-1 break-words">{children}</dd>
    </div>
  );
}
