import { beforeEach, describe, expect, it, jest } from '@jest/globals';
import { Platform } from 'react-native';
import { getAvailablePurchases } from 'expo-iap';
import { memorySecretDriver, setSecretDriver } from '../storage/secretDriver';
import {
  configurePurchaseCoordinator,
  reconcileOutstandingPurchases,
  resetPurchaseUi,
} from './purchaseCoordinator';

jest.mock('./googlePlayBillingService', () => ({
  isBillingAvailable: () => true,
  getAvailablePurchasesSafe: jest.fn(async () => []),
}));

describe('purchaseCoordinator reconcile single-flight', () => {
  beforeEach(() => {
    setSecretDriver(memorySecretDriver());
    Object.defineProperty(Platform, 'OS', { configurable: true, get: () => 'android' });
    resetPurchaseUi();
    configurePurchaseCoordinator({
      getSession: () => ({ userId: 'user-1', tenantId: 'tenant-1', authenticated: true }),
    });
    jest.mocked(getAvailablePurchases).mockReset();
  });

  it('shares one in-flight reconciliation across concurrent callers', async () => {
    let release!: () => void;
    const gate = new Promise<void>((resolve) => {
      release = resolve;
    });
    jest.mocked(getAvailablePurchases).mockImplementation(async () => {
      await gate;
      return [];
    });

    const first = reconcileOutstandingPurchases();
    const second = reconcileOutstandingPurchases();
    expect(first).toBe(second);

    release();
    await Promise.all([first, second]);
    expect(getAvailablePurchases).toHaveBeenCalledTimes(1);
  });
});
