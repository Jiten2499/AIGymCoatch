import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { FlatList, Pressable, TextInput, View } from 'react-native';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppButton } from '../../../components/ui/AppButton';
import { AppText } from '../../../components/ui/AppText';
import { MemberPhoto } from '../../../components/ui/MemberPhoto';
import { errorText } from '../../../services/api/problem';
import { useCommunityFollowing, useCommunityMembers, useFollowMember } from '../api/queries';
import type { CommunityMember } from '../types';

type Props = NativeStackScreenProps<AppStackParamList, 'CommunityMembers'>;

export function CommunityMembersScreen({ navigation, route }: Props) {
  const theme = useTheme();
  const { t } = useTranslation();
  const followingScope = route.params?.scope === 'following';
  const [term, setTerm] = useState('');
  const members = useCommunityMembers(term, !followingScope);
  const followed = useCommunityFollowing(followingScope, 50);
  const follow = useFollowMember();
  const rows = followingScope ? followed.data?.items ?? [] : members.data ?? [];
  const failed = followingScope ? followed : members;
  useEffect(() => {
    navigation.setOptions({ title: followingScope ? t('community.followingNow') : t('community.discover') });
  }, [followingScope, navigation, t]);
  return (
    <ScreenState empty={failed.isSuccess && rows.length === 0} emptyBody={t('community.membersEmpty')} emptyTitle={followingScope ? t('community.followingNow') : t('community.discover')} error={failed.isError ? errorText(failed.error, t('common.offline')) : null} loading={failed.isLoading} onRetry={() => void failed.refetch()}>
      <FlatList
        contentContainerStyle={{ gap: theme.spacing.sm, padding: theme.spacing.lg }}
        data={rows}
        keyExtractor={(item) => item.userId}
        ListHeaderComponent={followingScope ? undefined : (
          <TextInput
            onChangeText={setTerm}
            placeholder={t('community.searchMembers')}
            placeholderTextColor={theme.colors.muted}
            style={{ backgroundColor: theme.colors.surfaceMuted, borderRadius: theme.radius.lg, color: theme.colors.text, marginBottom: theme.spacing.sm, padding: theme.spacing.md }}
            value={term}
          />
        )}
        renderItem={({ item }) => (
          <MemberRow
            loading={follow.isPending && follow.variables?.id === item.userId}
            member={item}
            onFollow={() => follow.mutate({ id: item.userId, follow: !item.isFollowing })}
            onOpen={() => navigation.navigate('CommunityProfile', { userId: item.userId })}
          />
        )}
        style={{ backgroundColor: theme.colors.background }}
      />
    </ScreenState>
  );
}

function MemberRow({ member, loading, onOpen, onFollow }: { member: CommunityMember; loading: boolean; onOpen: () => void; onFollow: () => void }) {
  const theme = useTheme();
  const { t } = useTranslation();
  return (
    <View style={{ alignItems: 'center', backgroundColor: theme.colors.surface, borderRadius: theme.radius.lg, flexDirection: 'row', gap: theme.spacing.md, paddingHorizontal: theme.spacing.md, paddingVertical: theme.spacing.sm }}>
      <Pressable accessibilityRole="button" onPress={onOpen} style={{ alignItems: 'center', flex: 1, flexDirection: 'row', gap: theme.spacing.md }}>
        <MemberPhoto label={member.displayName} path={member.hasPhoto ? `/users/${member.userId}/photo` : null} size={48} />
        <AppText numberOfLines={1} style={{ flex: 1 }} variant="label">{member.displayName}</AppText>
      </Pressable>
      <AppButton label={member.isFollowing ? t('community.followingNow') : t('community.follow')} loading={loading} onPress={onFollow} style={{ minWidth: 112 }} variant={member.isFollowing ? 'secondary' : 'primary'} />
    </View>
  );
}
