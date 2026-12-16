import { useState } from 'react';
import { Pressable, Share, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { relativeTime, shareText } from '../communityRules';
import type { CommunityPost, CommunityWorkoutCard } from '../types';
import { CommunityIcon } from './CommunityIcons';
import { CommunityMedia } from './CommunityMedia';

export function PostCard({ post, onOpen, onLike, onProfile, onMenu, showFollowing = false, showGym = true, showMenu = true, workoutFirst = false }: {
  post: CommunityPost;
  onOpen: () => void;
  onLike: () => void;
  onProfile: () => void;
  onMenu: () => void;
  showFollowing?: boolean;
  showGym?: boolean;
  showMenu?: boolean;
  workoutFirst?: boolean;
}) {
  const theme = useTheme();
  const { t } = useTranslation();
  const [expanded, setExpanded] = useState(false);
  const caption = post.caption ?? '';
  const long = caption.length > 180;
  const liked = post.likedByMe;
  return (
    <AppCard>
      <View style={{ alignItems: 'center', flexDirection: 'row', gap: theme.spacing.sm }}>
        <Pressable accessibilityRole="button" onPress={onProfile} style={{ alignItems: 'center', backgroundColor: theme.colors.surfaceMuted, borderRadius: 22, height: 44, justifyContent: 'center', overflow: 'hidden', width: 44 }}>
          <AppText variant="label">{initials(post.authorName)}</AppText>
          {post.authorHasPhoto ? <CommunityMedia path={`/users/${post.authorUserId}/photo`} style={{ borderRadius: 22, height: 44, position: 'absolute', width: 44 }} /> : null}
        </Pressable>
        <Pressable onPress={onProfile} style={{ flex: 1, gap: 2 }}>
          <View style={{ alignItems: 'center', flexDirection: 'row', gap: 6 }}>
            <AppText numberOfLines={1} style={{ flexShrink: 1 }} variant="label">{post.authorName}</AppText>
            {showFollowing ? (
              <View style={{ backgroundColor: theme.colors.surfaceMuted, borderRadius: theme.radius.pill, paddingHorizontal: 8, paddingVertical: 2 }}>
                <AppText variant="caption">{t('community.followingNow')}</AppText>
              </View>
            ) : null}
          </View>
          <AppText tone="muted" variant="caption">{showGym && !showFollowing ? `${post.gymName} · ` : ''}{relativeTime(post.publishedAt)}</AppText>
        </Pressable>
        {showMenu ? (
          <Pressable accessibilityLabel={t('community.more')} accessibilityRole="button" hitSlop={8} onPress={onMenu}>
            <CommunityIcon color={theme.colors.muted} name="dots" />
          </Pressable>
        ) : null}
      </View>
      {caption ? (
        <Pressable onPress={() => long && setExpanded((value) => !value)}>
          <AppText numberOfLines={expanded || !long ? undefined : 4}>{caption}</AppText>
          {long ? <AppText tone="accent" variant="caption">{expanded ? t('community.showLess') : t('community.readMore')}</AppText> : null}
        </Pressable>
      ) : null}
      {workoutFirst && post.workout ? <WorkoutCard workout={post.workout} /> : null}
      {post.mediaId ? (
        <View style={{ borderRadius: theme.radius.md, overflow: 'hidden', width: '100%' }}>
          <CommunityMedia path={`/community/media/${post.mediaId}`} style={{ height: 220, width: '100%' }} />
        </View>
      ) : null}
      {!workoutFirst && post.workout ? <WorkoutCard workout={post.workout} /> : null}
      {post.achievement ? (
        <AppCard style={{ backgroundColor: theme.colors.surfaceMuted, gap: theme.spacing.xs }}>
          <AppText variant="label">{post.achievement.title}</AppText>
          <AppText>{post.achievement.description}</AppText>
        </AppCard>
      ) : null}
      <View style={{ alignItems: 'center', flexDirection: 'row' }}>
        <Pressable accessibilityLabel={t('community.like', { count: post.likeCount })} accessibilityRole="button" onPress={onLike} style={{ alignItems: 'center', flexDirection: 'row', gap: 6, marginRight: theme.spacing.lg }}>
          <CommunityIcon color={liked ? theme.colors.danger : theme.colors.muted} name={liked ? 'heartFill' : 'heart'} />
          <AppText tone={liked ? 'danger' : 'muted'}>{post.likeCount}</AppText>
        </Pressable>
        <Pressable accessibilityLabel={t('community.comments', { count: post.commentCount })} accessibilityRole="button" onPress={onOpen} style={{ alignItems: 'center', flexDirection: 'row', gap: 6 }}>
          <CommunityIcon color={theme.colors.muted} name="comment" />
          <AppText tone="muted">{post.commentCount}</AppText>
        </Pressable>
        <View style={{ flex: 1 }} />
        <Pressable accessibilityLabel={t('community.share')} accessibilityRole="button" hitSlop={8} onPress={() => void Share.share({ message: shareText(post.caption, post.workout?.name ?? post.achievement?.title) })}>
          <CommunityIcon color={theme.colors.muted} name="share" />
        </Pressable>
      </View>
    </AppCard>
  );
}

function WorkoutCard({ workout }: { workout: CommunityWorkoutCard }) {
  const theme = useTheme();
  const { t } = useTranslation();
  const minutes = workout.durationSeconds ? Math.max(1, Math.round(workout.durationSeconds / 60)) : null;
  const muscles = (workout.muscles ?? '').split(/[·,]/).map((part) => part.trim()).filter(Boolean);
  const stats = [
    minutes != null ? { icon: 'clock' as const, label: t('community.minuteWord'), value: String(minutes) } : null,
    workout.exerciseCount != null ? { icon: 'list' as const, label: t('community.exerciseWord'), value: String(workout.exerciseCount) } : null,
    workout.setCount != null ? { icon: 'layers' as const, label: t('community.setWord'), value: String(workout.setCount) } : null,
  ].filter((item) => item !== null);
  return (
    <View style={{ backgroundColor: theme.colors.surfaceMuted, borderRadius: theme.radius.md, gap: theme.spacing.md, padding: theme.spacing.md }}>
      <View style={{ alignItems: 'center', flexDirection: 'row', gap: theme.spacing.sm }}>
        <View style={{ alignItems: 'center', backgroundColor: theme.colors.background, borderRadius: theme.radius.sm, height: 36, justifyContent: 'center', width: 36 }}>
          <CommunityIcon color={theme.colors.accent} name="dumbbell" size={18} />
        </View>
        <AppText style={{ flex: 1 }} variant="label">{workout.name ?? t('community.workout')}</AppText>
        <View style={{ alignItems: 'center', flexDirection: 'row', gap: 4 }}>
          <CommunityIcon color={theme.colors.success} name="check" size={14} />
          <AppText style={{ color: theme.colors.success }} variant="caption">{t('community.completed')}</AppText>
        </View>
      </View>
      {stats.length > 0 ? (
        <View style={{ flexDirection: 'row' }}>
          {stats.map((stat) => (
            <View key={stat.label} style={{ alignItems: 'center', flex: 1, gap: 2 }}>
              <CommunityIcon color={theme.colors.accent} name={stat.icon} size={16} />
              <AppText variant="title">{stat.value}</AppText>
              <AppText tone="muted" variant="caption">{stat.label}</AppText>
            </View>
          ))}
        </View>
      ) : null}
      {muscles.length > 0 ? (
        <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: theme.spacing.sm }}>
          {muscles.map((muscle) => (
            <View key={muscle} style={{ backgroundColor: theme.colors.background, borderRadius: theme.radius.pill, paddingHorizontal: theme.spacing.md, paddingVertical: theme.spacing.xs }}>
              <AppText variant="caption">{muscle}</AppText>
            </View>
          ))}
        </View>
      ) : null}
    </View>
  );
}

function initials(name: string): string {
  const parts = name.trim().split(/\s+/).slice(0, 2);
  const mark = parts.map((part) => part[0]?.toUpperCase() ?? '').join('');
  return mark || 'M';
}
