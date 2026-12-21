import { resolveGymEntry } from './trainerWorkspace';

const personal = { id: 'personal', name: 'Personal', type: 'Platform', status: 'Active', roles: ['PersonalMember'] };
const memberGym = { id: 'gym-a', name: 'Gym A', type: 'Gym', status: 'Active', roles: ['Member'] };
const trainerGym = { id: 'gym-b', name: 'Gym B', type: 'Gym', status: 'Active', roles: ['Trainer'] };
const both = { id: 'gym-c', name: 'Gym C', type: 'Gym', status: 'Active', roles: ['Member', 'Trainer'] };

describe('resolveGymEntry', () => {
  it('opens the only gym from a personal login', () => {
    expect(resolveGymEntry({ chooseOnLogin: true, currentTenantId: personal.id, workspaces: [personal, memberGym] })).toEqual({
      action: 'switch',
      tenantId: memberGym.id,
      gate: 'ready',
    });
  });

  it('asks for a gym when login has more than one', () => {
    expect(resolveGymEntry({ chooseOnLogin: true, currentTenantId: personal.id, workspaces: [personal, memberGym, trainerGym] }).gate).toBe('select-gym');
  });

  it('stays in the current gym when the session is refreshed', () => {
    expect(resolveGymEntry({ chooseOnLogin: false, currentTenantId: trainerGym.id, workspaces: [personal, memberGym, trainerGym] })).toEqual({
      action: 'stay',
      gate: 'ready',
    });
  });

  it('stays on personal when a refreshed session is no longer in a gym', () => {
    expect(resolveGymEntry({ chooseOnLogin: false, currentTenantId: personal.id, workspaces: [personal, memberGym, trainerGym] })).toEqual({
      action: 'stay',
      gate: 'ready',
    });
  });

  it('stays on personal after a manual switch when the account has one gym', () => {
    expect(resolveGymEntry({ chooseOnLogin: false, currentTenantId: personal.id, workspaces: [personal, memberGym] })).toEqual({
      action: 'stay',
      gate: 'ready',
    });
  });

  it('asks which experience to open when the gym has member and trainer roles', () => {
    expect(resolveGymEntry({ chooseOnLogin: false, currentTenantId: both.id, workspaces: [personal, both] }).gate).toBe('select-role');
    expect(resolveGymEntry({ chooseOnLogin: false, currentTenantId: both.id, workspaces: [personal, both], experiences: { [both.id]: 'member' } }).gate).toBe('ready');
  });

  it('leaves a personal account on the personal workspace', () => {
    expect(resolveGymEntry({ chooseOnLogin: true, currentTenantId: personal.id, workspaces: [personal] })).toEqual({ action: 'stay', gate: 'ready' });
  });
});
