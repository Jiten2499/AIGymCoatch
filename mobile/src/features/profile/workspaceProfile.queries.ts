import { useQuery } from '@tanstack/react-query';
import { useSessionStore } from '../../store/sessionStore';
import { getWorkspaceProfile, workspaceProfileKey } from './workspaceProfile.api';

export function useWorkspaceProfile() {
  const tenantId = useSessionStore((state) => state.currentTenant?.id ?? '');
  return useQuery({
    queryKey: workspaceProfileKey(tenantId),
    queryFn: ({ signal }) => getWorkspaceProfile(signal),
    enabled: tenantId.length > 0,
  });
}
