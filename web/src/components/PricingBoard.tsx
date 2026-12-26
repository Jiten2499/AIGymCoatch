"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { apiRoot } from "../lib/api";
import { formatPlanMoney, monthlyAmount, periodOffer, priceLabel, signupHref, type BillingPeriod, type PublicPlan } from "../lib/publicPlans";

const previewCount = 5;

export function PricingBoard({ plans, variant = "section" }: { plans: PublicPlan[]; variant?: "section" | "page" }) {
  const [loaded, setLoaded] = useState(plans);
  const [checking, setChecking] = useState(plans.length === 0);
  const [period, setPeriod] = useState<BillingPeriod>("Monthly");
  useEffect(() => {
    if (plans.length > 0) {
      setLoaded(plans);
      setChecking(false);
      return;
    }

    let cancelled = false;
    void fetch(`${apiRoot()}/public/plans/business`, { cache: "no-store" })
      .then(async (response) => (response.ok ? ((await response.json()) as PublicPlan[]) : []))
      .then((next) => {
        if (!cancelled) {
          setLoaded(Array.isArray(next) ? next : []);
        }
      })
      .catch(() => {
        if (!cancelled) {
          setLoaded([]);
        }
      })
      .finally(() => {
        if (!cancelled) {
          setChecking(false);
        }
      });
    return () => {
      cancelled = true;
    };
  }, [plans]);
  const yearly = loaded.some((plan) => plan.periods.includes("Yearly"));
  const monthly = loaded.some((plan) => plan.periods.includes("Monthly"));
  return (
    <section className={variant === "page" ? "" : "mt-20"} id="subscriptions">
      <p className="text-sm font-semibold tracking-[0.16em] text-accent uppercase">Subscriptions</p>
      <h2 className="mt-3 text-3xl font-semibold tracking-tight sm:text-4xl">Choose the right plan for your gym</h2>
      <p className="mt-3 max-w-2xl leading-7 text-muted">Power your gym management with Growventur.</p>
      {monthly && yearly ? (
        <div className="mt-6 inline-flex rounded-full border border-line p-1" role="group" aria-label="Billing period">
          {(["Monthly", "Yearly"] as const).map((choice) => (
            <button className={`min-h-11 rounded-full px-4 font-semibold ${period === choice ? "bg-accent text-background" : ""}`} key={choice} onClick={() => setPeriod(choice)} type="button">
              {choice}
            </button>
          ))}
        </div>
      ) : null}
      {checking ? (
        <p className="mt-8 text-muted">Loading business plans.</p>
      ) : loaded.length === 0 ? (
        <p className="mt-8 text-muted">Business plans are not available right now.</p>
      ) : (
        <div className="mt-8 grid items-start gap-4 md:grid-cols-2 xl:grid-cols-3">
          {loaded.map((plan) => (
            <PlanCard key={plan.id} period={period} plan={plan} />
          ))}
        </div>
      )}
    </section>
  );
}

function PlanPrice({ plan, period, price }: { plan: PublicPlan; period: BillingPeriod; price: string | null }) {
  const offer = periodOffer(plan, period);
  if (!price || offer.percent == null || offer.listPrice == null) {
    return price ? <p className="mt-3 text-lg font-semibold">{price}</p> : <p className="mt-3 text-muted">Not offered {period.toLowerCase()}</p>;
  }
  const months = period === "Yearly" ? 12 : plan.termMonths ?? 1;
  const listMonthly = offer.listPrice / months;
  const paidMonthly = monthlyAmount(plan, period) ?? 0;
  return (
    <div className="mt-3 grid gap-1">
      <div className="flex flex-wrap items-center gap-2">
        <s className="text-muted">{formatPlanMoney(listMonthly, plan.currency)} / month</s>
        <span className="rounded-full bg-accent px-2.5 py-0.5 text-xs font-semibold text-background">Save {offer.percent}%</span>
      </div>
      <p className="text-2xl font-semibold">{price}</p>
      <p className="text-sm text-accent">You save {formatPlanMoney(offer.listPrice - (offer.price ?? 0), plan.currency)} {period === "Yearly" ? "a year" : months > 1 ? `every ${months} months` : "a month"}</p>
      <span className="sr-only">Discounted from {formatPlanMoney(listMonthly, plan.currency)} to {formatPlanMoney(paidMonthly, plan.currency)} per month.</span>
    </div>
  );
}

function PlanCard({ plan, period }: { plan: PublicPlan; period: BillingPeriod }) {
  const [open, setOpen] = useState(false);
  const visible = open ? plan.features : plan.features.slice(0, previewCount);
  const extra = plan.features.length - previewCount;
  const href = signupHref(plan, period);
  const price = priceLabel(plan, period);
  return (
    <article className={`flex flex-col rounded-3xl border bg-surface p-6 ${plan.recommended ? "border-accent" : "border-line"}`}>
      <div className="flex flex-wrap items-start justify-between gap-3">
        <h3 className="text-2xl font-semibold">{plan.name}</h3>
        {plan.recommended ? <span className="rounded-full bg-accent px-3 py-1 text-sm font-semibold text-background">{plan.badgeText?.trim() || "Most recommended"}</span> : null}
      </div>
      <PlanPrice period={period} plan={plan} price={price} />
      {plan.seats > 0 ? <p className="mt-2 text-accent">{plan.seats.toLocaleString()} member seats</p> : null}
      {plan.description ? <p className="mt-3 leading-7 text-muted">{plan.description}</p> : null}
      {plan.features.length > 0 ? (
        <ul className="mt-5 grid gap-2 text-sm">
          {visible.map((feature) => (
            <li key={feature}>{feature}</li>
          ))}
        </ul>
      ) : (
        <p className="mt-5 text-sm text-muted">No features are included.</p>
      )}
      {extra > 0 ? (
        <button className="mt-3 min-h-11 self-start text-sm font-semibold text-accent" onClick={() => setOpen((current) => !current)} type="button">
          {open ? "Show less" : "Show more"}
        </button>
      ) : null}
      {href ? (
        <Link className="mt-6 inline-flex min-h-11 items-center justify-center rounded-full bg-accent px-4 font-semibold text-background" href={href}>
          {plan.availability === "Free" ? "Get Started" : "Subscribe"}
        </Link>
      ) : (
        <p className="mt-6 text-sm font-semibold">{plan.availability === "ContactSales" ? "Contact sales" : "Not available for this billing period"}</p>
      )}
    </article>
  );
}
