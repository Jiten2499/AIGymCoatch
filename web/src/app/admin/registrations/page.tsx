"use client";

import Link from "next/link";
import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { PageState } from "../../../components/AdminShell";
import { DataTable } from "../../../components/DataTable";
import { api, ApiError } from "../../../lib/api";
import type { Page } from "../../../lib/types";

type Registration = {
  id: string;
  businessName: string;
  ownerName: string;
  email: string;
  planName: string;
  billingPeriod: string;
  status: string;
  emailStatus: string;
  paymentStatus: string;
  createdAt: string;
};

const filters = ["", "EmailVerificationPending", "EmailVerified", "AwaitingPayment", "Provisioning", "Completed", "Expired", "Cancelled", "ProvisioningFailed"];

export default function RegistrationsPage() {
  const [status, setStatus] = useState("");
  const [term, setTerm] = useState("");
  const registrations = useQuery({
    queryKey: ["tenant-signups", status, term],
    queryFn: () => api<Page<Registration>>(`/platform/tenant-signups?page=1&pageSize=50&status=${encodeURIComponent(status)}&term=${encodeURIComponent(term)}`),
  });
  const error = registrations.error instanceof ApiError ? registrations.error.message : null;

  return (
    <PageState error={registrations.isError ? error : null} loading={registrations.isLoading} onRetry={() => void registrations.refetch()}>
      <h1 className="text-3xl font-semibold">Registrations</h1>
      <p className="mt-2 max-w-2xl text-muted">Self-service business signups. Manual tenant creation stays on the Tenants page.</p>
      <div className="mt-4 flex flex-wrap gap-3">
        <label className="grid gap-1 text-sm">Status
          <select className="field" value={status} onChange={(event) => setStatus(event.target.value)}>
            <option value="">All registrations</option>
            {filters.filter(Boolean).map((item) => <option key={item} value={item}>{item}</option>)}
          </select>
        </label>
        <label className="grid gap-1 text-sm">Search
          <input className="field" value={term} onChange={(event) => setTerm(event.target.value)} placeholder="Business, owner, or email" />
        </label>
      </div>
      <div className="mt-6">
        <DataTable
          columns={[
            { header: "Business", value: (row) => row.businessName, cell: (row) => <Link href={`/admin/registrations/${row.id}`}>{row.businessName}</Link> },
            { header: "Owner", value: (row) => row.ownerName, cell: (row) => row.ownerName },
            { header: "Email", value: (row) => row.email, cell: (row) => row.email },
            { header: "Selected Plan", value: (row) => row.planName, cell: (row) => row.planName },
            { header: "Billing Period", value: (row) => row.billingPeriod, cell: (row) => row.billingPeriod },
            { header: "Signup Status", value: (row) => row.status, cell: (row) => row.status },
            { header: "Email Status", value: (row) => row.emailStatus, cell: (row) => row.emailStatus },
            { header: "Payment Status", value: (row) => row.paymentStatus, cell: (row) => row.paymentStatus },
            { header: "Created", value: (row) => row.createdAt, cell: (row) => new Date(row.createdAt).toLocaleString() },
          ]}
          empty="No self-service registrations."
          rowKey={(row) => row.id}
          rows={registrations.data?.items ?? []}
        />
      </div>
    </PageState>
  );
}
