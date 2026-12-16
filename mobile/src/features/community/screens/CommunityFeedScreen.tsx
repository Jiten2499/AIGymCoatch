import type { BottomTabScreenProps } from '@react-navigation/bottom-tabs';
import type { CompositeScreenProps } from '@react-navigation/native';
import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Alert, type AlertButton, FlatList, Image, Pressable, RefreshControl, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import type { AppStackParamList, MemberTabParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import growfitLogo from '../../../../assets/images/growfit-logo.png';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppButton } from '../../../components/ui/AppButton';
import { AppText } from '../../../components/ui/AppText';
import { featureCodes } from '../../../constants/access';
import { errorText } from '../../../services/api/problem';
import { useSessionStore } from '../../../store/sessionStore';
import { useWorkspaceStore } from '../../../store/workspaceStore';
import { useWorkspaceFeatures } from '../../licensing/api/featureQuery';
import { useCommunityFeed, useCommunityFollowing, useDeletePost, useReportContent, useSetBlock, useToggleLike } from '../api/queries';
import { CommunityIcon } from '../components/CommunityIcons';
import { FollowingRail } from '../components/FollowingRail';
import { PostCard } from '../components/PostCard';
import type { CommunityPost } from '../types';

type Props = CompositeScreenProps<BottomTabScreenProps<MemberTabParamList, 'Community'>, NativeStackScreenProps<AppStackParamList>>;
const tabs = ['for-you', 'following', 'achievements'] as const;
const moderatorRoles = ['GymOwner', 'GymManager', 'SuperAdmin', 'BusinessAdmin'];

export function CommunityFeedScreen({ navigation }: Props) {
  const theme = useTheme();
  const insets = useSafeAreaInsets();
  const { t } = useTranslation();
  const [tab, setTab] = useState<(typeof tabs)[number]>('for-you');
  const features = useWorkspaceFeatures();
  const enabled = features.data?.[featureCodes.community] === true;
  const feed = useCommunityFeed(tab);
  const following = useCommunityFollowing(tab === 'following');
  const like = useToggleLike();
  const remove = useDeletePost();
  const report = useReportContent();
  const block = useSetBlock();
  const userId = useSessionStore((state) => state.user?.id);
  const tenantId = useSessionStore((state) => state.currentTenant?.id);
  const canModerate = useWorkspaceStore((state) => state.workspaces.find((item) => item.id === tenantId)?.roles?.some((role) => moderatorRoles.includes(role)) ?? false);
  const items = feed.data?.pages.flatMap((page) => page.items) ?? [];
  const unread = feed.data?.pages[0]?.unreadCount ?? 0;

  function menu(post: CommunityPost) {
    const own = post.authorUserId === userId;
    const actions: Array<AlertButton | undefined> = [
      own ? { text: t('community.edit'), onPress: () => navigation.navigate('CommunityCompose', { postId: post.id, postType: 'General' }) } : undefined,
      own || canModerate ? { text: t('community.delete'), style: 'destructive', onPress: () => void remove.mutate(post.id) } : undefined,
      own ? undefined : { text: t('community.report'), onPress: () => void report.mutate({ targetType: 'Post', targetId: post.id, reason: 'Inappropriate' }) },
      own ? undefined : { text: t('community.mute'), onPress: () => void block.mutate({ id: post.authorUserId, kind: 'Mute', enabled: true }) },
      { text: t('common.cancel'), style: 'cancel' },
    ];
    Alert.alert(post.authorName, undefined, actions.filter((item): item is AlertButton => item !== undefined));
  }

  if (!features.isLoading && !enabled) {
    return <ScreenState empty emptyBody={t('community.disabled')} emptyTitle={t('nav.community')} />;
  }

  return (
    <ScreenState error={feed.isError ? errorText(feed.error, t('common.offline')) : null} loading={feed.isLoading} onRetry={() => void feed.refetch()}>
      <FlatList
        contentContainerStyle={{ gap: theme.spacing.md, paddingBottom: theme.spacing.xl, paddingHorizontal: theme.spacing.lg, paddingTop: insets.top + theme.spacing.sm }}
        data={items}
        keyExtractor={(item) => item.id}
        ListEmptyComponent={<AppText tone="muted">{tab === 'following' ? ((following.data?.total ?? 0) === 0 ? t('community.followingEmpty') : t('community.followingPostsEmpty')) : t('community.empty')}</AppText>}
        ListHeaderComponent={(
          <View style={{ gap: theme.spacing.md }}>
            <View style={{ alignItems: 'center', flexDirection: 'row' }}>
              <Image accessibilityIgnoresInvertColors source={growfitLogo} style={{ height: 28, width: 28 }} />
              <AppText style={{ marginLeft: theme.spacing.sm }} variant="label">{t('community.brand')}</AppText>
              <View style={{ flex: 1 }} />
              <Pressable accessibilityLabel={t('community.create')} accessibilityRole="button" onPress={() => navigation.navigate('CommunityCompose', { postType: 'General' })} style={{ alignItems: 'center', backgroundColor: theme.colors.accent, borderRadius: 18, height: 36, justifyContent: 'center', marginRight: theme.spacing.sm, width: 36 }}>
                <CommunityIcon color={theme.colors.onAccent} name="plus" size={18} />
              </Pressable>
              <Pressable accessibilityLabel={t('community.bell', { count: unread })} accessibilityRole="button" onPress={() => navigation.navigate('CommunityNotifications')} style={{ alignItems: 'center', height: 36, justifyContent: 'center', width: 36 }}>
                <CommunityIcon color={theme.colors.text} name="bell" size={22} />
                {unread > 0 ? <View style={{ backgroundColor: theme.colors.accent, borderRadius: 4, height: 8, position: 'absolute', right: 6, top: 6, width: 8 }} /> : null}
              </Pressable>
            </View>
            <AppText variant="display">{t('nav.community')}</AppText>
            <View style={{ flexDirection: 'row', gap: theme.spacing.sm }}>
              {tabs.map((item) => {
                const selected = tab === item;
                return (
                  <Pressable key={item} onPress={() => setTab(item)} style={{ backgroundColor: selected ? theme.colors.accent : theme.colors.surfaceMuted, borderRadius: theme.radius.pill, paddingHorizontal: theme.spacing.lg, paddingVertical: theme.spacing.sm }}>
                    <AppText style={{ color: selected ? theme.colors.onAccent : theme.colors.text }} variant="label">{t(`community.tab.${item}`)}</AppText>
                  </Pressable>
                );
              })}
            </View>
            {tab === 'following' ? (
              <FollowingRail
                members={following.data?.items ?? []}
                onAdd={() => navigation.navigate('CommunityMembers')}
                onOpen={(userId) => navigation.navigate('CommunityProfile', { userId })}
                onSeeAll={() => navigation.navigate('CommunityMembers', { scope: 'following' })}
                total={following.data?.total ?? 0}
              />
            ) : null}
            {canModerate ? <AppButton label={t('community.moderation')} onPress={() => navigation.navigate('CommunityModeration')} variant="secondary" /> : null}
          </View>
        )}
        style={{ backgroundColor: theme.colors.background }}
        onEndReached={() => {
          if (feed.hasNextPage && !feed.isFetchingNextPage) {
            void feed.fetchNextPage();
          }
        }}
        refreshControl={<RefreshControl refreshing={feed.isRefetching || following.isRefetching} onRefresh={() => { void feed.refetch(); void following.refetch(); }} tintColor={theme.colors.accent} />}
        renderItem={({ item }) => (
          <PostCard
            onLike={() => like.mutate(item.id)}
            onMenu={() => menu(item)}
            onOpen={() => navigation.navigate('CommunityPost', { postId: item.id })}
            onProfile={() => navigation.navigate('CommunityProfile', { userId: item.authorUserId })}
            post={item}
            showFollowing={tab === 'following'}
          />
        )}
      />
    </ScreenState>
  );
}
