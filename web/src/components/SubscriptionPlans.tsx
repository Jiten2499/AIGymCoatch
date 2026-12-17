import { apiRoot } from "../lib/api";
import { PricingBoard } from "./PricingBoard";
import type { PublicPlan } from "../lib/publicPlans";

export async function SubscriptionPlans({ variant = "section" }: { variant?: "section" | "page" }) {
  return <PricingBoard plans={await loadPlans()} variant={variant} />;
}

async function loadPlans() {
  try {
    const response = await fetch(`${apiRoot}/public/plans/business`, { cache: "no-store" });
    if (!response.ok) {
      return [];
    }
    return (await response.json()) as PublicPlan[];
  } catch {
    return [];
  }
}
