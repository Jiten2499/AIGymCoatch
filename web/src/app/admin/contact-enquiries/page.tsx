"use client";

import Link from "next/link";
import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { PageState } from "../../../components/AdminShell";
import { DataTable } from "../../../components/DataTable";
import { api, ApiError, apiBlob } from "../../../lib/api";
import { enquiryStatuses, enquiryStatusLabel, enquiryTypeLabel, enquiryTypes } from "../../../lib/contactEnquiries";
import { emptyFilters, filterQuery, notificationLabel, type ContactEnquiryFilters, type ContactEnquiryList } from "../../../lib/contactEnquiryAdmin";

export default function ContactEnquiriesPage() {
  const [filters, setFilters] = useState<ContactEnquiryFilters>(emptyFilters);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(20);
  const [exportError, setExportError] = useState<string | null>(null);
  const [exporting, setExporting] = useState(false);
  const list = useQuery({
    queryKey: ["contact-enquiries", filters, page, pageSize],
    queryFn: () => api<ContactEnquiryList>(`/platform/contact-enquiries?${filterQuery(filters, page, pageSize)}`),
    placeholderData: (previous) => previous,
  });
  const summary = list.data?.summary;

  function update(patch: Partial<ContactEnquiryFilters>) {
    setFilters((current) => ({ ...current, ...patch }));
    setPage(1);
  }

  async function exportCsv() {
    setExportError(null);
    setExporting(true);
    try {
      const blob = await apiBlob(`/platform/contact-enquiries/export?${filterQuery(filters)}`, "text/csv");
      if (!blob) throw new Error("empty");
      const url = URL.createObjectURL(blob);
      const link = document.createElement("a");
      link.href = url;
      link.download = "contact-enquiries.csv";
      link.click();
      URL.revokeObjectURL(url);
    } catch {
      setExportError("The CSV export could not be downloaded.");
    } finally {
      setExporting(false);
    }
  }

  const cards = [
    ["Total enquiries", summary?.total],
    ["New", summary?.new],
    ["In Progress", summary?.inProgress],
    ["Resolved", summary?.resolved],
  ] as const;

  return (
    <PageState error={list.isError ? (list.error instanceof ApiError ? list.error.message : "Enquiries could not be loaded.") : null} loading={list.isLoading} onRetry={() => void list.refetch()}>
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-3xl font-semibold">Contact Enquiries</h1>
          <p className="mt-2 max-w-2xl text-muted">Messages sent from the public Contact Us page. Only Super Admins can see these records.</p>
        </div>
        <div className="flex flex-wrap gap-3">
          <Link className="inline-flex min-h-11 items-center rounded-full border border-line px-4" href="/admin/settings/contact">Notification settings</Link>
          <button className="min-h-11 rounded-full bg-accent px-4 font-semibold text-background disabled:opacity-60" disabled={exporting} onClick={() => void exportCsv()} type="button">{exporting ? "Exporting..." : "Export CSV"}</button>
        </div>
      </div>
      {exportError ? <p className="mt-3" role="alert">{exportError}</p> : null}
      <div className="mt-6 grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        {cards.map(([label, value]) => (
          <div className="rounded-2xl border border-line bg-surface p-5" key={label}>
            <p className="text-sm text-muted">{label}</p>
            <p className="mt-2 text-3xl font-semibold">{value ?? 0}</p>
          </div>
        ))}
      </div>
      <div className="mt-6 flex flex-wrap items-end gap-3">
        <label className="grid gap-1 text-sm">Search
          <input className="field min-w-64" onChange={(event) => update({ search: event.target.value })} placeholder="Name, email, business, or number" value={filters.search} />
        </label>
        <label className="grid gap-1 text-sm">Status
          <select className="field" onChange={(event) => update({ status: event.target.value })} value={filters.status}>
            <option value="">All statuses</option>
            {enquiryStatuses.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
          </select>
        </label>
        <label className="grid gap-1 text-sm">Enquiry type
          <select className="field" onChange={(event) => update({ enquiryType: event.target.value })} value={filters.enquiryType}>
            <option value="">All types</option>
            {enquiryTypes.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
          </select>
        </label>
        <label className="grid gap-1 text-sm">From
          <input className="field" onChange={(event) => update({ from: event.target.value })} type="date" value={filters.from} />
        </label>
        <label className="grid gap-1 text-sm">To
          <input className="field" min={filters.from || undefined} onChange={(event) => update({ to: event.target.value })} type="date" value={filters.to} />
        </label>
        <label className="grid gap-1 text-sm">Sort
          <select className="field" onChange={(event) => update({ sort: event.target.value as ContactEnquiryFilters["sort"] })} value={filters.sort}>
            <option value="newest">Newest first</option>
            <option value="oldest">Oldest first</option>
          </select>
        </label>
      </div>
      <div className="mt-6">
        <DataTable
          columns={[
            { header: "Number", value: (row) => row.enquiryNumber, cell: (row) => <Link className="font-semibold text-accent" href={`/admin/contact-enquiries/${row.id}`}>{row.enquiryNumber}</Link> },
            { header: "Name", value: (row) => row.fullName, cell: (row) => row.fullName },
            { header: "Email", value: (row) => row.email, cell: (row) => row.email },
            { header: "Business", value: (row) => row.businessName ?? "", cell: (row) => row.businessName ?? "—" },
            { header: "Type", value: (row) => row.enquiryType, cell: (row) => enquiryTypeLabel(row.enquiryType) },
            { header: "Submitted", value: (row) => row.createdAt, cell: (row) => new Date(row.createdAt).toLocaleString() },
            { header: "Status", value: (row) => row.status, cell: (row) => enquiryStatusLabel(row.status) },
            { header: "Email delivery", value: (row) => row.emailNotificationStatus, cell: (row) => notificationLabel(row.emailNotificationStatus) },
          ]}
          empty="No enquiries match these filters."
          paging={{ page, pageSize, totalCount: list.data?.totalCount ?? 0, onPageChange: setPage, onPageSizeChange: (size) => { setPageSize(Math.min(size, 100)); setPage(1); } }}
          rowKey={(row) => row.id}
          rows={list.data?.items ?? []}
          sorting={{ header: "Submitted", direction: filters.sort === "oldest" ? "asc" : "desc", sortable: ["Submitted"], onSort: () => update({ sort: filters.sort === "oldest" ? "newest" : "oldest" }) }}
        />
      </div>
    </PageState>
  );
}
