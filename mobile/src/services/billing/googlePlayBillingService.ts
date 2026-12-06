import { AppState, Platform, type AppStateStatus, type NativeEventSubscription } from 'react-native';
import {
  endConnection,
  getAvailablePurchases,
  initConnection,
  purchaseErrorListener,
  purchaseUpdatedListener,
  type Purchase,
} from 'expo-iap';
import { formatBillingFailure, logBillingDiagnostic, toSafePurchaseError } from './billingErrorHandler';
import { explainProductQueryFailure, mapPlansToPlaySkus, queryMappedPlayProducts } from './billingProductService';
import type {
  BillingConnectionState,
  BillingDiagnosticSnapshot,
  BillingListeners,
  BillingLocalizedProduct,
  MappedPlaySku,
  SafePurchaseDiagnostic,
  SafePurchaseErrorDiagnostic,
} from './billingTypes';
import type { PersonalPlanCard } from '../../features/licensing/api/licenses.api';

type ListenerHandle = { remove: () => void };

let connectionState: BillingConnectionState = 'idle';
let initializing: Promise<boolean> | null = null;
let purchaseUpdateSub: ListenerHandle | null = null;
let purchaseErrorSub: ListenerHandle | null = null;
let appStateSub: NativeEventSubscription | null = null;
let lastError: string | null = null;
let lastPurchaseEvent: SafePurchaseDiagnostic | null = null;
let lastPurchaseError: SafePurchaseErrorDiagnostic | null = null;
let cachedProducts: BillingLocalizedProduct[] = [];
let cachedMappings: MappedPlaySku[] = [];
let externalListeners: BillingListeners = {};

export function getBillingConnectionState(): BillingConnectionState {
  return connectionState;
}

export function isBillingAvailable(): boolean {
  return Platform.OS === 'android' && connectionState === 'connected';
}

export function setBillingListeners(listeners: BillingListeners): void {
  externalListeners = listeners;
  if (Platform.OS !== 'android' || connectionState === 'unavailable') {
    return;
  }
  try {
    ensureListeners();
  } catch (error) {
    markNativeUnavailable(error);
  }
}

export async function initializeBilling(listeners: BillingListeners = {}): Promise<boolean> {
  if (listeners.onPurchase || listeners.onPurchaseError) {
    externalListeners = { ...externalListeners, ...listeners };
  }
  if (Platform.OS !== 'android') {
    connectionState = 'unavailable';
    lastError = 'Google Play Billing is only available on Android.';
    return false;
  }
  if (connectionState === 'unavailable') {
    return false;
  }
  if (connectionState === 'connected') {
    try {
      ensureListeners();
      ensureAppStateHook();
      return true;
    } catch (error) {
      markNativeUnavailable(error);
      return false;
    }
  }
  if (initializing) {
    return initializing;
  }

  connectionState = 'connecting';
  initializing = (async () => {
    try {
      ensureListeners();
      const connected = await initConnection();
      connectionState = connected ? 'connected' : 'error';
      lastError = connected ? null : 'Billing connection returned false.';
      ensureAppStateHook();
      if (connected) {
        await refreshOwnedPurchases();
      }
      logBillingDiagnostic('initializeBilling', { connected, connectionState });
      return connected;
    } catch (error) {
      if (isMissingExpoIapNative(error)) {
        markNativeUnavailable(error);
        return false;
      }
      connectionState = 'error';
      lastError = formatBillingFailure(error);
      logBillingDiagnostic('initializeBilling:error', { message: lastError });
      return false;
    } finally {
      initializing = null;
    }
  })();

  return initializing;
}

export async function disconnectBilling(): Promise<void> {
  purchaseUpdateSub?.remove();
  purchaseErrorSub?.remove();
  purchaseUpdateSub = null;
  purchaseErrorSub = null;
  appStateSub?.remove();
  appStateSub = null;
  if (Platform.OS === 'android' && connectionState === 'connected') {
    try {
      await endConnection();
    } catch (error) {
      logBillingDiagnostic('disconnectBilling:error', { message: formatBillingFailure(error) });
    }
  }
  connectionState = 'idle';
}

export async function getOneTimeProducts(skus: readonly string[]): Promise<BillingLocalizedProduct[]> {
  await ensureConnected();
  const mapped = skus.map((productId) => ({ planId: '', planCode: '', productId, kind: 'in-app' as const, basePlanId: null }));
  return queryMappedPlayProducts(mapped);
}

export async function getSubscriptionProducts(skus: readonly string[]): Promise<BillingLocalizedProduct[]> {
  await ensureConnected();
  const mapped = skus.map((productId) => ({ planId: '', planCode: '', productId, kind: 'subs' as const, basePlanId: null }));
  return queryMappedPlayProducts(mapped);
}

export async function getAvailablePurchasesSafe(): Promise<SafePurchaseDiagnostic[]> {
  await ensureConnected();
  const purchases = await getAvailablePurchases();
  const list = Array.isArray(purchases) ? purchases : [];
  return list.map(toSafePurchase);
}

export async function syncCatalogueProducts(plans: readonly PersonalPlanCard[]): Promise<BillingLocalizedProduct[]> {
  const mappings = mapPlansToPlaySkus(plans);
  cachedMappings = mappings;
  if (mappings.length === 0) {
    cachedProducts = [];
    return [];
  }
  await ensureConnected();
  try {
    cachedProducts = await queryMappedPlayProducts(mappings);
    lastError = null;
    return cachedProducts;
  } catch (error) {
    lastError = explainProductQueryFailure(error);
    throw error;
  }
}

export function getCachedBillingProducts(): readonly BillingLocalizedProduct[] {
  return cachedProducts;
}

export function getBillingDiagnosticSnapshot(): BillingDiagnosticSnapshot {
  // Lazy require avoids a module cycle with purchaseCoordinator.
  // eslint-disable-next-line @typescript-eslint/no-require-imports
  const { getPurchaseCoordinatorSnapshot } = require('./purchaseCoordinator') as typeof import('./purchaseCoordinator');
  // eslint-disable-next-line @typescript-eslint/no-require-imports
  const { getCheckoutWorkflowSnapshot } = require('./purchaseWorkflowStore') as typeof import('./purchaseWorkflowStore');
  const checkout = getPurchaseCoordinatorSnapshot();
  const workflows = getCheckoutWorkflowSnapshot();
  const active = checkout.activeWorkflow
    ?? workflows.find((item) => item.status !== 'completed' && item.status !== 'cancelled' && item.status !== 'failed')
    ?? null;
  return {
    connectionState,
    billingAvailable: isBillingAvailable(),
    platformSupported: Platform.OS === 'android',
    mappedOneTimeCount: cachedMappings.filter((item) => item.kind === 'in-app').length,
    mappedSubscriptionCount: cachedMappings.filter((item) => item.kind === 'subs').length,
    queriedOneTimeCount: cachedProducts.filter((item) => item.kind === 'in-app').length,
    queriedSubscriptionCount: cachedProducts.filter((item) => item.kind === 'subs').length,
    products: cachedProducts,
    lastError,
    lastPurchaseEvent,
    lastPurchaseError,
    checkoutPhase: checkout.phase,
    checkoutWorkflowStatus: active?.status ?? null,
    purchaseIntentId: active?.purchaseIntentId ?? null,
    lastVerifyOutcome: checkout.lastVerify?.outcome ?? null,
    lastVerifyState: checkout.lastVerify?.verificationState ?? null,
    pendingPurchaseCount: checkout.pendingPurchaseCount,
    lastReconcileSummary: checkout.lastReconcile
      ? `available=${checkout.lastReconcile.availableCount} verified=${checkout.lastReconcile.verifiedCount} pending=${checkout.lastReconcile.pendingCount} failed=${checkout.lastReconcile.failedCount}`
      : null,
  };
}

async function ensureConnected(): Promise<void> {
  if (connectionState === 'connected') {
    return;
  }
  const connected = await initializeBilling(externalListeners);
  if (!connected) {
    throw new Error(lastError ?? 'Billing is not connected.');
  }
}

function ensureListeners(): void {
  if (purchaseUpdateSub || purchaseErrorSub || Platform.OS !== 'android' || connectionState === 'unavailable') {
    return;
  }
  purchaseUpdateSub = purchaseUpdatedListener((purchase) => {
    lastPurchaseEvent = toSafePurchase(purchase);
    logBillingDiagnostic('purchaseUpdated', lastPurchaseEvent);
    externalListeners.onPurchase?.(purchase);
  });
  purchaseErrorSub = purchaseErrorListener((error) => {
    lastPurchaseError = toSafePurchaseError(error);
    logBillingDiagnostic('purchaseError', lastPurchaseError);
    externalListeners.onPurchaseError?.(error);
  });
}

function isMissingExpoIapNative(error: unknown): boolean {
  const message = formatBillingFailure(error);
  return /cannot find native module ['"]?ExpoIap['"]?/i.test(message)
    || /ExpoIap.*unavailable/i.test(message)
    || /native module ExpoIap/i.test(message);
}

function markNativeUnavailable(error: unknown): void {
  connectionState = 'unavailable';
  lastError = 'Google Play Billing requires a GrowFit development build. Expo Go does not include the ExpoIap native module. Run: npm run android';
  logBillingDiagnostic('initializeBilling:nativeMissing', {
    message: formatBillingFailure(error),
    hint: lastError,
  });
}

function ensureAppStateHook(): void {
  if (appStateSub || Platform.OS !== 'android') {
    return;
  }
  appStateSub = AppState.addEventListener('change', onAppStateChange);
}

function onAppStateChange(next: AppStateStatus): void {
  if (next !== 'active' || connectionState !== 'connected') {
    return;
  }
  // Google recommends querying purchases on resume — pending payments may have completed.
  void reconcileOnForeground();
}

async function refreshOwnedPurchases(): Promise<void> {
  try {
    const purchases = await getAvailablePurchases();
    const list = Array.isArray(purchases) ? purchases : [];
    logBillingDiagnostic('getAvailablePurchases', { count: list.length });
  } catch (error) {
    logBillingDiagnostic('getAvailablePurchases:error', { message: formatBillingFailure(error) });
  }
}

async function reconcileOnForeground(): Promise<void> {
  try {
    await refreshOwnedPurchases();
    // Lazy require avoids a module cycle with purchaseCoordinator.
    // eslint-disable-next-line @typescript-eslint/no-require-imports
    const { reconcileOutstandingPurchases } = require('./purchaseCoordinator') as typeof import('./purchaseCoordinator');
    await reconcileOutstandingPurchases();
  } catch (error) {
    logBillingDiagnostic('reconcileOnForeground:error', { message: formatBillingFailure(error) });
  }
}

function toSafePurchase(purchase: Purchase): SafePurchaseDiagnostic {
  return {
    productId: purchase.productId || 'unknown',
    purchaseState: String(purchase.purchaseState ?? 'unknown'),
    platform: String(purchase.store ?? Platform.OS),
    observedAt: new Date().toISOString(),
  };
}
