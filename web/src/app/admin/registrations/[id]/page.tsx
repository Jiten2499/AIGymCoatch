"use client";

import Link from "next/link";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useParams } from "next/navigation";
import { PageState } from "../../../../components/AdminShell";
import { api, ApiError } from "../../../../lib/api";

type Detail = {
  id: string;
  reference: string;
  businessName: string;
  businessType: string;
  businessEmail: string;
  businessPhone: string;
  country: string;
  state: string;
  city: string;
  address: string;
  postalCode: string;
  website: string | null;
  ownerName: string;
  ownerEmail: string;
  ownerPhone: string;
  designation: string;
  planName: string;
  billingPeriod: string;
  price: number | null;
  currency: string | null;
  status: string;
  paymentStatus: string;
  emailVerifiedAt: string | null;
  failureReason: string | null;
  createdTenantId: string | null;
  expiresAt: string;
  history: { action: string; detail: string | null; createdAt: string }[];
};

export default function RegistrationDetailPage() {
  const params = useParams<{ id: string }>();
  const client = useQueryClient();
  const registration = useQuery({
    queryKey: ["tenant-signup", params.id],
    queryFn: () => api<Detail>(`/platform/tenant-signups/${params.id}`),
  });
  const act = useMutation({
    mutationFn: (action: "cancel" | "expire" | "retry-provisioning" | "resend-setup" | "resend-verification" | "reconcile-payment") => api(`/platform/tenant-signups/${params.id}/${action}`, { method: "POST" }),
    onSuccess: async () => {
      await client.invalidateQueries({ queryKey: ["tenant-signup", params.id] });
    },
  });
  const error = registration.error instanceof ApiError ? registration.error.message : act.error instanceof ApiError ? act.error.message : null;
  const row = registration.data;

  return (
    <PageState error={registration.isError ? error : null} loading={registration.isLoading} onRetry={() => void registration.refetch()}>
      <Link className="text-sm font-semibold text-accent" href="/admin/registrations">Registrations</Link>
      {row ? (
        <div className="mt-4 grid gap-6">
          <div>
            <h1 className="text-3xl font-semibold">{row.businessName}</h1>
            <p className="mt-2 text-muted">{row.reference} · {row.status} · {row.paymentStatus}</p>
          </div>
          <section className="grid gap-2 rounded-3xl border border-line bg-surface p-6">
            <h2 className="font-semibold">Business</h2>
            <p>{row.businessType} · {row.businessEmail} · {row.businessPhone}</p>
            <p>{row.address}, {row.city}, {row.state}, {row.country} {row.postalCode}</p>
            {row.website ? <p>{row.website}</p> : null}
          </section>
          <section className="grid gap-2 rounded-3xl border border-line bg-surface p-6">
            <h2 className="font-semibold">Administrator</h2>
            <p>{row.ownerName} · {row.designation}</p>
            <p>{row.ownerEmail} · {row.ownerPhone}</p>
            <p>Email {row.emailVerifiedAt ? `verified ${new Date(row.emailVerifiedAt).toLocaleString()}` : "pending"}</p>
          </section>
          <section className="grid gap-2 rounded-3xl border border-line bg-surface p-6">
            <h2 className="font-semibold">Plan snapshot</h2>
            <p>{row.planName} · {row.billingPeriod}</p>
            <p>{row.price == null ? "No charge recorded" : `${row.price} ${row.currency ?? ""}`}</p>
            {row.failureReason ? <p role="alert">{row.failureReason}</p> : null}
            {row.createdTenantId ? <p>Workspace {row.createdTenantId}</p> : <p>No workspace has been created.</p>}
            {row.paymentStatus === "Pending" && !row.createdTenantId ? <p className="text-muted">Pending means checkout was opened. It changes to Paid only after Growventur confirms the payment with Razorpay. If Razorpay showed a successful payment, use Check payment with Razorpay.</p> : null}
          </section>
          <div className="flex flex-wrap gap-3">
            {row.status === "EmailVerificationPending" ? <Action label="Resend verification" onClick={() => act.mutate("resend-verification")} /> : null}
            <Action label="Cancel" onClick={() => act.mutate("cancel")} />
            <Action label="Expire" onClick={() => act.mutate("expire")} />
            {!row.createdTenantId && (row.status === "AwaitingPayment" || row.status === "ProvisioningFailed") ? <Action label="Check payment with Razorpay" onClick={() => act.mutate("reconcile-payment")} /> : null}
            <Action label="Retry provisioning" onClick={() => act.mutate("retry-provisioning")} />
            <Action label="Resend setup link" onClick={() => act.mutate("resend-setup")} />
          </div>
          {act.error instanceof ApiError ? <p role="alert">{act.error.message}</p> : null}
          <section>
            <h2 className="font-semibold">History</h2>
            <ul className="mt-3 grid gap-2 text-sm">
              {row.history.map((item) => <li key={`${item.action}-${item.createdAt}`}>{new Date(item.createdAt).toLocaleString()} · {item.action}{item.detail ? ` · ${item.detail}` : ""}</li>)}
            </ul>
          </section>
        </div>
      ) : null}
    </PageState>
  );
}

function Action({ label, onClick }: { label: string; onClick: () => void }) {
  return <button className="min-h-11 rounded-full border border-line px-4" onClick={onClick} type="button">{label}</button>;
}
