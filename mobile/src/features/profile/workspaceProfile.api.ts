import { apiClient } from '../../services/api/client';

export type WorkspaceProfile = {
  firstName: string;
  lastName: string;
  email: string;
  phone: string | null;
  dateOfBirth: string | null;
  gender: string | null;
  address: string | null;
  city: string | null;
  state: string | null;
  postalCode: string | null;
  country: string | null;
  fitnessGoal: string | null;
};

export const workspaceProfileKey = (tenantId: string) => ['workspace-profile', tenantId] as const;

export async function getWorkspaceProfile(signal?: AbortSignal) {
  const response = await apiClient.get<WorkspaceProfile>('/users/me/workspace-profile', { signal });
  return response.data;
}
