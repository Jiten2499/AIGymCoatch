"use client";

import Link from "next/link";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useMemo, useState } from "react";
import { PageState } from "../../../components/AdminShell";
import { ConfirmDialog } from "../../../components/ConfirmDialog";
import { DataTable } from "../../../components/DataTable";
import { api, ApiError } from "../../../lib/api";
import type { FeatureRow, Plan, PlanDetail } from "../../../lib/types";
import { PlanForm, type PlanFormValues } from "./PlanForm";
import { PlanUsageDialog } from "./PlanUsageDialog";

const filters = ["All", "Personal", "Business", "Active", "Inactive", "Retired"] as const;

export default function PlansPage() {
  const client = useQueryClient();
  const plans = useQuery({ queryKey: ["plans"], queryFn: () => api<Plan[]>("/platform/plans") });
  const features = useQuery({ queryKey: ["features"], queryFn: () => api<FeatureRow[]>("/platform/features") });
  const [filter, setFilter] = useState<(typeof filters)[number]>("All");
  const [search, setSearch] = useState("");
  const [page, setPage] = useState(0);
  const [editing, setEditing] = useState<Plan | null | undefined>(undefined);
  const [preview, setPreview] = useState<Plan | null>(null);
  const [confirm, setConfirm] = useState<{ plan: Plan; action: "deactivate" | "retire" | "delete" } | null>(null);
  const [usage, setUsage] = useState<{ plan: Plan; reason?: string } | null>(null);
  const rows = useMemo(() => filterPlans(plans.data ?? [], filter, search), [filter, plans.data, search]);
  const visible = rows.slice(page * 8, page * 8 + 8);
  const create = useMutation({
    mutationFn: async (values: PlanFormValues) => savePlan(null, values),
    onSuccess: async (plan) => {
      setEditing(undefined);
      await client.invalidateQueries({ queryKey: ["plans"] });
      setPreview(plan);
    },
  });
  const update = useMutation({
    mutationFn: async (values: PlanFormValues) => savePlan(editing ?? null, values),
    onSuccess: async () => {
      setEditing(undefined);
      await client.invalidateQueries({ queryKey: ["plans"] });
    },
  });
  const change = useMutation({
    mutationFn: ({ id, action }: { id: string; action: "activate" | "deactivate" | "retire" | "delete" }) =>
      action === "delete" ? api(`/platform/plans/${id}`, { method: "DELETE" }) : api(`/platform/plans/${id}/${action}`, { method: "POST" }),
    onSuccess: async () => {
      setConfirm(null);
      await client.invalidateQueries({ queryKey: ["plans"] });
    },
    onError: (failure, variables) => {
      setConfirm(null);
      const plan = plans.data?.find((item) => item.id === variables.id);
      if (variables.action === "delete" && plan && failure instanceof ApiError && failure.status === 400) {
        setUsage({ plan, reason: failure.message });
      }
    },
  });
  const counts = summarize(plans.data ?? []);
  const error = plans.error ?? features.error ?? create.error ?? update.error ?? (usage ? null : change.error);

  return (
    <PageState error={plans.error instanceof ApiError ? plans.error.message : null} loading={plans.isLoading} onRetry={() => void plans.refetch()}>
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-3xl font-semibold">Plans</h1>
          <p className="mt-2 max-w-2xl text-muted">Manage Personal and Business licensing plans, features and availability.</p>
        </div>
        <button className="min-h-11 rounded-full bg-accent px-4 font-semibold text-background" onClick={() => setEditing(null)} type="button">Create Plan</button>
      </div>
      <div className="mt-6 grid gap-3 sm:grid-cols-2 xl:grid-cols-5">
        <Summary label="Total plans" value={counts.total} />
        <Summary label="Active plans" value={counts.active} />
        <Summary label="Personal plans" value={counts.personal} />
        <Summary label="Business plans" value={counts.business} />
        <Summary label="Retired plans" value={counts.retired} />
      </div>
      <div className="mt-6 flex flex-wrap items-center gap-2">
        {filters.map((item) => (
          <button className={`min-h-11 rounded-full px-4 ${filter === item ? "bg-accent text-background" : "border border-line"}`} key={item} onClick={() => { setFilter(item); setPage(0); }} type="button">{item}</button>
        ))}
        <input aria-label="Search plans" className="field min-w-56" onChange={(event) => { setSearch(event.target.value); setPage(0); }} placeholder="Name, code, or description" value={search} />
      </div>
      {error instanceof ApiError && !plans.isError ? <p className="mt-4" role="alert">{error.message}</p> : null}
      <div className="mt-6">
        <DataTable
          columns={[
            { header: "Plan code", cell: (row) => row.code },
            { header: "Plan name", cell: (row) => row.name },
            { header: "Audience", cell: (row) => row.appliesTo },
            { header: "Status", cell: (row) => <Badge value={row.status} /> },
            { header: "GrowFit visibility", cell: (row) => growFitVisibility(row) },
            { header: "Base seats", cell: (row) => row.appliesTo === "Personal" ? "—" : String(row.baseCapacity) },
            { header: "Assigned features", cell: (row) => String(row.enabledFeatures ?? 0) },
            { header: "Actions", cell: (row) => (
              <details>
                <summary className="min-h-11 cursor-pointer">Actions</summary>
                <div className="grid gap-2 py-2">
                  <Link href={`/admin/plans/${row.id}`}>View details</Link>
                  {row.status !== "Retired" ? <button className="text-left" onClick={() => void openEditor(row, setEditing)} type="button">Edit</button> : null}
                  <Link href={`/admin/plans/${row.id}`}>Manage features</Link>
                  <button className="text-left" onClick={() => setUsage({ plan: row })} type="button">View usage</button>
                  {row.appliesTo === "Personal" && row.showInGrowFit && row.status === "Active" ? <button className="text-left" onClick={() => setPreview(row)} type="button">Preview in GrowFit</button> : null}
                  {row.status !== "Retired" && row.status !== "Active" ? <button className="text-left" onClick={() => change.mutate({ id: row.id, action: "activate" })} type="button">Activate</button> : null}
                  {row.status === "Active" ? <button className="text-left" onClick={() => setConfirm({ plan: row, action: "deactivate" })} type="button">Deactivate</button> : null}
                  {row.status !== "Retired" ? <button className="text-left" onClick={() => setConfirm({ plan: row, action: "retire" })} type="button">Retire</button> : null}
                  {row.status === "Inactive" || row.status === "Draft" || row.status === "Retired" ? <button className="text-left text-red-400" onClick={() => setConfirm({ plan: row, action: "delete" })} type="button">Delete</button> : null}
                </div>
              </details>
            ) },
          ]}
          empty="No plans match these filters."
          rowKey={(row) => row.id}
          rows={visible}
        />
      </div>
      <div className="mt-4 flex items-center justify-between">
        <p className="text-muted">{rows.length} plans</p>
        <div className="flex gap-2">
          <button className="min-h-11" disabled={page === 0} onClick={() => setPage((value) => value - 1)} type="button">Previous</button>
          <button className="min-h-11" disabled={(page + 1) * 8 >= rows.length} onClick={() => setPage((value) => value + 1)} type="button">Next</button>
        </div>
      </div>
      {editing !== undefined ? (
        <PlanForm
          error={formError(editing ? update.error : create.error)}
          features={features.data ?? []}
          initial={editing}
          onCancel={() => setEditing(undefined)}
          onSubmit={(values) => (editing ? update.mutate(values) : create.mutate(values))}
          pending={create.isPending || update.isPending}
        />
      ) : null}
      {preview ? (
        <ConfirmDialog
          body={`${preview.displayName || preview.name}. ${preview.shortDescription || preview.description || "No description."} ${preview.purchaseType ?? "Free"}${preview.price != null && preview.currency ? ` · ${preview.currency} ${preview.price}` : ""}. ${preview.highlightRecommended ? "Most popular." : ""}`}
          confirmLabel="Close"
          onCancel={() => setPreview(null)}
          onConfirm={() => setPreview(null)}
          title="GrowFit preview"
        />
      ) : null}
      {usage ? (
        <PlanUsageDialog
          onClose={() => { setUsage(null); change.reset(); }}
          onRetire={() => { setConfirm({ plan: usage.plan, action: "retire" }); setUsage(null); change.reset(); }}
          plan={usage.plan}
          reason={usage.reason}
        />
      ) : null}
      {confirm ? (
        <ConfirmDialog
          body={confirmCopy[confirm.action].body(confirm.plan.code)}
          confirmLabel={confirmCopy[confirm.action].title}
          onCancel={() => setConfirm(null)}
          onConfirm={() => change.mutate({ id: confirm.plan.id, action: confirm.action })}
          pending={change.isPending}
          title={confirmCopy[confirm.action].title}
        />
      ) : null}
    </PageState>
  );
}

const confirmCopy = {
  deactivate: { title: "Deactivate plan", body: (code: string) => `${code} will stop being assigned to new members.` },
  retire: { title: "Retire plan", body: (code: string) => `${code} will be retired and cannot be activated again.` },
  delete: { title: "Delete plan", body: (code: string) => `${code} will be removed from the plan list. Plans with active subscriptions, live Razorpay subscriptions, or open signups cannot be deleted. Cancelled and expired records stay as history.` },
};

function formError(error: unknown) {
  return error instanceof ApiError ? error.message : null;
}

function Summary({ label, value }: { label: string; value: number }) {
  return <div className="rounded-2xl border border-line bg-surface p-4"><p className="text-muted">{label}</p><p className="mt-2 text-2xl font-semibold">{value}</p></div>;
}

function Badge({ value }: { value: string }) {
  return <span className="rounded-full border border-line px-3 py-1">{value}</span>;
}

function growFitVisibility(plan: Plan) {
  if (plan.appliesTo !== "Personal") return "Not applicable";
  return plan.showInGrowFit ? "Published" : "Hidden";
}

function summarize(plans: Plan[]) {
  return {
    total: plans.length,
    active: plans.filter((plan) => plan.status === "Active").length,
    personal: plans.filter((plan) => plan.appliesTo === "Personal").length,
    business: plans.filter((plan) => plan.appliesTo === "Business").length,
    retired: plans.filter((plan) => plan.status === "Retired").length,
  };
}

function filterPlans(plans: Plan[], filter: (typeof filters)[number], search: string) {
  const query = search.trim().toLowerCase();
  return plans.filter((plan) => {
    const audience = filter === "Personal" || filter === "Business" ? plan.appliesTo === filter : true;
    const status = filter === "Active" || filter === "Inactive" || filter === "Retired" ? plan.status === filter : true;
    const text = !query || [plan.name, plan.code, plan.description].some((value) => (value ?? "").toLowerCase().includes(query));
    return audience && status && text;
  });
}

async function openEditor(plan: Plan, setEditing: (plan: Plan) => void) {
  const detail = await api<PlanDetail>(`/platform/plans/${plan.id}`);
  setEditing({ ...plan, ...detail, featureCodes: detail.features.filter((feature) => feature.enabled).map((feature) => feature.featureCode) });
}

async function savePlan(current: Plan | null, values: PlanFormValues) {
  const body = {
    name: values.name,
    description: values.description || null,
    appliesTo: values.appliesTo,
    sortOrder: values.sortOrder,
    baseCapacity: values.appliesTo === "Personal" ? 0 : values.baseCapacity,
    showInGrowFit: values.appliesTo === "Personal" && values.showInGrowFit === true,
    displayName: values.displayName || null,
    shortDescription: values.shortDescription || null,
    badgeText: values.badgeText || null,
    highlightRecommended: values.highlightRecommended === true,
    purchaseType: values.appliesTo === "Personal" ? values.purchaseType : "Free",
    googlePlayProductId: values.googlePlayProductId || null,
    googlePlayBasePlanId: values.googlePlayBasePlanId || null,
    validityDays: values.validityDays,
    price: values.appliesTo === "Personal" && values.purchaseType !== "Free" ? values.price : null,
    currency: values.appliesTo === "Personal" && values.purchaseType !== "Free" && values.price != null ? values.currency.trim().toUpperCase() || null : null,
    showOnWebsite: values.appliesTo !== "Personal" && values.showOnWebsite === true,
    monthlyPrice: values.appliesTo === "Personal" ? null : values.monthlyPrice,
    yearlyPrice: values.appliesTo === "Personal" ? null : values.yearlyPrice,
    monthlyListPrice: values.appliesTo === "Personal" ? null : values.monthlyListPrice,
    yearlyListPrice: values.appliesTo === "Personal" ? null : values.yearlyListPrice,
    publicCurrency: values.appliesTo !== "Personal" && (values.monthlyPrice != null || values.yearlyPrice != null) ? values.publicCurrency.trim().toUpperCase() || null : null,
    freeSelfService: values.appliesTo !== "Personal" && values.freeSelfService === true,
  };
  const saved = current
    ? await api<Plan>(`/platform/plans/${current.id}`, { method: "PUT", body: JSON.stringify(body) }).then(() => current)
    : await api<Plan>("/platform/plans", { method: "POST", body: JSON.stringify({ ...body, code: values.code, activateNow: values.activateNow }) });
  const existing = new Set(current?.featureCodes ?? []);
  const next = new Set(values.features);
  for (const code of new Set([...existing, ...next])) {
    if (existing.has(code) === next.has(code)) continue;
    await api(`/platform/plans/${saved.id}/features`, { method: "PUT", body: JSON.stringify({ featureCode: code, enabled: next.has(code) }) });
  }
  return saved;
}
