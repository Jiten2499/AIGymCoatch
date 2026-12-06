import { beforeEach, describe, expect, it } from '@jest/globals';
import { memorySecretDriver, setSecretDriver } from '../storage/secretDriver';
import {
  findActiveWorkflowForProduct,
  loadCheckoutWorkflows,
  removeCheckoutWorkflow,
  upsertCheckoutWorkflow,
} from './purchaseWorkflowStore';

describe('purchaseWorkflowStore', () => {
  beforeEach(() => {
    setSecretDriver(memorySecretDriver());
  });

  it('persists and restores open workflows without purchase tokens', async () => {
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

    const active = await findActiveWorkflowForProduct('growfit_pro', 'user-1');
    expect(active?.purchaseIntentId).toBe('intent-1');
    expect(JSON.stringify(active)).not.toContain('purchaseToken');

    await removeCheckoutWorkflow('intent-1');
    expect(await findActiveWorkflowForProduct('growfit_pro', 'user-1')).toBeNull();
    expect(await loadCheckoutWorkflows()).toEqual([]);
  });

  it('does not return another member\'s workflow', async () => {
    await upsertCheckoutWorkflow({
      purchaseIntentId: 'intent-1',
      planId: 'plan-1',
      planCode: 'PRO',
      productId: 'growfit_pro',
      basePlanId: null,
      purchaseType: 'OneTime',
      memberUserId: 'user-a',
      tenantId: 'tenant-1',
      status: 'pending_payment',
      lastErrorCode: null,
      lastMessage: null,
      updatedAt: new Date().toISOString(),
    });

    expect(await findActiveWorkflowForProduct('growfit_pro', 'user-b')).toBeNull();
  });
});
