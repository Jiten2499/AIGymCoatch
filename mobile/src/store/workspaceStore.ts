import { create } from 'zustand';
import type { GymExperience } from '../services/auth/trainerWorkspace';
import type { WorkspaceSummary } from '../types/api';

export type ContextGate = 'ready' | 'select-gym' | 'select-role';

type WorkspaceState = {
  ready: boolean;
  gate: ContextGate;
  workspaces: WorkspaceSummary[];
  experiences: Record<string, GymExperience>;
  logoUrl: string | null;
  features: Record<string, boolean>;
  setWorkspaces: (workspaces: WorkspaceSummary[]) => void;
  setGate: (gate: ContextGate) => void;
  rememberExperience: (tenantId: string, experience: GymExperience) => void;
  setLogoUrl: (tenantId: string, logoUrl: string | null) => void;
  setFeatures: (features: Record<string, boolean>) => void;
  reset: () => void;
};

export const useWorkspaceStore = create<WorkspaceState>((set, get) => ({
  ready: false,
  gate: 'ready',
  workspaces: [],
  experiences: {},
  logoUrl: null,
  features: {},
  setWorkspaces: (workspaces) => set({ workspaces, ready: true }),
  setGate: (gate) => set({ gate, ready: true }),
  rememberExperience: (tenantId, experience) => set({ experiences: { ...get().experiences, [tenantId]: experience }, gate: 'ready', ready: true }),
  setLogoUrl: (tenantId, logoUrl) => {
    const current = get().workspaces.find((workspace) => workspace.id === tenantId);
    if (!current) {
      return;
    }
    set({ logoUrl });
  },
  setFeatures: (features) => set({ features }),
  reset: () => set({ ready: false, gate: 'ready', workspaces: [], logoUrl: null, features: {} }),
}));
