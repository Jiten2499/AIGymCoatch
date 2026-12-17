"use client";

import Link from "next/link";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { PageState } from "../../../components/AdminShell";
import { ConfirmDialog } from "../../../components/ConfirmDialog";
import { DataTable } from "../../../components/DataTable";
import { api, ApiError } from "../../../lib/api";
import type { Page, PersonalSubscription, TenantLicense } from "../../../lib/types";

type SubscriptionTab = "business" | "personal";

export default function LicensesPage() {
  const client = useQueryClient();
  const [tab, setTab] = useState<SubscriptionTab>("business");
  const [revoke, setRevoke] = useState<TenantLicense | null>(null);
  const licenses = useQuery({
    queryKey: ["licenses"],
    queryFn: () => api<Page<TenantLicense>>("/platform/licenses?page=1&pageSize=100"),
    enabled: tab === "business",
  });
  const personal = useQuery({
    queryKey: ["personal-subscriptions"],
    queryFn: () => api<Page<PersonalSubscription>>("/platform/licenses/personal?page=1&pageSize=100"),
    enabled: tab === "personal",
  });
  const revokeLicense = useMutation({
    mutationFn: (id: string) => api(`/platform/licenses/${id}/revoke`, { method: "POST" }),
    onSuccess: async () => {
      setRevoke(null);
      await client.invalidateQueries({ queryKey: ["licenses"] });
    },
  });
  const active = tab === "business" ? licenses : personal;
  const error = active.error instanceof ApiError ? active.error.message : revokeLicense.error instanceof ApiError ? revokeLicense.error.message : null;

  return (
    <PageState error={active.isError ? error : null} loading={active.isLoading} onRetry={() => void active.refetch()}>
      <h1 className="text-3xl font-semibold">Subscriptions</h1>
      <p className="mt-2 max-w-3xl text-muted">Business lists workspace plans. Personal lists member GrowFit plans, including the amount paid when a purchase is recorded.</p>
      <div className="mt-4 flex gap-2" role="tablist" aria-label="Subscription audience">
        <TabButton active={tab === "business"} label="Business" onClick={() => setTab("business")} />
        <TabButton active={tab === "personal"} label="Personal" onClick={() => setTab("personal")} />
      </div>
      {error && !active.isError ? <p className="mt-4" role="alert">{error}</p> : null}
      {tab === "business" ? (
        <div className="mt-6">
          <DataTable
            columns={[
              { header: "Workspace", value: (row) => row.tenantName, cell: (row) => <Link href={`/admin/licenses/${row.licenseId}`}>{row.tenantName}</Link> },
              { header: "Plan", cell: (row) => row.planCode },
              { header: "Status", cell: (row) => row.usable ? "Usable" : row.status },
              { header: "Expires", cell: (row) => row.expiresAt ? new Date(row.expiresAt).toLocaleDateString() : "None" },
              { header: "Seats", cell: (row) => `${row.assigned} assigned · ${row.available} available` },
              { header: "Revoke", cell: (row) => <button className="min-h-11" onClick={() => setRevoke(row)} type="button">Revoke</button> },
            ]}
            empty="No business subscriptions were returned."
            rowKey={(row) => row.licenseId}
            rows={licenses.data?.items ?? []}
          />
        </div>
      ) : (
        <div className="mt-6">
          <DataTable
            columns={[
              { header: "Member", value: (row) => `${row.firstName} ${row.lastName}`, cell: (row) => `${row.firstName} ${row.lastName}`.trim() || row.email },
              { header: "Email", cell: (row) => row.email },
              { header: "Plan", value: (row) => row.planName, cell: (row) => row.planName || row.planCode },
              { header: "Type", cell: (row) => row.purchaseType },
              { header: "Paid", value: (row) => row.paidAmount, cell: (row) => paidLabel(row) },
              { header: "Purchased", value: (row) => row.purchasedAt, cell: (row) => row.purchasedAt ? new Date(row.purchasedAt).toLocaleDateString() : "—" },
              { header: "Expires", value: (row) => row.expiresAt, cell: (row) => row.expiresAt ? new Date(row.expiresAt).toLocaleDateString() : "None" },
              { header: "Status", cell: (row) => row.usable ? "Usable" : row.status },
              { header: "Payment", cell: (row) => row.paymentState ?? "Not purchased" },
              { header: "Order", cell: (row) => row.orderId ?? "—" },
              { header: "Auto-renew", cell: (row) => row.autoRenewEnabled == null ? "—" : row.autoRenewEnabled ? "Yes" : "No" },
            ]}
            empty="No personal subscriptions were returned."
            rowKey={(row) => row.subscriptionId}
            rows={personal.data?.items ?? []}
          />
        </div>
      )}
      {revoke ? <ConfirmDialog body={`Cancel the ${revoke.planCode} subscription for ${revoke.tenantName}?`} confirmLabel="Cancel subscription" onCancel={() => setRevoke(null)} onConfirm={() => revokeLicense.mutate(revoke.licenseId)} pending={revokeLicense.isPending} title="Cancel subscription" /> : null}
    </PageState>
  );
}

function TabButton({ active, label, onClick }: { active: boolean; label: string; onClick: () => void }) {
  return (
    <button aria-selected={active} className={active ? "min-h-11 rounded-full bg-accent px-4 font-semibold text-background" : "min-h-11 rounded-full border border-line px-4"} onClick={onClick} role="tab" type="button">
      {label}
    </button>
  );
}

function paidLabel(row: PersonalSubscription) {
  if (row.paidAmount == null) {
    return "—";
  }
  const amount = row.currency ? formatAmount(row.paidAmount, row.currency) : String(row.paidAmount);
  return row.isTestPurchase ? `${amount} · test` : amount;
}

function formatAmount(amount: number, currency: string) {
  try {
    return new Intl.NumberFormat(undefined, { style: "currency", currency }).format(amount);
  } catch {
    return `${amount} ${currency}`;
  }
}
