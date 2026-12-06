import { beforeEach, describe, expect, it, jest } from '@jest/globals';
import { Platform } from 'react-native';
import { requestPurchase } from 'expo-iap';
import { memorySecretDriver, setSecretDriver } from '../storage/secretDriver';

const mockCreateIntent = jest.fn(async (_planId: string) => ({
  purchaseIntentId: 'intent-1',
  planId: 'plan-1',
  planCode: 'PRO',
  productId: 'growfit_pro',
  purchaseType: 'Subscription',
  expiresAt: new Date().toISOString(),
  status: 'Created',
}));
const mockIsBillingAvailable = jest.fn(() => true);
const mockGetCachedBillingProducts = jest.fn(() => []);

jest.mock('../../features/licensing/api/billing.api', () => ({
  createGooglePlayPurchaseIntent: (planId: string) => mockCreateIntent(planId),
}));

jest.mock('./googlePlayBillingService', () => ({
  isBillingAvailable: () => mockIsBillingAvailable(),
  getCachedBillingProducts: () => mockGetCachedBillingProducts(),
}));

import { startPlanCheckout } from './purchaseCheckoutService';

const subscriptionPlan = {
  id: 'plan-1',
  code: 'PRO',
  name: 'Pro',
  description: null,
  sortOrder: 1,
  badgeText: null,
  recommended: false,
  purchaseType: 'Subscription',
  googlePlayProductId: 'growfit_pro',
  googlePlayBasePlanId: 'monthly',
  validityDays: null,
  price: null,
  currency: null,
  current: false,
  features: [],
};

const monthlyProduct = {
  productId: 'growfit_pro',
  kind: 'subs' as const,
  title: 'Pro',
  description: '',
  displayPrice: '$9.99',
  currency: 'USD',
  periodLabel: '/month',
  offers: [
    {
      id: 'monthly',
      basePlanId: 'monthly',
      displayPrice: '$9.99',
      currency: 'USD',
      offerToken: 'offer-month',
      periodLabel: '/month',
    },
  ],
  raw: {} as never,
};

describe('purchaseCheckoutService', () => {
  beforeEach(() => {
    setSecretDriver(memorySecretDriver());
    mockCreateIntent.mockClear();
    mockCreateIntent.mockImplementation(async () => ({
      purchaseIntentId: 'intent-1',
      planId: 'plan-1',
      planCode: 'PRO',
      productId: 'growfit_pro',
      purchaseType: 'Subscription',
      expiresAt: new Date().toISOString(),
      status: 'Created',
    }));
    mockIsBillingAvailable.mockReturnValue(true);
    Object.defineProperty(Platform, 'OS', { configurable: true, get: () => 'android' });
    jest.mocked(requestPurchase).mockClear();
  });

  it('creates a purchase intent before launching Google Play checkout', async () => {
    const result = await startPlanCheckout({
      plan: subscriptionPlan,
      memberUserId: 'user-1',
      tenantId: 'tenant-1',
      products: [monthlyProduct],
    });

    expect(result.ok).toBe(true);
    expect(mockCreateIntent).toHaveBeenCalledWith('plan-1');
    expect(requestPurchase).toHaveBeenCalledWith({
      request: {
        google: {
          skus: ['growfit_pro'],
          subscriptionOffers: [{ sku: 'growfit_pro', offerToken: 'offer-month' }],
          obfuscatedAccountId: 'user1',
        },
      },
      type: 'subs',
    });
  });

  it('launches one-time products as in-app purchases', async () => {
    mockCreateIntent.mockImplementation(async () => ({
      purchaseIntentId: 'intent-2',
      planId: 'plan-2',
      planCode: 'PASS',
      productId: 'growfit_10day',
      purchaseType: 'OneTime',
      expiresAt: new Date().toISOString(),
      status: 'Created',
    }));

    const result = await startPlanCheckout({
      plan: {
        ...subscriptionPlan,
        id: 'plan-2',
        code: 'PASS',
        purchaseType: 'OneTime',
        googlePlayProductId: 'growfit_10day',
        googlePlayBasePlanId: null,
      },
      memberUserId: 'user-1',
      tenantId: 'tenant-1',
      products: [
        {
          productId: 'growfit_10day',
          kind: 'in-app',
          title: 'Pass',
          description: '',
          displayPrice: '$4.99',
          currency: 'USD',
          periodLabel: null,
          offers: [],
          raw: {} as never,
        },
      ],
    });

    expect(result.ok).toBe(true);
    expect(requestPurchase).toHaveBeenCalledWith({
      request: {
        google: {
          skus: ['growfit_10day'],
          obfuscatedAccountId: 'user1',
        },
      },
      type: 'in-app',
    });
  });

  it('blocks checkout when the subscription offer cannot be matched', async () => {
    const result = await startPlanCheckout({
      plan: { ...subscriptionPlan, googlePlayBasePlanId: 'yearly' },
      memberUserId: 'user-1',
      tenantId: 'tenant-1',
      products: [monthlyProduct],
    });

    expect(result.ok).toBe(false);
    if (!result.ok) {
      expect(result.reason).toBe('offer_mismatch');
    }
    expect(mockCreateIntent).not.toHaveBeenCalled();
    expect(requestPurchase).not.toHaveBeenCalled();
  });
});
