"use client";

import { useQuery } from "@tanstack/react-query";
import { api } from "../../../lib/api";

type Row = { id: string; planName: string; billingPeriod: string; status: string; price: number; currency: string; nextBillingAt: string | null; lastPaymentStatus: string | null };

export default function BusinessBillingPage() {
  const rows = useQuery({ queryKey: ["my-saas-billing"], queryFn: () => api<Row[]>("/business/billing") });
  return (
    <section>
      <h1 className="text-3xl font-semibold">Billing</h1>
      <p className="mt-2 text-sm text-muted">Your Growventur subscription. This does not include payments your members make to the gym.</p>
      {rows.isError ? <p className="mt-4" role="alert">Billing details could not be loaded.</p> : null}
      {(rows.data ?? []).map((row) => (
        <article key={row.id} className="mt-4 rounded-2xl border border-line bg-surface p-4">
          <h2 className="text-lg font-semibold">{row.planName}</h2>
          <p className="text-muted">{row.billingPeriod} · {row.currency} {row.price}</p>
          <p className="mt-2">Status: {row.status}</p>
          <p className="text-muted">{row.nextBillingAt ? `Next billing: ${new Date(row.nextBillingAt).toLocaleDateString()}` : "One-time payment. Nothing is charged automatically."}</p>
          <p className="text-muted">Last payment: {row.lastPaymentStatus ?? "None yet"}</p>
        </article>
      ))}
      {rows.data?.length === 0 ? <p className="mt-4 text-muted">No Growventur subscription is linked to this workspace yet.</p> : null}
    </section>
  );
}
