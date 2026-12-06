import { getSecretDriver } from '../storage/secretDriver';

export type CheckoutWorkflowStatus =
  | 'intent_created'
  | 'checkout_launched'
  | 'pending_payment'
  | 'verifying'
  | 'awaiting_acknowledgement'
  | 'completed'
  | 'cancelled'
  | 'failed_retryable'
  | 'failed';

export type CheckoutWorkflow = {
  purchaseIntentId: string;
  planId: string;
  planCode: string;
  productId: string;
  basePlanId: string | null;
  purchaseType: 'OneTime' | 'Subscription' | string;
  memberUserId: string;
  tenantId: string;
  status: CheckoutWorkflowStatus;
  lastErrorCode: string | null;
  lastMessage: string | null;
  updatedAt: string;
};

const STORAGE_KEY = 'growfit.billing.checkoutWorkflows';

let memory: CheckoutWorkflow[] = [];

export async function loadCheckoutWorkflows(): Promise<CheckoutWorkflow[]> {
  const raw = await getSecretDriver().get(STORAGE_KEY);
  if (!raw) {
    memory = [];
    return memory;
  }
  try {
    const parsed = JSON.parse(raw) as CheckoutWorkflow[];
    memory = Array.isArray(parsed) ? parsed.filter(isWorkflow) : [];
  } catch {
    memory = [];
  }
  return memory;
}

export async function upsertCheckoutWorkflow(workflow: CheckoutWorkflow): Promise<void> {
  await loadCheckoutWorkflows();
  const next = memory.filter((item) => item.purchaseIntentId !== workflow.purchaseIntentId);
  next.push({ ...workflow, updatedAt: new Date().toISOString() });
  memory = next;
  await persist();
}

export async function updateCheckoutWorkflow(
  purchaseIntentId: string,
  patch: Partial<Pick<CheckoutWorkflow, 'status' | 'lastErrorCode' | 'lastMessage'>>,
): Promise<CheckoutWorkflow | null> {
  await loadCheckoutWorkflows();
  const index = memory.findIndex((item) => item.purchaseIntentId === purchaseIntentId);
  if (index < 0) {
    return null;
  }
  const updated: CheckoutWorkflow = {
    ...memory[index],
    ...patch,
    updatedAt: new Date().toISOString(),
  };
  memory[index] = updated;
  await persist();
  return updated;
}

export async function removeCheckoutWorkflow(purchaseIntentId: string): Promise<void> {
  await loadCheckoutWorkflows();
  memory = memory.filter((item) => item.purchaseIntentId !== purchaseIntentId);
  await persist();
}

export async function clearTerminalCheckoutWorkflows(): Promise<void> {
  await loadCheckoutWorkflows();
  memory = memory.filter((item) => !isTerminalStatus(item.status));
  await persist();
}

export async function findActiveWorkflowForProduct(
  productId: string,
  memberUserId: string,
): Promise<CheckoutWorkflow | null> {
  await loadCheckoutWorkflows();
  const candidates = memory
    .filter(
      (item) =>
        item.productId === productId
        && item.memberUserId === memberUserId
        && !isTerminalStatus(item.status),
    )
    .sort((a, b) => b.updatedAt.localeCompare(a.updatedAt));
  return candidates[0] ?? null;
}

export async function listOpenWorkflowsForMember(memberUserId: string): Promise<CheckoutWorkflow[]> {
  await loadCheckoutWorkflows();
  return memory.filter((item) => item.memberUserId === memberUserId && !isTerminalStatus(item.status));
}

export function getCheckoutWorkflowSnapshot(): CheckoutWorkflow[] {
  return [...memory];
}

export function isTerminalStatus(status: CheckoutWorkflowStatus): boolean {
  return status === 'completed' || status === 'cancelled' || status === 'failed';
}

async function persist(): Promise<void> {
  await getSecretDriver().set(STORAGE_KEY, JSON.stringify(memory));
}

function isWorkflow(value: unknown): value is CheckoutWorkflow {
  if (!value || typeof value !== 'object') {
    return false;
  }
  const item = value as Record<string, unknown>;
  return typeof item.purchaseIntentId === 'string'
    && typeof item.planId === 'string'
    && typeof item.productId === 'string'
    && typeof item.memberUserId === 'string'
    && typeof item.status === 'string';
}
