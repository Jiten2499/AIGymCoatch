import { beforeEach, describe, expect, it, jest } from '@jest/globals';
import { Platform } from 'react-native';
import { memorySecretDriver, setSecretDriver } from '../storage/secretDriver';
import { ApiError } from '../api/problem';
import {
  configurePurchaseCoordinator,
  getPurchaseCoordinatorSnapshot,
  handlePurchaseError,
  handlePurchaseUpdate,
  resetPurchaseUi,
} from './purchaseCoordinator';
import { upsertCheckoutWorkflow } from './purchaseWorkflowStore';

const mockVerifyGooglePlayPurchase = jest.fn(async (_input: unknown) => ({
  purchaseId: 'purchase-1',
  planId: 'plan-1',
  planCode: 'PRO',
  purchaseType: 'Subscription',
  verificationState: 'Verified',
  googlePurchaseState: 'PURCHASED',
  googleSubscriptionState: 'ACTIVE',
  expiresAt: null,
  entitlementActive: true,
  subscriptionId: 'sub-1',
  purchaseIntentId: 'intent-1',
}));
const mockRestoreGooglePlayPurchase = jest.fn(async (_input: unknown) => ({
  purchaseId: 'purchase-1',
  planId: 'plan-1',
  planCode: 'PRO',
  purchaseType: 'Subscription',
  verificationState: 'Verified',
  googlePurchaseState: 'PURCHASED',
  googleSubscriptionState: 'ACTIVE',
  expiresAt: null,
  entitlementActive: true,
  subscriptionId: 'sub-1',
  purchaseIntentId: 'intent-1',
}));

jest.mock('../../features/licensing/api/billing.api', () => ({
  verifyGooglePlayPurchase: (input: unknown) => mockVerifyGooglePlayPurchase(input),
  restoreGooglePlayPurchase: (input: unknown) => mockRestoreGooglePlayPurchase(input),
}));

describe('purchaseCoordinator', () => {
  beforeEach(async () => {
    Object.defineProperty(Platform, 'OS', { configurable: true, get: () => 'android' });
    setSecretDriver(memorySecretDriver());
    mockVerifyGooglePlayPurchase.mockReset();
    mockRestoreGooglePlayPurchase.mockReset();
    mockVerifyGooglePlayPurchase.mockImplementation(async () => ({
      purchaseId: 'purchase-1',
      planId: 'plan-1',
      planCode: 'PRO',
      purchaseType: 'Subscription',
      verificationState: 'Verified',
      googlePurchaseState: 'PURCHASED',
      googleSubscriptionState: 'ACTIVE',
      expiresAt: null,
      entitlementActive: true,
      subscriptionId: 'sub-1',
      purchaseIntentId: 'intent-1',
    }));
    resetPurchaseUi();
    configurePurchaseCoordinator({
      getSession: () => ({ userId: 'user-1', tenantId: 'tenant-1', authenticated: true }),
    });
    await upsertCheckoutWorkflow({
      purchaseIntentId: 'intent-1',
      planId: 'plan-1',
      planCode: 'PRO',
      productId: 'growfit_pro',
      basePlanId: 'monthly',
      purchaseType: 'Subscription',
      memberUserId: 'user-1',
      tenantId: 'tenant-1',
      status: 'checkout_launched',
      lastErrorCode: null,
      lastMessage: null,
      updatedAt: new Date().toISOString(),
    });
  });

  it('verifies purchases through the backend before reporting success', async () => {
    await handlePurchaseUpdate({
      productId: 'growfit_pro',
      purchaseToken: 'token-abc',
      purchaseState: 'purchased',
    } as never);

    expect(mockVerifyGooglePlayPurchase).toHaveBeenCalledWith({
      purchaseIntentId: 'intent-1',
      productId: 'growfit_pro',
      purchaseToken: 'token-abc',
    });
    expect(getPurchaseCoordinatorSnapshot().phase).toBe('success');
  });

  it('keeps pending payments recoverable without granting access', async () => {
    mockVerifyGooglePlayPurchase.mockImplementation(async () => {
      throw new ApiError('The purchase is still pending and cannot activate access yet.', 400, {
        detail: 'The purchase is still pending and cannot activate access yet.',
        code: 'billing.purchase_pending',
      });
    });

    await handlePurchaseUpdate({
      productId: 'growfit_pro',
      purchaseToken: 'token-pending',
      purchaseState: 'pending',
    } as never);

    const snapshot = getPurchaseCoordinatorSnapshot();
    expect(snapshot.phase).toBe('pending_payment');
    expect(snapshot.activeWorkflow?.status).toBe('pending_payment');
  });

  it('does not show a failure when the Google purchase is linked to another GrowFit account', async () => {
    mockRestoreGooglePlayPurchase.mockImplementation(async () => {
      throw new ApiError('That purchase token is already linked to another account.', 409, {
        detail: 'That purchase token is already linked to another account.',
        code: 'billing.token_claimed',
      });
    });

    await handlePurchaseUpdate({
      productId: 'growfit_other',
      purchaseToken: 'token-claimed',
      purchaseState: 'purchased',
    } as never);

    const snapshot = getPurchaseCoordinatorSnapshot();
    expect(mockRestoreGooglePlayPurchase).toHaveBeenCalledTimes(1);
    expect(snapshot.phase).toBe('idle');
    expect(snapshot.message).toBeNull();
  });

  it('treats user cancellation as cancelled, not failed payment', async () => {
    await handlePurchaseError({
      code: 'user-cancelled',
      message: 'cancelled',
    } as never);
    expect(getPurchaseCoordinatorSnapshot().phase).toBe('cancelled');
  });

  it('retains retryable state when verification is offline', async () => {
    mockVerifyGooglePlayPurchase.mockImplementation(async () => {
      throw new ApiError('Network request failed', 0, null, true);
    });

    await handlePurchaseUpdate({
      productId: 'growfit_pro',
      purchaseToken: 'token-offline',
      purchaseState: 'purchased',
    } as never);

    expect(getPurchaseCoordinatorSnapshot().phase).toBe('failed');
    expect(getPurchaseCoordinatorSnapshot().activeWorkflow?.status).toBe('failed_retryable');
  });
});
