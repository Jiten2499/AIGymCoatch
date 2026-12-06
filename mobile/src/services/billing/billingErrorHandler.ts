import {
  ErrorCode,
  getUserFriendlyErrorMessage,
  isRecoverableError,
  isUserCancelledError,
  type ExpoPurchaseError,
} from 'expo-iap';
import type { SafePurchaseErrorDiagnostic } from './billingTypes';

export function toSafePurchaseError(error: ExpoPurchaseError): SafePurchaseErrorDiagnostic {
  return {
    code: String(error.code ?? 'unknown'),
    message: getUserFriendlyErrorMessage(error) || error.message || 'Billing error',
    observedAt: new Date().toISOString(),
  };
}

export function classifyPurchaseError(error: ExpoPurchaseError): 'cancelled' | 'recoverable' | 'fatal' {
  if (isUserCancelledError(error) || error.code === ErrorCode.UserCancelled) {
    return 'cancelled';
  }
  if (isRecoverableError(error)) {
    return 'recoverable';
  }
  return 'fatal';
}

export function logBillingDiagnostic(scope: string, detail: Record<string, unknown>): void {
  if (typeof __DEV__ === 'undefined' || !__DEV__) {
    return;
  }
  console.info(`[billing:${scope}]`, detail);
}

export function formatBillingFailure(error: unknown): string {
  if (error && typeof error === 'object' && 'message' in error && typeof (error as { message: unknown }).message === 'string') {
    return (error as { message: string }).message;
  }
  return error instanceof Error ? error.message : 'Billing request failed';
}
