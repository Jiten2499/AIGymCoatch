export type PublicPlan = {
  id: string;
  name: string;
  description: string | null;
  seats: number;
  validityDays: number | null;
  duration: string | null;
  recommended: boolean;
  badgeText: string | null;
  features: string[];
  availability: "Free" | "Available" | "ContactSales" | "NotAvailable" | string;
  currency: string | null;
  monthlyPrice: number | null;
  yearlyPrice: number | null;
  periods: string[];
  termMonths?: number;
  termPrice?: number | null;
};

export type BillingPeriod = "Monthly" | "Yearly";

export function offeredPeriod(plan: PublicPlan, period: BillingPeriod) {
  if (plan.availability === "Free") {
    return "Free";
  }
  return plan.periods.includes(period) ? period : null;
}

export function termLabel(plan: PublicPlan, period: string) {
  if (period === "Yearly") {
    return "year";
  }
  const months = plan.termMonths ?? 1;
  if (months <= 1) {
    return "month";
  }
  if (months % 12 === 0) {
    return months === 12 ? "year" : `${months / 12} years`;
  }
  return `${months} months`;
}

export function periodAmount(plan: PublicPlan, period: string) {
  if (period === "Yearly") {
    return plan.yearlyPrice;
  }
  if (period === "Monthly") {
    return plan.termPrice ?? plan.monthlyPrice;
  }
  return 0;
}

export function priceLabel(plan: PublicPlan, period: BillingPeriod) {
  if (plan.availability === "Free") {
    return "Free";
  }
  if (plan.availability === "ContactSales") {
    return "Contact sales";
  }
  const amount = periodAmount(plan, period);
  if (amount == null || !plan.periods.includes(period)) {
    return null;
  }
  const formatted = new Intl.NumberFormat(undefined, { style: "currency", currency: plan.currency ?? "INR", maximumFractionDigits: 0 }).format(amount);
  return `${formatted} / ${termLabel(plan, period)}`;
}

export function signupHref(plan: PublicPlan, period: BillingPeriod) {
  const selected = offeredPeriod(plan, period);
  if (!selected || plan.availability === "ContactSales") {
    return null;
  }
  return `/signup?plan=${plan.id}&period=${selected}`;
}
