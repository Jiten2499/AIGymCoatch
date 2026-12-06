import { fetchProducts, type Product, type ProductSubscription, type SubscriptionOffer, type SubscriptionPeriod } from 'expo-iap';
import type { PersonalPlanCard } from '../../features/licensing/api/licenses.api';
import { formatBillingFailure, logBillingDiagnostic } from './billingErrorHandler';
import type { BillingLocalizedProduct, BillingOfferSummary, BillingProductKind, MappedPlaySku } from './billingTypes';
import { resolvePlayOfferForPlan } from './purchaseOfferResolver';

export function mapPlansToPlaySkus(plans: readonly PersonalPlanCard[]): MappedPlaySku[] {
  const mapped: MappedPlaySku[] = [];
  for (const plan of plans) {
    const productId = plan.googlePlayProductId?.trim();
    if (!productId || plan.purchaseType === 'Free') {
      continue;
    }
    mapped.push({
      planId: plan.id,
      planCode: plan.code,
      productId,
      kind: plan.purchaseType === 'Subscription' ? 'subs' : 'in-app',
      basePlanId: plan.googlePlayBasePlanId?.trim() || null,
    });
  }
  return mapped;
}

export async function queryMappedPlayProducts(skus: readonly MappedPlaySku[]): Promise<BillingLocalizedProduct[]> {
  const oneTimeIds = unique(skus.filter((item) => item.kind === 'in-app').map((item) => item.productId));
  const subscriptionIds = unique(skus.filter((item) => item.kind === 'subs').map((item) => item.productId));
  const results: BillingLocalizedProduct[] = [];

  if (oneTimeIds.length > 0) {
    const products = await fetchProducts({ skus: oneTimeIds, type: 'in-app' });
    for (const product of asProductList(products)) {
      results.push(localizeProduct(product, 'in-app'));
    }
  }

  if (subscriptionIds.length > 0) {
    const products = await fetchProducts({ skus: subscriptionIds, type: 'subs' });
    for (const product of asSubscriptionList(products)) {
      results.push(localizeProduct(product, 'subs'));
    }
  }

  logBillingDiagnostic('queryMappedPlayProducts', {
    oneTimeRequested: oneTimeIds.length,
    subscriptionRequested: subscriptionIds.length,
    returned: results.length,
  });
  return results;
}

export function findLocalizedProduct(
  products: readonly BillingLocalizedProduct[],
  sku: Pick<MappedPlaySku, 'productId' | 'basePlanId' | 'kind'>,
): BillingLocalizedProduct | null {
  const match = products.find((product) => product.productId === sku.productId && product.kind === sku.kind);
  if (!match) {
    return null;
  }
  if (sku.kind !== 'subs') {
    return match;
  }

  const resolved = resolvePlayOfferForPlan(products, sku);
  if (!resolved) {
    return null;
  }
  return {
    ...match,
    displayPrice: resolved.displayPrice,
    currency: resolved.currency,
    periodLabel: resolved.periodLabel,
  };
}

export function localizeProduct(product: Product | ProductSubscription, kind: BillingProductKind): BillingLocalizedProduct {
  const offers = kind === 'subs' && 'subscriptionOffers' in product
    ? (product.subscriptionOffers ?? []).map(summarizeOffer)
    : [];
  const primaryOffer = offers[0] ?? null;
  return {
    productId: product.id,
    kind,
    title: product.title,
    description: product.description,
    displayPrice: primaryOffer?.displayPrice ?? product.displayPrice,
    currency: primaryOffer?.currency ?? product.currency ?? null,
    periodLabel: primaryOffer?.periodLabel ?? null,
    offers,
    raw: product,
  };
}

function summarizeOffer(offer: SubscriptionOffer): BillingOfferSummary {
  return {
    id: offer.id,
    basePlanId: offer.basePlanIdAndroid ?? null,
    displayPrice: offer.displayPrice,
    currency: offer.currency ?? null,
    offerToken: offer.offerTokenAndroid ?? null,
    periodLabel: formatPeriod(offer.period ?? null),
  };
}

function formatPeriod(period: SubscriptionPeriod | null): string | null {
  if (!period || period.unit === 'unknown') {
    return null;
  }
  const unit = period.value === 1 ? period.unit : `${period.unit}s`;
  return period.value === 1 ? `/${period.unit}` : `/${period.value} ${unit}`;
}

function asProductList(result: Awaited<ReturnType<typeof fetchProducts>>): Product[] {
  return Array.isArray(result) ? (result as Product[]) : [];
}

function asSubscriptionList(result: Awaited<ReturnType<typeof fetchProducts>>): ProductSubscription[] {
  return Array.isArray(result) ? (result as ProductSubscription[]) : [];
}

function unique(values: string[]): string[] {
  return [...new Set(values.filter(Boolean))];
}

export function explainProductQueryFailure(error: unknown): string {
  return formatBillingFailure(error);
}
