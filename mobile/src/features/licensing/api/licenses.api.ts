import { apiClient } from '../../../services/api/client';

export type LicensePool = {
  licenseId: string;
  planCode: string;
  status: string;
  startsAt: string;
  expiresAt: string | null;
  baseCapacity: number;
  extraCapacity: number;
  assigned: number;
  available: number;
  usable: boolean;
};

export type LicenseAssignment = {
  id: string;
  userId: string;
  status: string;
  assignedAt: string;
  revokedAt: string | null;
};

export type FeatureFlag = {
  featureCode: string;
  enabled: boolean;
};

export type PersonalPlanCard = {
  id: string;
  code: string;
  name: string;
  description: string | null;
  sortOrder: number;
  badgeText: string | null;
  recommended: boolean;
  purchaseType: string;
  googlePlayProductId: string | null;
  googlePlayBasePlanId: string | null;
  validityDays: number | null;
  price: number | null;
  currency: string | null;
  current: boolean;
  features: { code: string; name: string; description: string | null }[];
};

export async function listPersonalPlans(signal?: AbortSignal): Promise<PersonalPlanCard[]> {
  const response = await apiClient.get<PersonalPlanCard[]>('/mobile/plans/personal', { signal });
  return response.data;
}

export async function selectPersonalPlan(planId: string): Promise<void> {
  await apiClient.post(`/mobile/plans/personal/${planId}/select`);
}

export async function listFeatureFlags(signal?: AbortSignal): Promise<FeatureFlag[]> {
  const response = await apiClient.get<FeatureFlag[]>('/features', { signal });
  return response.data;
}

export async function getLicensePool(signal?: AbortSignal): Promise<LicensePool> {
  const response = await apiClient.get<LicensePool>('/licenses/pool', { signal });
  return response.data;
}

export async function listAssignments(signal?: AbortSignal): Promise<LicenseAssignment[]> {
  const response = await apiClient.get<LicenseAssignment[]>('/licenses/assignments', { signal });
  return response.data;
}

export async function assignLicense(userId: string): Promise<LicenseAssignment> {
  const response = await apiClient.post<LicenseAssignment>('/licenses/assignments', { userId });
  return response.data;
}

export async function revokeAssignment(id: string): Promise<void> {
  await apiClient.post(`/licenses/assignments/${id}/revoke`);
}
