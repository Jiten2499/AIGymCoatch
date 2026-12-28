"use client";

import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { Suspense, useEffect, useState } from "react";
import { api, ApiError } from "../../lib/api";
import { defaultPeriod, formatPlanMoney, monthlyAmount, periodAmount, periodOffer, termLabel, type PublicPlan } from "../../lib/publicPlans";

type Draft = {
  businessName: string;
  businessType: string;
  businessEmail: string;
  businessPhone: string;
  country: string;
  state: string;
  city: string;
  address: string;
  postalCode: string;
  website: string;
  ownerName: string;
  ownerEmail: string;
  ownerPhone: string;
  designation: string;
};

const empty: Draft = {
  businessName: "",
  businessType: "Gym",
  businessEmail: "",
  businessPhone: "",
  country: "",
  state: "",
  city: "",
  address: "",
  postalCode: "",
  website: "",
  ownerName: "",
  ownerEmail: "",
  ownerPhone: "",
  designation: "Owner",
};

const storageKey = "growventur-signup-draft";
const planStorageKey = "growventur-signup-plan";
const types = ["Gym", "YogaStudio", "CrossFit", "Physio", "Corporate"];

function SignupForm() {
  const router = useRouter();
  const params = useSearchParams();
  const [planId, setPlanId] = useState(params.get("plan") ?? "");
  const [requestedPeriod, setPeriod] = useState(params.get("period") ?? "Free");
  const [draft, setDraft] = useState<Draft>(empty);
  const [plan, setPlan] = useState<PublicPlan | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [pending, setPending] = useState(false);

  useEffect(() => {
    void Promise.resolve().then(() => {
      const queryPlan = params.get("plan");
      if (queryPlan) {
        const nextPeriod = params.get("period") ?? "Free";
        sessionStorage.setItem(planStorageKey, JSON.stringify({ planId: queryPlan, period: nextPeriod }));
        setPlanId(queryPlan);
        setPeriod(nextPeriod);
      } else {
        const savedPlan = sessionStorage.getItem(planStorageKey);
        if (savedPlan) {
          try {
            const parsed = JSON.parse(savedPlan) as { planId?: string; period?: string };
            if (parsed.planId) setPlanId(parsed.planId);
            if (parsed.period) setPeriod(parsed.period);
          } catch {
            sessionStorage.removeItem(planStorageKey);
          }
        }
      }
      const saved = sessionStorage.getItem(storageKey);
      if (!saved) return;
      try {
        setDraft({ ...empty, ...(JSON.parse(saved) as Partial<Draft>) });
      } catch {
        sessionStorage.removeItem(storageKey);
      }
    });
  }, [params]);

  useEffect(() => {
    void api<PublicPlan[]>("/public/plans/business").then((plans) => setPlan(plans.find((item) => item.id === planId) ?? null)).catch(() => setPlan(null));
  }, [planId]);

  const period = plan && plan.id === planId
    ? plan.availability === "Free" ? "Free" : defaultPeriod(plan)
    : requestedPeriod;

  function update(field: keyof Draft, value: string) {
    const next = { ...draft, [field]: value };
    setDraft(next);
    sessionStorage.setItem(storageKey, JSON.stringify(next));
  }

  async function submit(event: React.FormEvent) {
    event.preventDefault();
    setPending(true);
    setError(null);
    try {
      const created = await api<{ reference: string; status: string }>("/public/tenant-signups", {
        method: "POST",
        body: JSON.stringify({ ...draft, website: draft.website || null, planId, billingPeriod: period }),
      });
      router.push(created.status === "AwaitingPayment" ? `/signup/success?reference=${created.reference}` : `/verify-email?reference=${created.reference}`);
    } catch (caught) {
      setError(caught instanceof ApiError ? caught.message : "Registration could not be saved.");
    } finally {
      setPending(false);
    }
  }

  const total = plan ? periodAmount(plan, period) : null;
  const monthly = plan ? monthlyAmount(plan, period) : null;
  const months = period === "Yearly" ? 12 : plan?.termMonths ?? 1;
  const offer = plan ? periodOffer(plan, period) : null;
  const discounted = offer?.percent != null && offer.listPrice != null && total != null;
  const duration = period === "Yearly" ? "1 year" : plan?.duration;

  return (
    <main className="mx-auto grid w-full max-w-5xl gap-8 px-6 py-10 lg:grid-cols-[1.4fr_0.8fr]">
      <form className="grid gap-4" onSubmit={(event) => void submit(event)}>
        <Link className="text-sm font-semibold text-accent" href={`/pricing`}>Back to plans</Link>
        <h1 className="text-3xl font-semibold">Register your gym</h1>
        <fieldset className="grid gap-3">
          <legend className="font-semibold">Business</legend>
          <Field label="Gym / business name" value={draft.businessName} onChange={(value) => update("businessName", value)} />
          <label className="grid gap-1">Business type
            <select className="field" value={draft.businessType} onChange={(event) => update("businessType", event.target.value)}>
              {types.map((type) => <option key={type}>{type}</option>)}
            </select>
          </label>
          <Field label="Business email" type="email" value={draft.businessEmail} onChange={(value) => update("businessEmail", value)} />
          <Field label="Phone number" value={draft.businessPhone} onChange={(value) => update("businessPhone", value)} />
          <Field label="Country" value={draft.country} onChange={(value) => update("country", value)} />
          <Field label="State" value={draft.state} onChange={(value) => update("state", value)} />
          <Field label="City" value={draft.city} onChange={(value) => update("city", value)} />
          <Field label="Address" value={draft.address} onChange={(value) => update("address", value)} />
          <Field label="Postal code" value={draft.postalCode} onChange={(value) => update("postalCode", value)} />
          <Field label="Website (optional)" value={draft.website} onChange={(value) => update("website", value)} required={false} />
        </fieldset>
        <fieldset className="grid gap-3">
          <legend className="font-semibold">Administrator</legend>
          <p className="text-sm text-muted">If this email already belongs to a member or GrowFit user, that account becomes the gym owner. A new account gets a password later from a secure email link. Contact phone can match that existing account. A phone used by a different account must be changed, then submit this form again. Resending the email keeps the saved number.</p>
          <Field label="Owner / admin name" value={draft.ownerName} onChange={(value) => update("ownerName", value)} />
          <Field label="Administrator email" type="email" value={draft.ownerEmail} onChange={(value) => update("ownerEmail", value)} />
          <Field label="Contact phone" value={draft.ownerPhone} onChange={(value) => update("ownerPhone", value)} />
          <Field label="Designation" value={draft.designation} onChange={(value) => update("designation", value)} />
        </fieldset>
        {error ? <p role="alert">{error}</p> : null}
        <button className="min-h-11 rounded-full bg-accent font-semibold text-background disabled:opacity-60" disabled={pending || !planId || !plan || plan.id !== planId} type="submit">
          {pending ? "Submitting..." : "Create registration"}
        </button>
      </form>
      <aside className="h-fit rounded-3xl border border-line bg-surface p-6">
        <h2 className="text-xl font-semibold">Selected plan</h2>
        {plan ? (
          <>
            <p className="mt-3 text-lg font-semibold">{plan.name}</p>
            {plan.description ? <p className="mt-2 text-sm leading-6 text-muted">{plan.description}</p> : null}
            <dl className="mt-4 grid gap-2 text-sm">
              <div className="flex justify-between gap-4"><dt className="text-muted">Billing</dt><dd>{period === "Free" ? "Free" : "One-time payment"}</dd></div>
              {duration ? <div className="flex justify-between gap-4"><dt className="text-muted">Duration</dt><dd>{duration}</dd></div> : null}
              {plan.seats > 0 ? <div className="flex justify-between gap-4"><dt className="text-muted">Member seats</dt><dd>{plan.seats.toLocaleString()}</dd></div> : null}
              {period !== "Free" && monthly != null ? <div className="flex justify-between gap-4"><dt className="text-muted">Amount per month</dt><dd>{formatPlanMoney(monthly, plan.currency)}</dd></div> : null}
              {period === "Monthly" && monthly != null && months > 1 ? <div className="flex justify-between gap-4"><dt className="text-muted">Calculation</dt><dd>{formatPlanMoney(monthly, plan.currency)} × {months} months</dd></div> : null}
              {period === "Yearly" && total != null ? <div className="flex justify-between gap-4"><dt className="text-muted">Calculation</dt><dd>{formatPlanMoney(total, plan.currency)} / year</dd></div> : null}
            </dl>
            {discounted ? (
              <div className="mt-4 flex flex-wrap items-center gap-2 text-sm">
                <s className="text-muted">{formatPlanMoney(offer.listPrice!, plan.currency)}</s>
                <span className="rounded-full bg-accent px-2.5 py-0.5 text-xs font-semibold text-background">Save {offer.percent}%</span>
              </div>
            ) : null}
            <p className={`${discounted ? "mt-1" : "mt-4"} text-lg font-semibold`}>{period === "Free" ? "Free" : total == null ? "—" : formatPlanMoney(total, plan.currency)}</p>
            {discounted ? <p className="mt-1 text-sm text-accent">You save {formatPlanMoney(offer.listPrice! - total!, plan.currency)}</p> : null}
            <p className="mt-1 text-sm text-muted">{period === "Free" ? "No payment is due." : `Total for ${termLabel(plan, period)}`}</p>
            <ul className="mt-4 grid gap-2 text-sm">{plan.features.map((feature) => <li key={feature}>{feature}</li>)}</ul>
          </>
        ) : (
          <p className="mt-3 text-muted">Choose a plan from the pricing page.</p>
        )}
      </aside>
    </main>
  );
}

function Field({ label, value, onChange, type = "text", required = true }: { label: string; value: string; onChange: (value: string) => void; type?: string; required?: boolean }) {
  return (
    <label className="grid gap-1">{label}
      <input className="field" required={required} type={type} value={value} onChange={(event) => onChange(event.target.value)} />
    </label>
  );
}

export default function SignupPage() {
  return (
    <Suspense fallback={<p className="p-8 text-muted">Loading registration.</p>}>
      <SignupForm />
    </Suspense>
  );
}
