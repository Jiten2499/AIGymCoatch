"use client";

import Link from "next/link";
import { useEffect, useState, type CSSProperties } from "react";
import { apiRoot } from "../lib/api";
import { defaultPeriod, formatPlanMoney, monthlyAmount, periodAmount, periodOffer, priceLabel, signupHref, type BillingPeriod, type PublicPlan } from "../lib/publicPlans";

const previewCount = 5;

export function PricingBoard({ plans, variant = "section" }: { plans: PublicPlan[]; variant?: "section" | "page" }) {
  const [loaded, setLoaded] = useState(plans);
  const [checking, setChecking] = useState(plans.length === 0);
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
  return (
    <section className={`${variant === "page" ? "" : "mt-20"} ${loaded.length >= 4 ? "pricing-wide" : ""}`} id="subscriptions">
      <p className="text-sm font-semibold tracking-[0.16em] text-accent uppercase">Subscriptions</p>
      <h2 className="mt-3 text-3xl font-semibold tracking-tight sm:text-4xl">Choose the right plan for your gym</h2>
      <p className="mt-3 max-w-2xl leading-7 text-muted">Power your gym management with Growventur.</p>
      {checking ? (
        <p className="mt-8 text-muted">Loading business plans.</p>
      ) : loaded.length === 0 ? (
        <p className="mt-8 text-muted">Business plans are not available right now.</p>
      ) : (
        <div
          aria-label="Plans"
          className="pricing-row mt-8"
          role="region"
          style={{ "--plan-count": loaded.length } as CSSProperties}
          tabIndex={0}
        >
          {loaded.map((plan) => (
            <PlanCard key={plan.id} plan={plan} />
          ))}
        </div>
      )}
    </section>
  );
}

function PlanPrice({ plan, period, price }: { plan: PublicPlan; period: BillingPeriod; price: string | null }) {
  const offer = periodOffer(plan, period);
  if (!price || offer.percent == null || offer.listPrice == null) {
    return price ? <p className="mt-3 text-lg font-semibold">{price}</p> : <p className="mt-3 text-muted">Price not available</p>;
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

function PlanCard({ plan }: { plan: PublicPlan }) {
  const period = defaultPeriod(plan);
  const [open, setOpen] = useState(false);
  const visible = open ? plan.features : plan.features.slice(0, previewCount);
  const extra = plan.features.length - previewCount;
  const href = signupHref(plan, period);
  const price = priceLabel(plan, period);
  const paid = plan.availability !== "Free" && plan.availability !== "ContactSales" && price != null;
  const duration = period === "Yearly" ? "1 year" : plan.duration;
  const total = periodAmount(plan, period);
  const months = period === "Yearly" ? 12 : plan.termMonths ?? 1;
  return (
    <article className={`pricing-card rounded-3xl border bg-surface p-4 xl:p-5 ${plan.recommended ? "border-accent" : "border-line"}`}>
      <div className="flex flex-col items-start gap-2">
        <h3 className="text-xl font-semibold break-words 2xl:text-2xl">{plan.name}</h3>
        {plan.recommended ? <span className="rounded-full bg-accent px-3 py-1 text-xs font-semibold text-background">{plan.badgeText?.trim() || "Most recommended"}</span> : null}
      </div>
      <div>
        <PlanPrice period={period} plan={plan} price={price} />
        {paid && duration ? (
          <p className="mt-2 text-sm text-muted">
            {months > 1 && total != null ? `One-time payment of ${formatPlanMoney(total, plan.currency)} for ${duration}` : `One-time payment for ${duration}`}
          </p>
        ) : null}
      </div>
      <div>
        {plan.seats > 0 ? <p className="mt-2 text-accent">{plan.seats.toLocaleString()} member seats</p> : null}
        {plan.description ? <p className="mt-3 leading-6 text-muted break-words">{plan.description}</p> : null}
      </div>
      <div>
        {plan.features.length > 0 ? (
          <ul className="mt-5 grid gap-2 text-sm">
            {visible.map((feature) => (
              <li key={feature}>{feature}</li>
            ))}
          </ul>
        ) : (
          <p className="mt-5 text-sm text-muted">No features are included.</p>
        )}
      </div>
      <div>
        {extra > 0 ? (
          <button className="mt-3 min-h-11 text-sm font-semibold text-accent" onClick={() => setOpen((current) => !current)} type="button">
            {open ? "Show less" : "Show more"}
          </button>
        ) : null}
      </div>
      <div className="self-end pt-6">
        {href ? (
          <Link className="flex min-h-11 items-center justify-center rounded-full bg-accent px-4 font-semibold text-background" href={href}>
            {plan.availability === "Free" ? "Get Started" : "Subscribe"}
          </Link>
        ) : (
          <p className="flex min-h-11 items-center justify-center text-sm font-semibold">{plan.availability === "ContactSales" ? "Contact sales" : "Not available"}</p>
        )}
      </div>
    </article>
  );
}
