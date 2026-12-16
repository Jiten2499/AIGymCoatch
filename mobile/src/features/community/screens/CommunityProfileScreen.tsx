import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { FlatList, Pressable, RefreshControl, View } from 'react-native';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppButton } from '../../../components/ui/AppButton';
import { AppText } from '../../../components/ui/AppText';
import { MemberPhoto } from '../../../components/ui/MemberPhoto';
import { featureCodes, isFeatureEnabled } from '../../../constants/access';
import { errorText } from '../../../services/api/problem';
import { openChat } from '../../chat/api/chat.api';
import { useWorkspaceFeatures } from '../../licensing/api/featureQuery';
import { useCommunityProfile, useFollowMember, useMemberPosts, useSetBlock, useToggleLike } from '../api/queries';
import { CommunityIcon } from '../components/CommunityIcons';
import { PostCard } from '../components/PostCard';
import type { CommunityProfile } from '../types';

type Props = NativeStackScreenProps<AppStackParamList, 'CommunityProfile'>;
const tabs = ['posts', 'achievements', 'about'] as const;

export function CommunityProfileScreen({ navigation, route }: Props) {
  const theme = useTheme();
  const { t, i18n } = useTranslation();
  const [tab, setTab] = useState<(typeof tabs)[number]>('posts');
  const profile = useCommunityProfile(route.params.userId);
  const posts = useMemberPosts(route.params.userId, tab === 'achievements');
  const follow = useFollowMember();
  const block = useSetBlock();
  const like = useToggleLike();
  const features = useWorkspaceFeatures();
  const data = profile.data;
  const chatEnabled = isFeatureEnabled(features.data, featureCodes.gymChat);

  return (
    <ScreenState empty={profile.isSuccess && !data} emptyTitle={t('community.missingMember')} error={profile.isError ? errorText(profile.error, t('common.offline')) : null} loading={profile.isLoading} onRetry={() => void profile.refetch()}>
      <FlatList
        contentContainerStyle={{ gap: theme.spacing.md, padding: theme.spacing.lg }}
        data={tab === 'about' ? [] : posts.data?.items ?? []}
        keyExtractor={(item) => item.id}
        ListEmptyComponent={tab === 'about' || !posts.isSuccess ? undefined : <AppText tone="muted">{t('community.postsEmpty')}</AppText>}
        ListHeaderComponent={data ? (
          <ProfileHeader
            chatEnabled={chatEnabled}
            data={data}
            followLabel={data.isFollowing ? t('community.followingNow') : t('community.follow')}
            followPending={follow.isPending}
            joined={data.joinedAt ? t('community.joined', { date: joinedMonth(data.joinedAt, i18n.language) }) : null}
            onBlock={() => block.mutate({ id: data.userId, kind: 'Block', enabled: !data.isBlocked })}
            onEdit={() => navigation.navigate('Profile')}
            onFollow={() => follow.mutate({ id: data.userId, follow: !data.isFollowing })}
            onMessage={() => void openChat(data.userId).then((chat) => navigation.navigate('ChatThread', { conversationId: chat.conversationId, title: data.displayName, role: chat.role }))}
            onTab={setTab}
            tab={tab}
          />
        ) : undefined}
        refreshControl={<RefreshControl refreshing={profile.isRefetching} onRefresh={() => { void profile.refetch(); void posts.refetch(); }} tintColor={theme.colors.accent} />}
        renderItem={({ item }) => (
          <PostCard onLike={() => like.mutate(item.id)} onMenu={() => undefined} onOpen={() => navigation.navigate('CommunityPost', { postId: item.id })} onProfile={() => undefined} post={item} showGym={false} showMenu={false} workoutFirst />
        )}
        style={{ backgroundColor: theme.colors.background }}
      />
    </ScreenState>
  );
}

function ProfileHeader({ data, joined, tab, onTab, onFollow, onMessage, onEdit, onBlock, followLabel, followPending, chatEnabled }: {
  data: CommunityProfile;
  joined: string | null;
  tab: (typeof tabs)[number];
  onTab: (tab: (typeof tabs)[number]) => void;
  onFollow: () => void;
  onMessage: () => void;
  onEdit: () => void;
  onBlock: () => void;
  followLabel: string;
  followPending: boolean;
  chatEnabled: boolean;
}) {
  const theme = useTheme();
  const { t } = useTranslation();
  const stats = [
    { value: data.postCount, label: t('community.statPosts') },
    { value: data.followerCount, label: t('community.statFollowers') },
    { value: data.followingCount, label: t('community.statFollowing') },
  ];
  return (
    <View style={{ gap: theme.spacing.lg }}>
      <View style={{ alignItems: 'center', gap: theme.spacing.sm }}>
        <MemberPhoto label={data.displayName} path={data.hasPhoto ? `/users/${data.userId}/photo` : null} size={96} />
        <AppText variant="title">{data.displayName}</AppText>
        <AppText tone="muted">{joined ? `${t('community.memberRole')} · ${joined}` : t('community.memberRole')}</AppText>
      </View>
      <View style={{ flexDirection: 'row' }}>
        {stats.map((item) => (
          <View key={item.label} style={{ alignItems: 'center', flex: 1, gap: 2 }}>
            <AppText variant="title">{item.value}</AppText>
            <AppText tone="muted" variant="caption">{item.label}</AppText>
          </View>
        ))}
      </View>
      {data.isSelf ? <AppButton label={t('community.editProfile')} onPress={onEdit} variant="secondary" /> : (
        <View style={{ flexDirection: 'row', gap: theme.spacing.sm }}>
          <AppButton icon={(color) => <CommunityIcon color={color} name={data.isFollowing ? 'check' : 'plus'} size={16} />} label={followLabel} loading={followPending} onPress={onFollow} style={{ flex: 1 }} />
          {chatEnabled ? <AppButton label={t('community.message')} onPress={onMessage} style={{ flex: 1 }} variant="secondary" /> : null}
        </View>
      )}
      {!data.isSelf ? (
        <Pressable accessibilityRole="button" onPress={onBlock} style={{ alignSelf: 'center' }}>
          <AppText tone="muted" variant="caption">{data.isBlocked ? t('community.unblock') : t('community.block')}</AppText>
        </Pressable>
      ) : null}
      <View style={{ borderBottomWidth: 1, borderColor: theme.colors.border, flexDirection: 'row' }}>
        {tabs.map((item) => {
          const selected = tab === item;
          return (
            <Pressable key={item} onPress={() => onTab(item)} style={{ alignItems: 'center', borderBottomColor: selected ? theme.colors.accent : 'transparent', borderBottomWidth: 2, flex: 1, paddingBottom: theme.spacing.sm }}>
              <AppText style={{ color: selected ? theme.colors.text : theme.colors.muted }} variant="label">{t(`community.profileTab.${item}`)}</AppText>
            </Pressable>
          );
        })}
      </View>
      {tab === 'about' ? <AppText>{t('community.aboutBody', { name: data.displayName, gym: data.gymName })}</AppText> : null}
    </View>
  );
}

function joinedMonth(value: string, locale: string) {
  const match = /^(\d{4})-(\d{2})/.exec(value);
  if (!match) {
    return value.slice(0, 10);
  }
  return new Intl.DateTimeFormat(locale, { month: 'short', year: 'numeric', timeZone: 'UTC' }).format(new Date(Date.UTC(Number(match[1]), Number(match[2]) - 1, 1)));
}
