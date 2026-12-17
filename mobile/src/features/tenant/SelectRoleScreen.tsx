import { useState } from 'react';
import { View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useTheme } from '../../app/providers/ThemeProvider';
import { AppButton } from '../../components/ui/AppButton';
import { AppCard } from '../../components/ui/AppCard';
import { AppText } from '../../components/ui/AppText';
import { useSessionStore } from '../../store/sessionStore';
import { useWorkspaceStore } from '../../store/workspaceStore';

export function SelectRoleScreen() {
  const theme = useTheme();
  const { t } = useTranslation();
  const current = useSessionStore((state) => state.currentTenant);
  const remember = useWorkspaceStore((state) => state.rememberExperience);
  const [pending, setPending] = useState<'member' | 'trainer' | null>(null);

  function choose(experience: 'member' | 'trainer') {
    if (!current) {
      return;
    }
    setPending(experience);
    remember(current.id, experience);
  }

  return (
    <View style={{ backgroundColor: theme.colors.background, flex: 1, gap: theme.spacing.lg, justifyContent: 'center', padding: theme.spacing.xl }}>
      <AppText variant="title">{current?.name}</AppText>
      <AppText tone="muted">{t('workspace.chooseRole')}</AppText>
      <AppCard>
        <AppButton disabled={pending !== null} label={t('workspace.openMember')} loading={pending === 'member'} onPress={() => choose('member')} />
        <AppButton disabled={pending !== null} label={t('workspace.openTrainer')} loading={pending === 'trainer'} onPress={() => choose('trainer')} variant="secondary" />
      </AppCard>
    </View>
  );
}
