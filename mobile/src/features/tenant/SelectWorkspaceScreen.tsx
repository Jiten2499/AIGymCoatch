import { useEffect, useState } from 'react';
import { ActivityIndicator, Pressable, ScrollView, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useTheme } from '../../app/providers/ThemeProvider';
import { AppButton } from '../../components/ui/AppButton';
import { AppCard } from '../../components/ui/AppCard';
import { AppText } from '../../components/ui/AppText';
import { TenantLogo } from '../../components/ui/TenantLogo';
import { listWorkspaces, switchWorkspace } from '../auth/api/auth.api';
import { applyAuth, rememberedGym } from '../../services/auth/session';
import { saveLastGym } from '../../services/auth/tokenStorage';
import { useSessionStore } from '../../store/sessionStore';
import { useWorkspaceStore } from '../../store/workspaceStore';
import type { WorkspaceSummary } from '../../types/api';
import { activeWorkspaces } from './activeWorkspaces';

export function SelectWorkspaceScreen() {
  const theme = useTheme();
  const { t } = useTranslation();
  const user = useSessionStore((state) => state.user);
  const current = useSessionStore((state) => state.currentTenant);
  const stored = useWorkspaceStore((state) => state.workspaces);
  const [choices, setChoices] = useState<WorkspaceSummary[]>(() => activeWorkspaces(stored));
  const [lastUsed, setLastUsed] = useState<string | null>(null);
  const [pendingId, setPendingId] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);
  const name = user ? `${user.firstName} ${user.lastName}`.trim() : '';

  useEffect(() => {
    let active = true;
    void Promise.all([listWorkspaces(), rememberedGym()])
      .then(([workspaces, remembered]) => {
        if (!active) {
          return;
        }
        useWorkspaceStore.getState().setWorkspaces(workspaces);
        setChoices(activeWorkspaces(workspaces));
        setLastUsed(remembered);
      })
      .catch(() => {
        if (active) {
          setError(t('workspace.loadFailed'));
        }
      })
      .finally(() => {
        if (active) {
          setLoading(false);
        }
      });
    return () => {
      active = false;
    };
  }, [t]);

  async function openGym(workspace: WorkspaceSummary) {
    setPendingId(workspace.id);
    setError(null);
    try {
      const response = await switchWorkspace(workspace.id, workspace.membershipId);
      await applyAuth(response);
      await saveLastGym(workspace.id);
    } catch {
      setError(t('workspace.switchFailed'));
      setPendingId(null);
    }
  }

  return (
    <ScrollView contentContainerStyle={{ gap: theme.spacing.lg, padding: theme.spacing.xl }} style={{ backgroundColor: theme.colors.background, flex: 1 }}>
      <View style={{ alignItems: 'center', gap: theme.spacing.sm }}>
        <View style={{ alignItems: 'center', backgroundColor: theme.colors.accent, borderRadius: theme.radius.pill, height: 64, justifyContent: 'center', width: 64 }}>
          <AppText variant="title" style={{ color: theme.colors.onAccent }}>{initials(name)}</AppText>
        </View>
        <AppText variant="title">{t('workspace.choose')}</AppText>
        <AppText tone="muted">{name ? t('workspace.welcome', { name: user?.firstName }) : t('workspace.welcomePlain')}</AppText>
      </View>
      {error ? <AppText tone="muted">{error}</AppText> : null}
      {loading ? <ActivityIndicator color={theme.colors.accent} /> : null}
      {!loading && choices.length === 0 ? <AppCard><AppText>{t('workspace.empty')}</AppText></AppCard> : null}
      {current && choices.some((workspace) => workspace.id === current.id && workspace.type !== 'Platform' && workspace.type !== 'Personal') ? (
        <AppButton label={t('workspace.stay')} onPress={() => useWorkspaceStore.getState().setGate('ready')} variant="secondary" />
      ) : null}
      {choices.map((workspace) => {
        const pending = pendingId === workspace.id;
        return (
          <Pressable
            accessibilityRole="button"
            accessibilityState={{ busy: pending, disabled: pendingId !== null }}
            disabled={pendingId !== null}
            key={workspace.id}
            onPress={() => void openGym(workspace)}
          >
            <AppCard>
              <View style={{ alignItems: 'center', flexDirection: 'row', gap: theme.spacing.md }}>
                <TenantLogo decorative name={workspace.name} uri={null} />
                <View style={{ flex: 1, gap: theme.spacing.xs }}>
                  <AppText variant="label">{workspace.name}</AppText>
                  <AppText tone="muted">{workspace.roles.join(', ')}</AppText>
                  {workspace.id === lastUsed ? <AppText tone="muted">{t('workspace.lastUsed')}</AppText> : null}
                </View>
                {pending ? <ActivityIndicator color={theme.colors.accent} /> : null}
              </View>
            </AppCard>
          </Pressable>
        );
      })}
    </ScrollView>
  );
}

function initials(name: string): string {
  const parts = name.split(' ').filter(Boolean);
  return ((parts[0]?.[0] ?? '') + (parts[1]?.[0] ?? '')).toUpperCase() || '?';
}
