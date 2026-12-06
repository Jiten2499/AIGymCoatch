import { Platform } from 'react-native';
import { requestPurchase } from 'expo-iap';
import {
  createGooglePlayPurchaseIntent,
  type GooglePlayPurchaseIntentResponse,
} from '../../features/licensing/api/billing.api';
import type { PersonalPlanCard } from '../../features/licensing/api/licenses.api';
import { ApiError } from '../api/problem';
import { formatBillingFailure, logBillingDiagnostic } from './billingErrorHandler';
import { mapPlansToPlaySkus } from './billingProductService';
import type { BillingLocalizedProduct } from './billingTypes';
import { getCachedBillingProducts, isBillingAvailable } from './googlePlayBillingService';
import { resolvePlayOfferForPlan } from './purchaseOfferResolver';
import {
  findActiveWorkflowForProduct,
  upsertCheckoutWorkflow,
  updateCheckoutWorkflow,
  type CheckoutWorkflow,
} from './purchaseWorkflowStore';

export type CheckoutLaunchResult =
  | { ok: true; workflow: CheckoutWorkflow; intent: GooglePlayPurchaseIntentResponse }
  | { ok: false; reason: CheckoutBlockedReason; message: string };

export type CheckoutBlockedReason =
  | 'not_android'
  | 'billing_unavailable'
  | 'unauthenticated'
  | 'product_unavailable'
  | 'offer_mismatch'
  | 'already_in_progress'
  | 'intent_failed'
  | 'launch_failed';

let launching = false;

export function isCheckoutLaunchInProgress(): boolean {
  return launching;
}

export async function startPlanCheckout(input: {
  plan: PersonalPlanCard;
  memberUserId: string;
  tenantId: string;
  products?: readonly BillingLocalizedProduct[];
}): Promise<CheckoutLaunchResult> {
  if (Platform.OS !== 'android') {
    return { ok: false, reason: 'not_android', message: 'Google Play Billing is only available on Android.' };
  }
  if (!isBillingAvailable()) {
    return { ok: false, reason: 'billing_unavailable', message: 'Google Play Billing is not connected.' };
  }
  if (!input.memberUserId || !input.tenantId) {
    return { ok: false, reason: 'unauthenticated', message: 'Sign in to purchase a personal plan.' };
  }
  if (launching) {
    return { ok: false, reason: 'already_in_progress', message: 'A purchase is already in progress.' };
  }

  const mapping = mapPlansToPlaySkus([input.plan])[0];
  if (!mapping) {
    return { ok: false, reason: 'product_unavailable', message: 'This plan is not mapped to a Google Play product.' };
  }

  const products = input.products ?? getCachedBillingProducts();
  const resolved = resolvePlayOfferForPlan(products, mapping);
  if (!resolved) {
    return {
      ok: false,
      reason: mapping.kind === 'subs' ? 'offer_mismatch' : 'product_unavailable',
      message: mapping.kind === 'subs'
        ? 'The configured Google Play base plan or offer token could not be matched.'
        : 'Google Play product details are unavailable for this plan.',
    };
  }

  const existing = await findActiveWorkflowForProduct(mapping.productId, input.memberUserId);
  if (existing && (existing.status === 'checkout_launched' || existing.status === 'verifying' || existing.status === 'pending_payment')) {
    return {
      ok: false,
      reason: 'already_in_progress',
      message: existing.status === 'pending_payment'
        ? 'A payment for this product is still pending.'
        : 'A purchase for this product is already in progress.',
    };
  }

  launching = true;
  try {
    const intent = await createGooglePlayPurchaseIntent(input.plan.id);
    const workflow: CheckoutWorkflow = {
      purchaseIntentId: intent.purchaseIntentId,
      planId: intent.planId,
      planCode: intent.planCode,
      productId: intent.productId,
      basePlanId: mapping.basePlanId,
      purchaseType: intent.purchaseType,
      memberUserId: input.memberUserId,
      tenantId: input.tenantId,
      status: 'intent_created',
      lastErrorCode: null,
      lastMessage: null,
      updatedAt: new Date().toISOString(),
    };
    await upsertCheckoutWorkflow(workflow);
    logBillingDiagnostic('checkout.intentCreated', {
      purchaseIntentId: intent.purchaseIntentId,
      productId: intent.productId,
      purchaseType: intent.purchaseType,
    });

    await launchGooglePlayPurchase({
      productId: mapping.productId,
      kind: mapping.kind,
      offerToken: resolved.offerToken,
      obfuscatedAccountId: toGoogleObfuscatedAccountId(input.memberUserId),
    });

    const launched = await updateCheckoutWorkflow(intent.purchaseIntentId, { status: 'checkout_launched' });
    return { ok: true, workflow: launched ?? workflow, intent };
  } catch (error) {
    const message = formatBillingFailure(error);
    logBillingDiagnostic('checkout.launchFailed', { message });
    if (error instanceof ApiError) {
      return { ok: false, reason: 'intent_failed', message: error.message };
    }
    return { ok: false, reason: 'launch_failed', message };
  } finally {
    launching = false;
  }
}

async function launchGooglePlayPurchase(input: {
  productId: string;
  kind: 'in-app' | 'subs';
  offerToken: string | null;
  obfuscatedAccountId: string;
}): Promise<void> {
  if (input.kind === 'subs') {
    if (!input.offerToken) {
      throw new Error('Subscription offer token is required.');
    }
    await requestPurchase({
      request: {
        google: {
          skus: [input.productId],
          subscriptionOffers: [{ sku: input.productId, offerToken: input.offerToken }],
          obfuscatedAccountId: input.obfuscatedAccountId,
        },
      },
      type: 'subs',
    });
    return;
  }

  await requestPurchase({
    request: {
      google: {
        skus: [input.productId],
        obfuscatedAccountId: input.obfuscatedAccountId,
      },
    },
    type: 'in-app',
  });
}

/** Matches backend GooglePlayAccountBinding.ForUser — Guid "N" format, ≤64 chars. */
export function toGoogleObfuscatedAccountId(userId: string): string {
  return userId.replace(/-/g, '').toLowerCase();
}
