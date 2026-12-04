import { useProgram, useUpdateProgram } from '../fitness/api/queries';
import { useMemberProgram, useUpdateMemberProgram } from './api/workspace.queries';
import { isOwnPlanEdit } from './planEditStore';

export function usePlanProgram(memberId: string, programId: string) {
  const own = isOwnPlanEdit(memberId);
  const owned = useProgram(own ? programId : '');
  const assigned = useMemberProgram(own ? '' : memberId, own ? '' : programId);
  return own ? owned : assigned;
}

export function useSavePlanProgram(memberId: string, programId: string) {
  const own = isOwnPlanEdit(memberId);
  const owned = useUpdateProgram(own ? programId : '');
  const assigned = useUpdateMemberProgram(own ? '' : memberId, own ? '' : programId);
  return own ? owned : assigned;
}
