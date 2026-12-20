"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { ConfirmDialog } from "../../../components/ConfirmDialog";
import { api, ApiError } from "../../../lib/api";
import type { Plan } from "../../../lib/types";

type UsageItem = { id: string; kind: string; owner: string; status: string; createdAt: string; blocking: boolean; reference?: string | null };

export type PlanUsage = {
  activeSubscriptions: number;
  liveRazorpaySubscriptions: number;
  pendingGooglePlayCheckouts: number;
  openSignups: number;
  items: UsageItem[];
};

const unstoppableSignups = new Set(["Provisioning", "Provisioned"]);

export function PlanUsageDialog({ plan, reason, onClose, onRetire }: { plan: Plan; reason?: string; onClose: () => void; onRetire?: () => void }) {
  const client = useQueryClient();
  const usage = useQuery({ queryKey: ["plan-usage", plan.id], queryFn: () => api<PlanUsage>(`/platform/plans/${plan.id}/usage`) });
  const [pending, setPending] = useState<UsageItem[] | null>(null);
  const stop = useMutation({
    mutationFn: async (items: UsageItem[]) => {
      for (const item of items) {
        await api(stopPath(item), { method: "POST" });
      }
    },
    onSettled: async () => {
      setPending(null);
      await Promise.all([
        client.invalidateQueries({ queryKey: ["plan-usage", plan.id] }),
        client.invalidateQueries({ queryKey: ["licenses"] }),
        client.invalidateQueries({ queryKey: ["platform-tenants"] }),
      ]);
    },
  });
  const data = usage.data;
  const blocking = data
    ? [
        ["Active subscriptions", data.activeSubscriptions],
        ["Live Razorpay subscriptions", data.liveRazorpaySubscriptions],
        ["Open signups", data.openSignups],
        ["Pending Google Play checkouts", data.pendingGooglePlayCheckouts],
      ].filter(([, count]) => Number(count) > 0)
    : [];
  const stoppable = (data?.items ?? []).filter(canStop);
  const deletable = plan.status === "Inactive" || plan.status === "Draft" || plan.status === "Retired";

  return (
    <div className="fixed inset-0 z-20 flex items-center justify-center bg-black/60 p-4" role="presentation">
      <div aria-modal="true" className="flex max-h-[85vh] w-full max-w-3xl flex-col rounded-2xl border border-line bg-surface p-6" role="dialog">
        <h2 className="text-xl font-semibold">Usage of {plan.code}</h2>
        {reason ? <p className="mt-3 text-muted">{reason}</p> : null}
        {usage.isLoading ? <p className="mt-4 text-muted">Loading usage…</p> : null}
        {usage.error instanceof ApiError ? <p className="mt-4" role="alert">{usage.error.message}</p> : null}
        {stop.error instanceof ApiError ? <p className="mt-4" role="alert">{stop.error.message}</p> : null}
        {data && blocking.length === 0 ? (
          <p className="mt-4">Nothing active uses this plan. {deletable ? "It can be deleted." : "Deactivate or retire it first, then it can be deleted."} Cancelled and expired records below stay as history.</p>
        ) : null}
        {blocking.length > 0 ? (
          <div className="mt-4 flex flex-wrap items-center gap-2">
            <span>These block deletion:</span>
            {blocking.map(([label, count]) => <span className="rounded-full border border-red-400 px-3 py-1" key={label}>{label}: {count}</span>)}
            {stoppable.length > 1 ? (
              <button className="ml-auto min-h-11 rounded-full border border-red-400 px-4 text-red-400" disabled={stop.isPending} onClick={() => setPending(stoppable)} type="button">Revoke all ({stoppable.length})</button>
            ) : null}
          </div>
        ) : null}
        {data && data.items.length > 0 ? (
          <div className="mt-4 overflow-auto">
            <table className="w-full text-left">
              <thead className="text-muted">
                <tr><th className="py-2 pr-3">Type</th><th className="py-2 pr-3">Tenant or user</th><th className="py-2 pr-3">Status</th><th className="py-2 pr-3">Created</th><th className="py-2">Action</th></tr>
              </thead>
              <tbody>
                {data.items.map((item) => (
                  <tr className="border-t border-line" key={`${item.kind}-${item.id}`}>
                    <td className="py-2 pr-3">{item.kind}</td>
                    <td className="py-2 pr-3">{item.owner}</td>
                    <td className="py-2 pr-3">{item.status}</td>
                    <td className="py-2 pr-3">{new Date(item.createdAt).toLocaleDateString()}</td>
                    <td className="py-2"><ItemAction disabled={stop.isPending} item={item} onStop={() => setPending([item])} /></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ) : null}
        {blocking.length > 0 && plan.status !== "Retired" ? <p className="mt-4 text-muted">Or retire the plan so it can no longer be assigned or bought.</p> : null}
        <div className="mt-6 flex justify-end gap-3">
          <button className="min-h-11 rounded-full px-4" onClick={onClose} type="button">Close</button>
          {onRetire && blocking.length > 0 && plan.status !== "Retired" ? (
            <button className="min-h-11 rounded-full bg-accent px-4 font-semibold text-background" onClick={onRetire} type="button">Retire plan</button>
          ) : null}
        </div>
      </div>
      {pending ? (
        <ConfirmDialog
          body={confirmBody(plan.code, pending)}
          confirmLabel={pending.length === 1 && pending[0].kind === "Open signup" ? "Cancel signup" : "Revoke"}
          onCancel={() => setPending(null)}
          onConfirm={() => stop.mutate(pending)}
          pending={stop.isPending}
          title={pending.length === 1 ? `${pending[0].kind}: ${pending[0].owner}` : `Revoke ${pending.length} records`}
        />
      ) : null}
    </div>
  );
}

function ItemAction({ item, disabled, onStop }: { item: UsageItem; disabled: boolean; onStop: () => void }) {
  if (!item.blocking) return <span className="text-muted">History</span>;
  if (canStop(item)) {
    return <button className="min-h-11 text-red-400" disabled={disabled} onClick={onStop} type="button">{item.kind === "Open signup" ? "Cancel signup" : "Revoke"}</button>;
  }
  if (item.kind === "Razorpay subscription") return <span className="text-muted">Cancel in Razorpay{item.reference ? ` (${item.reference})` : ""}</span>;
  if (item.kind === "Open signup") return <span className="text-muted">Setup in progress</span>;
  return <span className="text-muted">Expires on its own</span>;
}

function canStop(item: UsageItem) {
  if (!item.blocking) return false;
  if (item.kind === "Subscription") return true;
  return item.kind === "Open signup" && !unstoppableSignups.has(item.status);
}

function stopPath(item: UsageItem) {
  return item.kind === "Open signup" ? `/platform/tenant-signups/${item.id}/cancel` : `/platform/licenses/${item.id}/revoke`;
}

function confirmBody(code: string, items: UsageItem[]) {
  if (items.length === 1 && items[0].kind === "Open signup") {
    return `Cancel the signup for ${items[0].owner}? They will need to start a new signup to join.`;
  }
  const owners = items.map((item) => item.owner).join(", ");
  return `Revoke ${code} from ${owners}? They lose this plan's features and seats until another plan is assigned. A Razorpay subscription, if any, is not cancelled here.`;
}
