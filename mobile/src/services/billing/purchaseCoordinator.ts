import { Platform } from 'react-native';
import {
  deepLinkToSubscriptions,
  getAvailablePurchases,
  restorePurchases,
  type ExpoPurchaseError,
  type Purchase,
} from 'expo-iap';
import {
  restoreGooglePlayPurchase,
  verifyGooglePlayPurchase,
  type GooglePlayVerifyPurchaseResponse,
} from '../../features/licensing/api/billing.api';
import { toApiError } from '../api/problem';
import { classifyPurchaseError, formatBillingFailure, logBillingDiagnostic } from './billingErrorHandler';
import { getAvailablePurchasesSafe, isBillingAvailable } from './googlePlayBillingService';
import {
  findActiveWorkflowForProduct,
  listOpenWorkflowsForMember,
  removeCheckoutWorkflow,
  updateCheckoutWorkflow,
  upsertCheckoutWorkflow,
  type CheckoutWorkflow,
} from './purchaseWorkflowStore';

export type PurchaseUiPhase =
  | 'idle'
  | 'purchasing'
  | 'pending_payment'
  | 'verifying'
  | 'awaiting_acknowledgement'
  | 'success'
  | 'cancelled'
  | 'failed'
  | 'restore_in_progress';

export type PurchaseCoordinatorSnapshot = {
  phase: PurchaseUiPhase;
  activeWorkflow: CheckoutWorkflow | null;
  lastVerify: SafeVerifyDiagnostic | null;
  lastReconcile: SafeReconcileDiagnostic | null;
  pendingPurchaseCount: number;
  message: string | null;
};

export type SafeVerifyDiagnostic = {
  purchaseIntentId: string | null;
  productId: string;
  verificationState: string | null;
  entitlementActive: boolean | null;
  outcome: 'success' | 'pending' | 'rejected' | 'network' | 'error';
  observedAt: string;
};

export type SafeReconcileDiagnostic = {
  availableCount: number;
  verifiedCount: number;
  pendingCount: number;
  failedCount: number;
  /** Purchases on this Google account that are already linked to a different GrowFit account. */
  claimedElsewhereCount?: number;
  observedAt: string;
  message: string | null;
};

type CoordinatorListener = (snapshot: PurchaseCoordinatorSnapshot) => void;

const ANDROID_PACKAGE = 'com.growventur.growfit';

let phase: PurchaseUiPhase = 'idle';
let activeWorkflow: CheckoutWorkflow | null = null;
let lastVerify: SafeVerifyDiagnostic | null = null;
let lastReconcile: SafeReconcileDiagnostic | null = null;
let pendingPurchaseCount = 0;
let message: string | null = null;
let processingTokens = new Set<string>();
const listeners = new Set<CoordinatorListener>();

let getSession: () => { userId: string | null; tenantId: string | null; authenticated: boolean } = () => ({
  userId: null,
  tenantId: null,
  authenticated: false,
});
let onEntitlementChanged: (() => void) | null = null;

export function configurePurchaseCoordinator(options: {
  getSession: () => { userId: string | null; tenantId: string | null; authenticated: boolean };
  onEntitlementChanged?: () => void;
}): void {
  getSession = options.getSession;
  onEntitlementChanged = options.onEntitlementChanged ?? null;
}

export function subscribePurchaseCoordinator(listener: CoordinatorListener): () => void {
  listeners.add(listener);
  listener(getPurchaseCoordinatorSnapshot());
  return () => {
    listeners.delete(listener);
  };
}

export function getPurchaseCoordinatorSnapshot(): PurchaseCoordinatorSnapshot {
  return {
    phase,
    activeWorkflow,
    lastVerify,
    lastReconcile,
    pendingPurchaseCount,
    message,
  };
}

export async function handlePurchaseUpdate(purchase: Purchase): Promise<void> {
  if (Platform.OS !== 'android') {
    return;
  }

  const productId = purchase.productId?.trim();
  const purchaseToken = purchase.purchaseToken?.trim();
  if (!productId || !purchaseToken) {
    logBillingDiagnostic('coordinator.missingPurchaseFields', {
      hasProductId: Boolean(productId),
      hasToken: Boolean(purchaseToken),
    });
    return;
  }

  const tokenKey = `${productId}:${purchaseToken.slice(0, 8)}`;
  if (processingTokens.has(tokenKey)) {
    logBillingDiagnostic('coordinator.duplicateCallback', { productId });
    return;
  }
  processingTokens.add(tokenKey);

  try {
    const session = getSession();
    if (!session.authenticated || !session.userId) {
      setState({
        phase: 'failed',
        message: 'Sign in again to finish verifying your purchase. Your purchase is saved on this device.',
      });
      return;
    }

    const workflow = await findActiveWorkflowForProduct(productId, session.userId);
    if (!workflow) {
      logBillingDiagnostic('coordinator.noWorkflow', { productId });
      await restoreSinglePurchase(productId, purchaseToken);
      return;
    }

    if (workflow.memberUserId !== session.userId) {
      logBillingDiagnostic('coordinator.memberMismatch', { productId });
      setState({
        phase: 'failed',
        message: 'This purchase belongs to a different account and cannot be claimed here.',
        activeWorkflow: workflow,
      });
      return;
    }

    activeWorkflow = workflow;
    const purchaseState = String(purchase.purchaseState ?? 'unknown').toLowerCase();
    if (purchaseState === 'pending') {
      await verifyWithWorkflow(workflow, productId, purchaseToken, true);
      return;
    }

    await verifyWithWorkflow(workflow, productId, purchaseToken, false);
  } finally {
    processingTokens.delete(tokenKey);
  }
}

export async function handlePurchaseError(error: ExpoPurchaseError): Promise<void> {
  const classification = classifyPurchaseError(error);
  logBillingDiagnostic('coordinator.purchaseError', {
    classification,
    code: String(error.code ?? 'unknown'),
  });

  if (classification === 'cancelled') {
    if (activeWorkflow) {
      await updateCheckoutWorkflow(activeWorkflow.purchaseIntentId, {
        status: 'cancelled',
        lastErrorCode: 'user_cancelled',
        lastMessage: 'Purchase cancelled',
      });
    }
    setState({
      phase: 'cancelled',
      message: null,
      activeWorkflow: activeWorkflow ? { ...activeWorkflow, status: 'cancelled' } : null,
    });
    return;
  }

  setState({
    phase: 'failed',
    message: formatBillingFailure(error),
  });
}

let reconcileInFlight: Promise<SafeReconcileDiagnostic> | null = null;

/** Not async: an async wrapper would allocate a new Promise per caller and defeat single-flight. */
export function reconcileOutstandingPurchases(): Promise<SafeReconcileDiagnostic> {
  // AppProviders and the billing AppState hook both resume-reconcile — share one in-flight run.
  if (reconcileInFlight) {
    return reconcileInFlight;
  }

  reconcileInFlight = runReconcileOutstandingPurchases().finally(() => {
    reconcileInFlight = null;
  });
  return reconcileInFlight;
}

async function runReconcileOutstandingPurchases(): Promise<SafeReconcileDiagnostic> {
  const session = getSession();
  const empty: SafeReconcileDiagnostic = {
    availableCount: 0,
    verifiedCount: 0,
    pendingCount: 0,
    failedCount: 0,
    observedAt: new Date().toISOString(),
    message: session.authenticated ? null : 'Not authenticated',
  };

  if (Platform.OS !== 'android' || !session.authenticated || !session.userId || !isBillingAvailable()) {
    lastReconcile = empty;
    emit();
    return empty;
  }

  setState({ phase: phase === 'idle' || phase === 'success' || phase === 'cancelled' || phase === 'failed' ? 'restore_in_progress' : phase, message: null });

  let availableCount = 0;
  let verifiedCount = 0;
  let pendingCount = 0;
  let failedCount = 0;
  let claimedElsewhereCount = 0;

  try {
    const purchases = await getAvailablePurchases();
    const list = Array.isArray(purchases) ? purchases : [];
    availableCount = list.length;
    pendingPurchaseCount = list.filter((item) => String(item.purchaseState).toLowerCase() === 'pending').length;

    for (const purchase of list) {
      const productId = purchase.productId?.trim();
      const purchaseToken = purchase.purchaseToken?.trim();
      if (!productId || !purchaseToken) {
        continue;
      }

      const workflow = await findActiveWorkflowForProduct(productId, session.userId);
      try {
        if (workflow && workflow.memberUserId === session.userId) {
          const outcome = await verifyWithWorkflow(workflow, productId, purchaseToken, String(purchase.purchaseState).toLowerCase() === 'pending');
          if (outcome === 'pending') {
            pendingCount += 1;
          } else if (outcome === 'success') {
            verifiedCount += 1;
          } else if (outcome === 'network') {
            failedCount += 1;
          } else {
            failedCount += 1;
          }
        } else {
          const restored = await restoreSinglePurchase(productId, purchaseToken);
          if (restored === 'pending') {
            pendingCount += 1;
          } else if (restored === 'success') {
            verifiedCount += 1;
          } else if (restored === 'claimed') {
            claimedElsewhereCount += 1;
          } else if (restored !== 'skipped') {
            failedCount += 1;
          }
        }
      } catch {
        failedCount += 1;
      }
    }

    const open = await listOpenWorkflowsForMember(session.userId);
    if (open.some((item) => item.status === 'pending_payment' || item.status === 'failed_retryable')) {
      setState({
        phase: open.some((item) => item.status === 'pending_payment') ? 'pending_payment' : 'failed',
        message: open.some((item) => item.status === 'pending_payment')
          ? 'Payment is still pending. GrowFit will finish activation when Google confirms payment.'
          : 'Purchase verification could not finish. Tap Restore purchases to retry.',
        activeWorkflow: open[0] ?? null,
      });
    } else if (phase === 'restore_in_progress') {
      setState({ phase: 'idle', message: null });
    }
  } catch (error) {
    failedCount += 1;
    setState({
      phase: 'failed',
      message: formatBillingFailure(error),
    });
  }

  lastReconcile = {
    availableCount,
    verifiedCount,
    pendingCount,
    failedCount,
    claimedElsewhereCount,
    observedAt: new Date().toISOString(),
    message: null,
  };
  emit();
  return lastReconcile;
}

export async function restorePurchasesForCurrentUser(): Promise<SafeReconcileDiagnostic> {
  if (Platform.OS !== 'android') {
    const skipped: SafeReconcileDiagnostic = {
      availableCount: 0,
      verifiedCount: 0,
      pendingCount: 0,
      failedCount: 0,
      observedAt: new Date().toISOString(),
      message: 'Restore is only available on Android.',
    };
    lastReconcile = skipped;
    emit();
    return skipped;
  }

  setState({ phase: 'restore_in_progress', message: null });
  try {
    await restorePurchases();
  } catch (error) {
    logBillingDiagnostic('coordinator.restorePurchasesNative', { message: formatBillingFailure(error) });
  }
  const result = await reconcileOutstandingPurchases();
  if ((result.claimedElsewhereCount ?? 0) > 0 && result.verifiedCount === 0 && result.failedCount === 0) {
    setState({
      phase: 'idle',
      message: 'The subscription on this Google Play account is already linked to another GrowFit account. Sign in with that account to use it.',
    });
  }
  return result;
}

export async function openSubscriptionManagement(skuAndroid?: string | null): Promise<void> {
  if (Platform.OS !== 'android') {
    return;
  }
  await deepLinkToSubscriptions({
    skuAndroid: skuAndroid ?? undefined,
    packageNameAndroid: ANDROID_PACKAGE,
  });
}

export function markCheckoutStarted(workflow: CheckoutWorkflow): void {
  activeWorkflow = workflow;
  setState({
    phase: 'purchasing',
    activeWorkflow: workflow,
    message: null,
  });
}

export function resetPurchaseUi(): void {
  setState({
    phase: 'idle',
    message: null,
  });
}

async function verifyWithWorkflow(
  workflow: CheckoutWorkflow,
  productId: string,
  purchaseToken: string,
  clientPending: boolean,
): Promise<'success' | 'pending' | 'rejected' | 'network' | 'error'> {
  activeWorkflow = workflow;
  setState({
    phase: 'verifying',
    activeWorkflow: workflow,
    message: clientPending ? 'Payment is pending confirmation…' : 'Verifying purchase…',
  });
  await updateCheckoutWorkflow(workflow.purchaseIntentId, { status: 'verifying' });

  try {
    const response = await verifyGooglePlayPurchase({
      purchaseIntentId: workflow.purchaseIntentId,
      productId,
      purchaseToken,
    });
    return await applyVerifySuccess(workflow, productId, response);
  } catch (error) {
    return applyVerifyFailure(workflow, productId, error);
  }
}

async function restoreSinglePurchase(
  productId: string,
  purchaseToken: string,
): Promise<'success' | 'pending' | 'rejected' | 'network' | 'error' | 'skipped' | 'claimed'> {
  const session = getSession();
  if (!session.userId) {
    return 'skipped';
  }

  setState({ phase: 'verifying', message: 'Reconciling purchase…' });
  try {
    const response = await restoreGooglePlayPurchase({ productId, purchaseToken });
    if (response.purchaseIntentId) {
      await upsertCheckoutWorkflow({
        purchaseIntentId: response.purchaseIntentId,
        planId: response.planId,
        planCode: response.planCode,
        productId,
        basePlanId: null,
        purchaseType: response.purchaseType,
        memberUserId: session.userId,
        tenantId: session.tenantId ?? '',
        status: response.entitlementActive ? 'completed' : 'awaiting_acknowledgement',
        lastErrorCode: null,
        lastMessage: null,
        updatedAt: new Date().toISOString(),
      });
    }
    return await applyVerifySuccess(
      {
        purchaseIntentId: response.purchaseIntentId ?? 'restore',
        planId: response.planId,
        planCode: response.planCode,
        productId,
        basePlanId: null,
        purchaseType: response.purchaseType,
        memberUserId: session.userId,
        tenantId: session.tenantId ?? '',
        status: 'verifying',
        lastErrorCode: null,
        lastMessage: null,
        updatedAt: new Date().toISOString(),
      },
      productId,
      response,
    );
  } catch (error) {
    // The Google account may own a subscription that another GrowFit user already claimed.
    // That is not an error for this (fresh) user, so do not surface it as a failed purchase.
    if (toApiError(error).problem?.code === 'billing.token_claimed') {
      logBillingDiagnostic('coordinator.restoreClaimedElsewhere', { productId });
      setState({ phase: 'idle', message: null });
      return 'claimed';
    }
    return applyVerifyFailure(
      {
        purchaseIntentId: 'restore',
        planId: '',
        planCode: '',
        productId,
        basePlanId: null,
        purchaseType: '',
        memberUserId: session.userId,
        tenantId: session.tenantId ?? '',
        status: 'verifying',
        lastErrorCode: null,
        lastMessage: null,
        updatedAt: new Date().toISOString(),
      },
      productId,
      error,
    );
  }
}

async function applyVerifySuccess(
  workflow: CheckoutWorkflow,
  productId: string,
  response: GooglePlayVerifyPurchaseResponse,
): Promise<'success'> {
  // Backend Hangfire owns Google Play acknowledge/consume. Do not call finishTransaction on Android.
  const verificationState = String(response.verificationState ?? '');
  const awaitingAck = /acknowledgementpending/i.test(verificationState);
  const nextStatus = response.entitlementActive
    ? (awaitingAck ? 'awaiting_acknowledgement' : 'completed')
    : 'awaiting_acknowledgement';

  if (workflow.purchaseIntentId !== 'restore') {
    await updateCheckoutWorkflow(workflow.purchaseIntentId, {
      status: nextStatus,
      lastErrorCode: null,
      lastMessage: null,
    });
  }

  lastVerify = {
    purchaseIntentId: response.purchaseIntentId,
    productId,
    verificationState: response.verificationState,
    entitlementActive: response.entitlementActive,
    outcome: 'success',
    observedAt: new Date().toISOString(),
  };

  if (response.entitlementActive && !awaitingAck) {
    if (workflow.purchaseIntentId !== 'restore') {
      await removeCheckoutWorkflow(workflow.purchaseIntentId);
    }
    setState({
      phase: 'success',
      activeWorkflow: null,
      message: `Activated ${response.planCode}.`,
    });
    onEntitlementChanged?.();
  } else if (response.entitlementActive && awaitingAck) {
    setState({
      phase: 'awaiting_acknowledgement',
      activeWorkflow: workflow.purchaseIntentId === 'restore' ? null : { ...workflow, status: 'awaiting_acknowledgement' },
      message: `Access granted for ${response.planCode}. Finishing store acknowledgement…`,
    });
    onEntitlementChanged?.();
  } else {
    setState({
      phase: 'awaiting_acknowledgement',
      activeWorkflow: workflow,
      message: 'Purchase verified. Finishing store acknowledgement…',
    });
    onEntitlementChanged?.();
  }

  emit();
  return 'success';
}

async function applyVerifyFailure(
  workflow: CheckoutWorkflow,
  productId: string,
  error: unknown,
): Promise<'success' | 'pending' | 'rejected' | 'network' | 'error'> {
  const apiError = toApiError(error);
  const code = apiError.problem?.code ?? null;

  if (code === 'billing.purchase_pending') {
    if (workflow.purchaseIntentId !== 'restore') {
      await updateCheckoutWorkflow(workflow.purchaseIntentId, {
        status: 'pending_payment',
        lastErrorCode: code,
        lastMessage: apiError.message,
      });
    }
    lastVerify = {
      purchaseIntentId: workflow.purchaseIntentId === 'restore' ? null : workflow.purchaseIntentId,
      productId,
      verificationState: 'Pending',
      entitlementActive: false,
      outcome: 'pending',
      observedAt: new Date().toISOString(),
    };
    setState({
      phase: 'pending_payment',
      activeWorkflow: workflow.purchaseIntentId === 'restore' ? null : { ...workflow, status: 'pending_payment' },
      message: 'Payment is pending. Access activates after Google confirms the payment.',
    });
    return 'pending';
  }

  if (apiError.offline) {
    if (workflow.purchaseIntentId !== 'restore') {
      await updateCheckoutWorkflow(workflow.purchaseIntentId, {
        status: 'failed_retryable',
        lastErrorCode: 'network',
        lastMessage: apiError.message,
      });
    }
    lastVerify = {
      purchaseIntentId: workflow.purchaseIntentId === 'restore' ? null : workflow.purchaseIntentId,
      productId,
      verificationState: null,
      entitlementActive: null,
      outcome: 'network',
      observedAt: new Date().toISOString(),
    };
    setState({
      phase: 'failed',
      activeWorkflow: workflow.purchaseIntentId === 'restore' ? activeWorkflow : { ...workflow, status: 'failed_retryable' },
      message: 'Could not reach GrowFit to verify the purchase. Tap Restore purchases when you are back online.',
    });
    return 'network';
  }

  // Duplicate Google callbacks can race on the server after entitlement is already assigned.
  if (apiError.status === 409) {
    try {
      onEntitlementChanged?.();
    } catch {
      // ignore refresh errors; still treat as soft success below
    }
    if (workflow.purchaseIntentId !== 'restore') {
      await updateCheckoutWorkflow(workflow.purchaseIntentId, {
        status: 'completed',
        lastErrorCode: null,
        lastMessage: 'Purchase already applied.',
      });
    }
    lastVerify = {
      purchaseIntentId: workflow.purchaseIntentId === 'restore' ? null : workflow.purchaseIntentId,
      productId,
      verificationState: 'Verified',
      entitlementActive: true,
      outcome: 'success',
      observedAt: new Date().toISOString(),
    };
    setState({
      phase: 'success',
      activeWorkflow: null,
      message: 'Purchase complete. Your plan is active.',
    });
    emit();
    return 'success';
  }

  if (workflow.purchaseIntentId !== 'restore') {
    await updateCheckoutWorkflow(workflow.purchaseIntentId, {
      status: 'failed',
      lastErrorCode: code,
      lastMessage: apiError.message,
    });
  }

  lastVerify = {
    purchaseIntentId: workflow.purchaseIntentId === 'restore' ? null : workflow.purchaseIntentId,
    productId,
    verificationState: null,
    entitlementActive: false,
    outcome: 'rejected',
    observedAt: new Date().toISOString(),
  };
  setState({
    phase: 'failed',
    message: apiError.message || 'Purchase verification failed.',
  });
  return code ? 'rejected' : 'error';
}

function setState(patch: Partial<PurchaseCoordinatorSnapshot>): void {
  if (patch.phase !== undefined) {
    phase = patch.phase;
  }
  if (patch.activeWorkflow !== undefined) {
    activeWorkflow = patch.activeWorkflow;
  }
  if (patch.message !== undefined) {
    message = patch.message;
  }
  if (patch.lastVerify !== undefined) {
    lastVerify = patch.lastVerify;
  }
  if (patch.lastReconcile !== undefined) {
    lastReconcile = patch.lastReconcile;
  }
  if (patch.pendingPurchaseCount !== undefined) {
    pendingPurchaseCount = patch.pendingPurchaseCount;
  }
  emit();
}

function emit(): void {
  const snapshot = getPurchaseCoordinatorSnapshot();
  for (const listener of listeners) {
    listener(snapshot);
  }
}

/** Expose owned-purchase count for diagnostics without tokens. */
export async function refreshPendingPurchaseCount(): Promise<number> {
  try {
    const safe = await getAvailablePurchasesSafe();
    pendingPurchaseCount = safe.filter((item) => item.purchaseState.toLowerCase() === 'pending').length;
    emit();
    return pendingPurchaseCount;
  } catch {
    return pendingPurchaseCount;
  }
}
