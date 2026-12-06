import type { ExpoPurchaseError, Product, ProductSubscription, Purchase, SubscriptionOffer } from 'expo-iap';

export type BillingConnectionState = 'idle' | 'connecting' | 'connected' | 'unavailable' | 'error';

export type BillingProductKind = 'in-app' | 'subs';

export type MappedPlaySku = {
  planId: string;
  planCode: string;
  productId: string;
  kind: BillingProductKind;
  basePlanId: string | null;
};

export type BillingOfferSummary = {
  id: string;
  basePlanId: string | null;
  displayPrice: string;
  currency: string | null;
  offerToken: string | null;
  periodLabel: string | null;
};

export type BillingLocalizedProduct = {
  productId: string;
  kind: BillingProductKind;
  title: string;
  description: string;
  displayPrice: string;
  currency: string | null;
  periodLabel: string | null;
  offers: BillingOfferSummary[];
  raw: Product | ProductSubscription;
};

export type SafePurchaseDiagnostic = {
  productId: string;
  purchaseState: string;
  platform: string;
  observedAt: string;
};

export type SafePurchaseErrorDiagnostic = {
  code: string;
  message: string;
  observedAt: string;
};

export type BillingDiagnosticSnapshot = {
  connectionState: BillingConnectionState;
  billingAvailable: boolean;
  platformSupported: boolean;
  mappedOneTimeCount: number;
  mappedSubscriptionCount: number;
  queriedOneTimeCount: number;
  queriedSubscriptionCount: number;
  products: BillingLocalizedProduct[];
  lastError: string | null;
  lastPurchaseEvent: SafePurchaseDiagnostic | null;
  lastPurchaseError: SafePurchaseErrorDiagnostic | null;
  checkoutPhase: string | null;
  checkoutWorkflowStatus: string | null;
  purchaseIntentId: string | null;
  lastVerifyOutcome: string | null;
  lastVerifyState: string | null;
  pendingPurchaseCount: number;
  lastReconcileSummary: string | null;
};

export type BillingListeners = {
  onPurchase?: (purchase: Purchase) => void;
  onPurchaseError?: (error: ExpoPurchaseError) => void;
};
