"use client";

import { useQuery } from "@tanstack/react-query";
import { PageState } from "../../../components/AdminShell";
import { api } from "../../../lib/api";

type Row = { id: string; businessName: string; planName: string; billingPeriod: string; status: string; environment: string; price: number; currency: string; createdAt: string; nextBillingAt: string | null; lastPaymentStatus: string | null };

export default function SaasBillingPage() {
  const rows = useQuery({ queryKey: ["saas-subscriptions"], queryFn: () => api<Row[]>("/platform/saas-subscriptions") });
  return (
    <section>
      <p className="text-sm text-muted">SaaS billing &gt; Subscriptions</p>
      <h1 className="mt-2 text-3xl font-semibold">Growventur subscriptions</h1>
      <p className="mt-2 max-w-3xl text-sm text-muted">These are Growventur plan subscriptions. Gym member payments are not listed here.</p>
      <PageState error={rows.error instanceof Error ? rows.error.message : null} loading={rows.isLoading} onRetry={() => void rows.refetch()}>
        <div className="mt-6 overflow-x-auto">
          <table className="w-full text-sm">
            <thead><tr className="text-left text-muted"><th className="py-2">Business</th><th>Plan</th><th>Period</th><th>Status</th><th>Environment</th><th>Price</th><th>Next bill</th><th>Last payment</th></tr></thead>
            <tbody>
              {(rows.data ?? []).map((row) => (
                <tr key={row.id} className="border-t border-line">
                  <td className="py-2">{row.businessName}</td>
                  <td>{row.planName}</td>
                  <td>{row.billingPeriod}</td>
                  <td>{row.status}</td>
                  <td>{row.environment}</td>
                  <td>{row.currency} {row.price}</td>
                  <td>{row.nextBillingAt ? new Date(row.nextBillingAt).toLocaleDateString() : "—"}</td>
                  <td>{row.lastPaymentStatus ?? "—"}</td>
                </tr>
              ))}
            </tbody>
          </table>
          {rows.data?.length === 0 ? <p className="mt-4 text-muted">No SaaS subscriptions yet.</p> : null}
        </div>
      </PageState>
    </section>
  );
}
