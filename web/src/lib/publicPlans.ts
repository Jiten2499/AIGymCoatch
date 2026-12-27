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
  monthlyListPrice?: number | null;
  yearlyListPrice?: number | null;
  monthlyDiscountPercent?: number | null;
  yearlyDiscountPercent?: number | null;
};

export type BillingPeriod = "Monthly" | "Yearly";

/** The plan's own fixed term. Plans that only have a yearly price keep that price. */
export function defaultPeriod(plan: Pick<PublicPlan, "periods">): BillingPeriod {
  if (!plan.periods.includes("Monthly") && plan.periods.includes("Yearly")) {
    return "Yearly";
  }
  return "Monthly";
}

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

export function monthlyAmount(plan: PublicPlan, period: string) {
  if (period === "Yearly") {
    return plan.yearlyPrice == null ? null : plan.yearlyPrice / 12;
  }
  if (period === "Monthly") {
    return plan.monthlyPrice;
  }
  return 0;
}

export function formatPlanMoney(amount: number, currency: string | null) {
  const digits = Number.isInteger(amount) ? 0 : 2;
  return new Intl.NumberFormat(undefined, { style: "currency", currency: currency ?? "INR", maximumFractionDigits: digits, minimumFractionDigits: digits }).format(amount);
}

export function discountPercent(listPrice: number | null | undefined, price: number | null | undefined) {
  if (listPrice == null || price == null || price <= 0 || listPrice <= price) {
    return null;
  }
  return Math.round(((listPrice - price) / listPrice) * 100);
}

/** Prices for the selected period: what the customer pays, the actual price before discount, and the whole-number discount. */
export function periodOffer(plan: PublicPlan, period: string) {
  if (period === "Yearly") {
    return { price: plan.yearlyPrice, listPrice: plan.yearlyListPrice ?? null, percent: discountPercent(plan.yearlyListPrice, plan.yearlyPrice) };
  }
  if (period === "Monthly") {
    const months = plan.termMonths ?? 1;
    const listPrice = plan.monthlyListPrice == null ? null : plan.monthlyListPrice * months;
    return { price: periodAmount(plan, period), listPrice, percent: discountPercent(plan.monthlyListPrice, plan.monthlyPrice) };
  }
  return { price: 0, listPrice: null, percent: null };
}

export function priceLabel(plan: PublicPlan, period: BillingPeriod) {
  if (plan.availability === "Free") {
    return "Free";
  }
  if (plan.availability === "ContactSales") {
    return "Contact sales";
  }
  const amount = monthlyAmount(plan, period);
  if (amount == null || !plan.periods.includes(period)) {
    return null;
  }
  return `${formatPlanMoney(amount, plan.currency)} / month`;
}

export function signupHref(plan: PublicPlan, period: BillingPeriod) {
  const selected = offeredPeriod(plan, period);
  if (!selected || plan.availability === "ContactSales") {
    return null;
  }
  return `/signup?plan=${plan.id}&period=${selected}`;
}
