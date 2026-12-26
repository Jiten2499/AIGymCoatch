"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { PageState } from "../../../../components/AdminShell";
import { api, ApiError } from "../../../../lib/api";

type Setting = {
  environment: string;
  enabled: boolean;
  checkout: boolean;
  configured: boolean;
  keyId: string | null;
  secretConfigured: boolean;
  webhookSecretConfigured: boolean;
  currency: string;
  lastConnectionSucceeded: boolean | null;
  lastConnectionAt: string | null;
  lastConnectionMessage: string | null;
  lastWebhookAt: string | null;
};

type WebhookInfo = { environment: string; url: string; secretConfigured: boolean; events: string[] };
type Mapping = { planId: string; billingPeriod: string; environment: string; razorpayPlanId: string | null; status: string; amountMinorUnits: number; currency: string };
type Plan = { id: string; name: string; monthlyPrice: number | null; yearlyPrice: number | null; currency: string | null; periods: string[]; termMonths?: number; termPrice?: number | null };

function billingLabel(plan: Plan, period: string) {
  const months = period === "Monthly" ? plan.termMonths ?? 1 : 12;
  const every = months === 1 ? "1 month" : months === 12 ? "1 year" : `${months} months`;
  const amount = period === "Monthly" ? plan.termPrice ?? plan.monthlyPrice : plan.yearlyPrice;
  return amount == null ? every : `${every} · ${amount} ${plan.currency ?? ""}`.trim();
}

export default function RazorpaySettingsPage() {
  const client = useQueryClient();
  const [notice, setNotice] = useState<string | null>(null);
  const settings = useQuery({ queryKey: ["razorpay-settings"], queryFn: () => api<Setting[]>("/platform/integrations/razorpay") });
  const mappings = useQuery({ queryKey: ["razorpay-mappings"], queryFn: () => api<Mapping[]>("/platform/integrations/razorpay/mappings") });
  const plans = useQuery({ queryKey: ["public-business-plans"], queryFn: () => api<Plan[]>("/public/plans/business") });

  return (
    <section>
      <p className="text-sm text-muted">System Settings &gt; Razorpay</p>
      <h1 className="mt-2 text-3xl font-semibold">Razorpay</h1>
      <p className="mt-2 max-w-3xl text-sm text-muted">Growventur collects one-time payments for fixed-term plans with its own Razorpay account. A customer pays once for the plan term, and nothing is charged automatically afterwards. Key secrets and webhook secrets are stored protected and are not shown again. Leave a secret blank to keep the saved value. The API key secret calls Razorpay. The webhook secret only checks incoming events.</p>
      {notice ? <p className="mt-4" role="status">{notice}</p> : null}
      <PageState error={settings.error instanceof ApiError ? settings.error.message : null} loading={settings.isLoading} onRetry={() => void settings.refetch()}>{null}</PageState>
      <div className="mt-6 grid gap-4 lg:grid-cols-2">
        {(settings.data ?? []).map((setting) => (
          <EnvironmentCard key={setting.environment} setting={setting} onSaved={(message) => { setNotice(message); void client.invalidateQueries({ queryKey: ["razorpay-settings"] }); }} />
        ))}
      </div>
      <h2 className="mt-10 text-xl font-semibold">Plan mapping</h2>
      <p className="mt-2 text-sm text-muted">New checkouts create a one-time Razorpay order for the price saved at signup, so syncing is optional. Monthly prices are charged once for the plan duration, for example a 3-month plan charges 3 × the monthly price. Mappings are kept for subscriptions created before this change.</p>
      <div className="mt-4 overflow-x-auto">
        <table className="w-full text-sm">
          <thead><tr className="text-left text-muted"><th className="py-2">Plan</th><th>Period</th><th>Environment</th><th>Razorpay plan</th><th>Status</th></tr></thead>
          <tbody>
            {(plans.data ?? []).flatMap((plan) => (["Monthly", "Yearly"] as const).filter((period) => plan.periods.includes(period)).flatMap((period) => (["Test", "Live"] as const).map((environment) => {
              const row = mappings.data?.find((item) => item.planId === plan.id && item.billingPeriod === period && item.environment === environment && item.status === "Active");
              return (
                <tr key={`${plan.id}-${period}-${environment}`} className="border-t border-line">
                  <td className="py-2">{plan.name}</td>
                  <td>{billingLabel(plan, period)}</td>
                  <td>{environment}</td>
                  <td>{row?.razorpayPlanId ?? "Not configured"}</td>
                  <td>{row?.status ?? "Pending"} <SyncButton planId={plan.id} period={period} environment={environment} onDone={() => void client.invalidateQueries({ queryKey: ["razorpay-mappings"] })} /></td>
                </tr>
              );
            })))}
          </tbody>
        </table>
      </div>
    </section>
  );
}

function EnvironmentCard({ setting, onSaved }: { setting: Setting; onSaved: (message: string) => void }) {
  const [keyId, setKeyId] = useState(setting.keyId ?? "");
  const [keySecret, setKeySecret] = useState("");
  const [webhookSecret, setWebhookSecret] = useState("");
  const [currency, setCurrency] = useState(setting.currency || "INR");
  const [enabled, setEnabled] = useState(setting.enabled);
  const [checkout, setCheckout] = useState(setting.checkout);
  const [error, setError] = useState<string | null>(null);
  const info = useQuery({ queryKey: ["razorpay-webhook", setting.environment], queryFn: () => api<WebhookInfo>(`/platform/integrations/razorpay/webhook-info?environment=${setting.environment}`) });
  const save = useMutation({
    mutationFn: () => api<Setting>("/platform/integrations/razorpay", { method: "PUT", body: JSON.stringify({ environment: setting.environment, enabled, useForCheckout: checkout, keyId, keySecret, webhookSecret, currency }) }),
    onSuccess: () => { setKeySecret(""); setWebhookSecret(""); setError(null); onSaved(`${setting.environment} configuration saved.`); },
    onError: (caught) => setError(caught instanceof ApiError ? caught.message : "The configuration could not be saved."),
  });
  const test = useMutation({
    mutationFn: () => api<Setting>("/platform/integrations/razorpay/test-connection", { method: "POST", body: JSON.stringify({ environment: setting.environment }) }),
    onSuccess: () => onSaved(`${setting.environment} connection successful.`),
    onError: (caught) => setError(caught instanceof ApiError ? caught.message : "The connection test failed."),
  });

  return (
    <form className="rounded-2xl border border-line bg-surface p-4" onSubmit={(event) => { event.preventDefault(); save.mutate(); }}>
      <h2 className="text-lg font-semibold">{setting.environment}</h2>
      <p className="mt-1 text-sm text-muted">{setting.configured ? "Configured" : "Not configured"} · {setting.enabled ? "Enabled" : "Disabled"}{setting.checkout ? " · Checkout" : ""}</p>
      <p className="mt-1 text-sm text-muted">Last check: {setting.lastConnectionMessage ?? "Not tested"}{setting.lastConnectionAt ? ` · ${new Date(setting.lastConnectionAt).toLocaleString()}` : ""}</p>
      <p className="text-sm text-muted">Last webhook: {setting.lastWebhookAt ? new Date(setting.lastWebhookAt).toLocaleString() : "None"} · Webhook secret {setting.webhookSecretConfigured ? "saved" : "missing"}</p>
      <label className="mt-3 grid gap-1 text-sm">Key ID<input className="field" value={keyId} onChange={(event) => setKeyId(event.target.value)} autoComplete="off" /></label>
      <label className="mt-3 grid gap-1 text-sm">Key secret<input className="field" type="password" value={keySecret} placeholder={setting.secretConfigured ? "Saved secret kept if blank" : ""} onChange={(event) => setKeySecret(event.target.value)} autoComplete="new-password" /></label>
      <label className="mt-3 grid gap-1 text-sm">Webhook secret<input className="field" type="password" value={webhookSecret} placeholder={setting.webhookSecretConfigured ? "Saved secret kept if blank" : ""} onChange={(event) => setWebhookSecret(event.target.value)} autoComplete="new-password" /></label>
      <label className="mt-3 grid gap-1 text-sm">Currency<input className="field" value={currency} maxLength={3} onChange={(event) => setCurrency(event.target.value.toUpperCase())} /></label>
      <label className="mt-3 flex items-center gap-2 text-sm"><input type="checkbox" checked={enabled} onChange={(event) => setEnabled(event.target.checked)} /> Enable this environment</label>
      <label className="mt-2 flex items-center gap-2 text-sm"><input type="checkbox" checked={checkout} onChange={(event) => setCheckout(event.target.checked)} /> Use for new checkout</label>
      {info.data ? (
        <div className="mt-3 text-sm">
          <p className="text-muted">Webhook URL</p>
          <p className="break-all">{info.data.url}</p>
          <button className="mt-2 min-h-10 rounded-full border border-line px-3" type="button" onClick={() => void navigator.clipboard.writeText(info.data?.url ?? "")}>Copy</button>
          <p className="mt-2 text-muted">Enable these events in the Razorpay dashboard: {info.data.events.join(", ")}.</p>
        </div>
      ) : null}
      {error ? <p className="mt-3" role="alert">{error}</p> : null}
      <div className="mt-4 flex gap-2">
        <button className="min-h-11 rounded-full bg-accent px-4 font-semibold text-background disabled:opacity-60" disabled={save.isPending} type="submit">Save</button>
        <button className="min-h-11 rounded-full border border-line px-4 disabled:opacity-60" disabled={test.isPending} type="button" onClick={() => test.mutate()}>Test connection</button>
      </div>
    </form>
  );
}

function SyncButton({ planId, period, environment, onDone }: { planId: string; period: string; environment: string; onDone: () => void }) {
  const sync = useMutation({
    mutationFn: () => api("/platform/integrations/razorpay/mappings/sync", { method: "POST", body: JSON.stringify({ planId, billingPeriod: period, environment }) }),
    onSuccess: onDone,
  });
  return <button className="ml-2 underline" type="button" disabled={sync.isPending} onClick={() => sync.mutate()}>{sync.isPending ? "Syncing" : "Sync"}</button>;
}
