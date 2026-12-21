import { useTranslation } from 'react-i18next';
import { ScrollView } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppButton } from '../../../components/ui/AppButton';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { useSessionStore } from '../../../store/sessionStore';
import { useWorkspaceStore } from '../../../store/workspaceStore';
import { activeWorkspaces } from '../../tenant/activeWorkspaces';
import { ProfilePhotoCard } from '../ProfilePhotoCard';
import { useWorkspaceProfile } from '../workspaceProfile.queries';

export function ProfileScreen() {
  const theme = useTheme();
  const { t } = useTranslation();
  const user = useSessionStore((state) => state.user);
  const current = useSessionStore((state) => state.currentTenant);
  const basics = useWorkspaceProfile();
  const workspaces = activeWorkspaces(useWorkspaceStore((state) => state.workspaces));
  const currentRoles = workspaces.find((item) => item.id === current?.id)?.roles ?? [];
  const setGate = useWorkspaceStore((state) => state.setGate);
  const details = basics.data;
  const firstName = details?.firstName || user?.firstName || '';
  const lastName = details?.lastName || user?.lastName || '';
  const displayName = `${firstName} ${lastName}`.trim();
  const genderKey = details?.gender === 'NonBinary' ? 'Other' : details?.gender;
  const address = [details?.address, details?.city, details?.state, details?.postalCode].filter(Boolean).join(', ');

  return (
    <ScrollView contentContainerStyle={{ gap: theme.spacing.lg, padding: theme.spacing.xl }}>
      <AppText variant="title">{t('nav.profile')}</AppText>
      <AppCard>
        <ProfilePhotoCard />
      </AppCard>
      <AppCard>
        <AppText variant="label">{displayName || t('profile.signedIn')}</AppText>
        {user ? <AppText tone="muted">{user.email}</AppText> : null}
        {details?.phone ? <AppText tone="muted">{details.phone}</AppText> : null}
        {details?.dateOfBirth ? <AppText tone="muted">{t('profile.dateOfBirth')}: {details.dateOfBirth.slice(0, 10)}</AppText> : null}
        {genderKey ? <AppText tone="muted">{t('profile.gender')}: {t(`assessment.genders.${genderKey}`, { defaultValue: details?.gender })}</AppText> : null}
        {address ? <AppText tone="muted">{address}</AppText> : null}
      </AppCard>
      <AppCard>
        <AppText variant="label">{t('workspace.current')}</AppText>
        <AppText>{current?.name ?? t('profile.noWorkspace')}</AppText>
        <AppText tone="muted">{currentRoles.join(', ') || current?.type || ''}</AppText>
      </AppCard>
      {workspaces.length > 0 ? (
        <AppCard>
          <AppText variant="label">{t('profile.workspaces')}</AppText>
          {workspaces.map((workspace) => (
            <AppText key={workspace.id}>{workspace.name} · {workspace.roles.join(', ')}{workspace.id === current?.id ? ` · ${t('profile.current')}` : ''}</AppText>
          ))}
        </AppCard>
      ) : null}
      {currentRoles.includes('Member') && currentRoles.includes('Trainer') ? <AppButton label={t('workspace.changeRole')} onPress={() => setGate('select-role')} variant="secondary" /> : null}
    </ScrollView>
  );
}
