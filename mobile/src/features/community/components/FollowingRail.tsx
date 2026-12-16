import { Pressable, ScrollView, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';
import { MemberPhoto } from '../../../components/ui/MemberPhoto';
import type { CommunityMember } from '../types';
import { CommunityIcon } from './CommunityIcons';

export function FollowingRail({ members, total, onAdd, onOpen, onSeeAll }: {
  members: CommunityMember[];
  total: number;
  onAdd: () => void;
  onOpen: (userId: string) => void;
  onSeeAll: () => void;
}) {
  const theme = useTheme();
  const { t } = useTranslation();
  return (
    <View style={{ gap: theme.spacing.md }}>
      <View style={{ alignItems: 'center', flexDirection: 'row', justifyContent: 'space-between' }}>
        <AppText variant="label">{t('community.followingCount', { count: total })}</AppText>
        <Pressable accessibilityRole="button" onPress={onSeeAll} style={{ alignItems: 'center', flexDirection: 'row', gap: 2 }}>
          <AppText tone="accent" variant="caption">{t('community.seeAll')}</AppText>
          <CommunityIcon color={theme.colors.accent} name="chevron" size={14} />
        </Pressable>
      </View>
      <ScrollView horizontal showsHorizontalScrollIndicator={false} contentContainerStyle={{ gap: theme.spacing.md }}>
        <Pressable accessibilityRole="button" onPress={onAdd} style={{ alignItems: 'center', width: 64 }}>
          <View style={{ alignItems: 'center', borderColor: theme.colors.muted, borderRadius: 28, borderStyle: 'dashed', borderWidth: 1.5, height: 56, justifyContent: 'center', width: 56 }}>
            <CommunityIcon color={theme.colors.text} name="plus" size={18} />
          </View>
          <AppText numberOfLines={1} style={{ marginTop: 6 }} variant="caption">{t('community.addMember')}</AppText>
        </Pressable>
        {members.map((member) => (
          <Pressable key={member.userId} accessibilityRole="button" onPress={() => onOpen(member.userId)} style={{ alignItems: 'center', width: 64 }}>
            <MemberPhoto label={member.displayName} path={member.hasPhoto ? `/users/${member.userId}/photo` : null} size={56} />
            <AppText numberOfLines={1} style={{ marginTop: 6 }} variant="caption">{firstName(member.displayName)}</AppText>
          </Pressable>
        ))}
      </ScrollView>
    </View>
  );
}

function firstName(name: string) {
  return name.trim().split(/\s+/)[0] || name;
}
