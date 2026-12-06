import {
  classifyBillingPeriod,
  mapPlansToPlaySkus,
  resolvePlayOfferForPlan,
  type BillingLocalizedProduct,
} from '../../../services/billing';
import type { PersonalPlanCard } from './licenses.api';

export type BillingPeriodFilter = 'monthly' | 'yearly' | 'other';

export type PricedPersonalPlan = PersonalPlanCard & {
  playPriceAvailable: boolean;
  playDisplayPrice: string | null;
  playCurrency: string | null;
  playPeriodLabel: string | null;
  playUnavailable: boolean;
  offerMismatch: boolean;
  billingPeriod: BillingPeriodFilter;
};

export function enrichPlansWithPlayPrices(
  plans: readonly PersonalPlanCard[],
  products: readonly BillingLocalizedProduct[],
): PricedPersonalPlan[] {
  const skus = mapPlansToPlaySkus(plans);
  return plans.map((plan) => {
    if (plan.purchaseType === 'Free') {
      return {
        ...plan,
        playPriceAvailable: false,
        playDisplayPrice: null,
        playCurrency: null,
        playPeriodLabel: null,
        playUnavailable: false,
        offerMismatch: false,
        billingPeriod: 'other',
      };
    }

    const mapping = skus.find((sku) => sku.planId === plan.id);
    if (!mapping) {
      return {
        ...plan,
        playPriceAvailable: false,
        playDisplayPrice: null,
        playCurrency: null,
        playPeriodLabel: null,
        playUnavailable: true,
        offerMismatch: false,
        billingPeriod: 'other',
      };
    }

    const resolved = resolvePlayOfferForPlan(products, mapping);
    if (!resolved) {
      const productExists = products.some((item) => item.productId === mapping.productId && item.kind === mapping.kind);
      return {
        ...plan,
        playPriceAvailable: false,
        playDisplayPrice: null,
        playCurrency: null,
        playPeriodLabel: null,
        playUnavailable: true,
        offerMismatch: mapping.kind === 'subs' && productExists,
        billingPeriod: classifyBillingPeriod(null, mapping.basePlanId),
      };
    }

    return {
      ...plan,
      playPriceAvailable: true,
      playDisplayPrice: resolved.displayPrice,
      playCurrency: resolved.currency,
      playPeriodLabel: resolved.periodLabel,
      playUnavailable: false,
      offerMismatch: false,
      billingPeriod: classifyBillingPeriod(resolved.periodLabel, mapping.basePlanId),
    };
  });
}

export function availableSubscriptionPeriods(plans: readonly PricedPersonalPlan[]): BillingPeriodFilter[] {
  const periods = new Set<BillingPeriodFilter>();
  for (const plan of plans) {
    if (plan.purchaseType === 'Subscription') {
      periods.add(plan.billingPeriod === 'other' ? 'monthly' : plan.billingPeriod);
    }
  }
  return (['monthly', 'yearly'] as const).filter((period) => periods.has(period));
}
