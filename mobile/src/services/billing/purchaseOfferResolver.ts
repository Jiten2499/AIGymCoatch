import type { BillingLocalizedProduct, BillingOfferSummary, MappedPlaySku } from './billingTypes';

export type ResolvedPlayOffer = {
  product: BillingLocalizedProduct;
  offer: BillingOfferSummary | null;
  offerToken: string | null;
  displayPrice: string;
  periodLabel: string | null;
  currency: string | null;
};

/**
 * Resolves Google Play product details for a catalogue mapping.
 * Subscriptions require an exact base-plan match and a single offer token.
 */
export function resolvePlayOfferForPlan(
  products: readonly BillingLocalizedProduct[],
  sku: Pick<MappedPlaySku, 'productId' | 'basePlanId' | 'kind'>,
): ResolvedPlayOffer | null {
  const product = products.find((item) => item.productId === sku.productId && item.kind === sku.kind);
  if (!product) {
    return null;
  }

  if (sku.kind === 'in-app') {
    return {
      product,
      offer: null,
      offerToken: null,
      displayPrice: product.displayPrice,
      periodLabel: product.periodLabel,
      currency: product.currency,
    };
  }

  const offer = matchSubscriptionOffer(product, sku.basePlanId);
  if (!offer?.offerToken) {
    return null;
  }

  return {
    product,
    offer,
    offerToken: offer.offerToken,
    displayPrice: offer.displayPrice,
    periodLabel: offer.periodLabel,
    currency: offer.currency,
  };
}

export function matchSubscriptionOffer(
  product: BillingLocalizedProduct,
  basePlanId: string | null,
): BillingOfferSummary | null {
  const withTokens = product.offers.filter((offer) => Boolean(offer.offerToken));
  if (withTokens.length === 0) {
    return null;
  }

  if (basePlanId) {
    const matches = withTokens.filter((offer) => offer.basePlanId === basePlanId);
    // Multiple offers for the same base plan are ambiguous — do not pick arbitrarily.
    return matches.length === 1 ? matches[0] : null;
  }

  // Without a configured base plan, require exactly one purchasable offer.
  return withTokens.length === 1 ? withTokens[0] : null;
}

export function classifyBillingPeriod(periodLabel: string | null, basePlanId: string | null): 'monthly' | 'yearly' | 'other' {
  const haystack = `${periodLabel ?? ''} ${basePlanId ?? ''}`.toLowerCase();
  if (haystack.includes('year') || haystack.includes('annual') || /p1y|12\s*month/.test(haystack)) {
    return 'yearly';
  }
  if (haystack.includes('month') || /p1m|1\s*month/.test(haystack)) {
    return 'monthly';
  }
  return 'other';
}
