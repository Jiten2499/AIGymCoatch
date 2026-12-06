import { apiClient } from '../../../services/api/client';

export type GooglePlayPurchaseIntentResponse = {
  purchaseIntentId: string;
  planId: string;
  planCode: string;
  productId: string;
  purchaseType: string;
  expiresAt: string;
  status: string;
};

export type GooglePlayVerifyPurchaseResponse = {
  purchaseId: string;
  planId: string;
  planCode: string;
  purchaseType: string;
  verificationState: string;
  googlePurchaseState: string;
  googleSubscriptionState: string | null;
  expiresAt: string | null;
  entitlementActive: boolean;
  subscriptionId: string | null;
  purchaseIntentId: string | null;
};

export async function createGooglePlayPurchaseIntent(planId: string): Promise<GooglePlayPurchaseIntentResponse> {
  const response = await apiClient.post<GooglePlayPurchaseIntentResponse>('/mobile/billing/google-play/intent', {
    planId,
  });
  return response.data;
}

export async function verifyGooglePlayPurchase(input: {
  purchaseIntentId: string;
  productId: string;
  purchaseToken: string;
}): Promise<GooglePlayVerifyPurchaseResponse> {
  const response = await apiClient.post<GooglePlayVerifyPurchaseResponse>('/mobile/billing/google-play/verify', input);
  return response.data;
}

export async function restoreGooglePlayPurchase(input: {
  productId: string;
  purchaseToken: string;
}): Promise<GooglePlayVerifyPurchaseResponse> {
  const response = await apiClient.post<GooglePlayVerifyPurchaseResponse>('/mobile/billing/google-play/restore', input);
  return response.data;
}
