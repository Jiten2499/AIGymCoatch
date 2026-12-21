import type { WorkspaceSummary } from '../../types/api';

export type GymExperience = 'member' | 'trainer';

export type GymEntry =
  | { action: 'stay'; gate: 'ready' | 'select-gym' | 'select-role' }
  | { action: 'switch'; tenantId: string; gate: 'ready' | 'select-role' };

const homeTypes = new Set(['Platform', 'Personal']);

export function gymContexts(workspaces: readonly WorkspaceSummary[]): WorkspaceSummary[] {
  return workspaces.filter((workspace) => workspace.status === 'Active' && !homeTypes.has(workspace.type));
}

export function hasBothExperiences(workspace: WorkspaceSummary | undefined): boolean {
  const roles = workspace?.roles ?? [];
  return roles.includes('Member') && roles.includes('Trainer');
}

export function resolveGymEntry(input: {
  chooseOnLogin: boolean;
  currentTenantId: string | undefined;
  workspaces: readonly WorkspaceSummary[];
  experiences?: Record<string, GymExperience>;
}): GymEntry {
  const gyms = gymContexts(input.workspaces);
  const current = input.workspaces.find((workspace) => workspace.id === input.currentTenantId);
  const currentGym = gyms.find((workspace) => workspace.id === current?.id);

  if (!input.chooseOnLogin && currentGym) {
    return { action: 'stay', gate: gateFor(currentGym, input.experiences?.[currentGym.id]) };
  }

  if (!input.chooseOnLogin) {
    return { action: 'stay', gate: 'ready' };
  }

  if (gyms.length === 1) {
    const gym = gyms[0];
    const gate = gateFor(gym, input.experiences?.[gym.id]);
    return current?.id === gym.id ? { action: 'stay', gate } : { action: 'switch', tenantId: gym.id, gate };
  }

  if (gyms.length > 1) {
    return { action: 'stay', gate: 'select-gym' };
  }

  return { action: 'stay', gate: 'ready' };
}

function gateFor(workspace: WorkspaceSummary, experience: GymExperience | undefined): 'ready' | 'select-role' {
  return hasBothExperiences(workspace) && !experience ? 'select-role' : 'ready';
}
