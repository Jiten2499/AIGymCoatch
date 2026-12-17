import { listWorkspaces, login as loginRequest, logout as logoutRequest, refreshSession, register as registerRequest, switchWorkspace, type LoginBody, type RegisterBody } from '../../features/auth/api/auth.api';
import { resolveGymEntry } from './trainerWorkspace';
import { clearLastGym, readLastGym, saveLastGym } from './tokenStorage';
import { queryClient } from '../../app/providers/queryClient';
import { useSessionStore } from '../../store/sessionStore';
import { useWorkspaceStore } from '../../store/workspaceStore';
import type { AuthResponse } from '../../types/api';
import { setAuthBridge } from '../api/authBridge';
import { clearSession, readSession, saveSession } from './tokenStorage';

let refreshTask: Promise<string | null> | null = null;

export function registerSessionBridge(): void {
  setAuthBridge({
    getAccessToken: () => useSessionStore.getState().accessToken,
    refresh: refreshAccess,
    onSessionExpired: () => {
      void endSession();
    },
  });
}

export async function signIn(body: LoginBody, signal?: AbortSignal): Promise<void> {
  await applyAuth(await loginRequest(body, signal), { chooseOnLogin: true });
}

export async function signUp(body: RegisterBody, signal?: AbortSignal): Promise<void> {
  await applyAuth(await registerRequest(body, signal), { chooseOnLogin: true });
}

export async function restoreSession(): Promise<void> {
  const stored = await readSession();
  if (!stored) {
    useSessionStore.getState().markAnonymous();
    return;
  }
  useSessionStore.setState({
    accessToken: stored.accessToken,
    refreshToken: stored.refreshToken,
    expiresAt: stored.expiresAt,
  });
  const next = await refreshAccess();
  if (!next) {
    useSessionStore.getState().markAnonymous();
  }
}

export async function endSession(): Promise<void> {
  const { deactivatePushRegistration } = await import('../push/pushBridge');
  await deactivatePushRegistration();
  const refreshToken = useSessionStore.getState().refreshToken;
  try {
    if (refreshToken) {
      await logoutRequest(refreshToken);
    }
  } catch {
    // Local sign-out still proceeds when the network or token is already gone.
  }
  await clearSession();
  await clearLastGym();
  useSessionStore.getState().clearSession();
  useWorkspaceStore.getState().reset();
  queryClient.clear();
}

export function refreshAccess(): Promise<string | null> {
  refreshTask ??= refreshOnce().finally(() => {
    refreshTask = null;
  });
  return refreshTask;
}

async function refreshOnce(): Promise<string | null> {
  const refreshToken = useSessionStore.getState().refreshToken ?? (await readSession())?.refreshToken;
  if (!refreshToken) {
    return null;
  }
  try {
    const response = await refreshSession(refreshToken);
    await applyAuth(response);
    return response.accessToken;
  } catch (error) {
    if (typeof __DEV__ !== 'undefined' && __DEV__ && process.env.NODE_ENV !== 'test') {
      console.error('Session refresh failed', error instanceof Error ? error.message : 'Request failed');
    }
    await clearSession();
    useSessionStore.getState().clearSession();
    useWorkspaceStore.getState().reset();
    return null;
  }
}

export async function applyAuth(response: AuthResponse, options?: { chooseOnLogin?: boolean }): Promise<void> {
  const previousTenant = useSessionStore.getState().currentTenant?.id;
  await saveSession({
    accessToken: response.accessToken,
    refreshToken: response.refreshToken,
    expiresAt: response.expiresAt,
  });
  if (previousTenant && previousTenant !== response.currentTenant.id) {
    useWorkspaceStore.getState().reset();
    queryClient.clear();
  }
  useSessionStore.getState().setSession({
    accessToken: response.accessToken,
    refreshToken: response.refreshToken,
    expiresAt: response.expiresAt,
    user: response.user,
    currentTenant: response.currentTenant,
  });
  await settleContexts(options?.chooseOnLogin === true);
  const { syncPushRegistration } = await import('../push/pushBridge');
  await syncPushRegistration();
}

async function settleContexts(chooseOnLogin: boolean): Promise<void> {
  try {
    const workspaces = await listWorkspaces();
    useWorkspaceStore.getState().setWorkspaces(workspaces);
    const currentId = useSessionStore.getState().currentTenant?.id;
    const decision = resolveGymEntry({
      chooseOnLogin,
      currentTenantId: currentId,
      workspaces,
      experiences: useWorkspaceStore.getState().experiences,
    });
    if (decision.action === 'switch') {
      const membershipId = workspaces.find((workspace) => workspace.id === decision.tenantId)?.membershipId;
      await applyAuth(await switchWorkspace(decision.tenantId, membershipId));
      await saveLastGym(decision.tenantId);
      if (decision.gate !== 'ready') {
        useWorkspaceStore.getState().setGate(decision.gate);
      }
      return;
    }
    useWorkspaceStore.getState().setGate(decision.gate);
    if (decision.gate === 'ready' && currentId && workspaces.some((workspace) => workspace.id === currentId && workspace.type !== 'Platform' && workspace.type !== 'Personal')) {
      await saveLastGym(currentId);
    }
  } catch {
    useWorkspaceStore.setState({ ready: true, gate: 'ready' });
  }
}

export async function rememberedGym(): Promise<string | null> {
  return readLastGym();
}
