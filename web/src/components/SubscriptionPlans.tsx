import { PricingBoard } from "./PricingBoard";
import type { PublicPlan } from "../lib/publicPlans";

const apiRoot = process.env.NEXT_PUBLIC_API_URL ?? "http://127.0.0.1:8080/api/v1";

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
