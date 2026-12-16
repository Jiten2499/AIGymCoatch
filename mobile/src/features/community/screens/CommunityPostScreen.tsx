import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Alert, FlatList, TextInput, View } from 'react-native';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppButton } from '../../../components/ui/AppButton';
import { AppText } from '../../../components/ui/AppText';
import { errorText } from '../../../services/api/problem';
import { useSessionStore } from '../../../store/sessionStore';
import { commentLimit, relativeTime } from '../communityRules';
import { useAddComment, useCommunityComments, useCommunityPost, useDeleteComment, useReportContent, useToggleLike } from '../api/queries';
import { PostCard } from '../components/PostCard';

type Props = NativeStackScreenProps<AppStackParamList, 'CommunityPost'>;

export function CommunityPostScreen({ navigation, route }: Props) {
  const theme = useTheme();
  const { t } = useTranslation();
  const post = useCommunityPost(route.params.postId);
  const comments = useCommunityComments(route.params.postId);
  const like = useToggleLike();
  const add = useAddComment(route.params.postId);
  const remove = useDeleteComment(route.params.postId);
  const report = useReportContent();
  const userId = useSessionStore((state) => state.user?.id);
  const [text, setText] = useState('');
  const items = comments.data?.pages.flatMap((page) => page.items) ?? [];

  return (
    <ScreenState empty={post.isSuccess && !post.data} emptyTitle={t('community.missing')} error={post.isError ? errorText(post.error, t('common.offline')) : null} loading={post.isLoading} onRetry={() => void post.refetch()}>
      <FlatList
        contentContainerStyle={{ gap: theme.spacing.md, padding: theme.spacing.lg }}
        data={items}
        keyExtractor={(item) => item.id}
        ListHeaderComponent={post.data ? (
          <View style={{ gap: theme.spacing.md }}>
            <PostCard
              onLike={() => like.mutate(post.data!.id)}
              onMenu={() => undefined}
              onOpen={() => undefined}
              onProfile={() => navigation.navigate('CommunityProfile', { userId: post.data!.authorUserId })}
              post={post.data}
            />
            <AppText variant="label">{t('community.comments', { count: post.data.commentCount })}</AppText>
          </View>
        ) : undefined}
        onEndReached={() => {
          if (comments.hasNextPage && !comments.isFetchingNextPage) {
            void comments.fetchNextPage();
          }
        }}
        renderItem={({ item }) => (
          <View style={{ gap: 4 }}>
            <AppText variant="label">{item.authorName}</AppText>
            <AppText>{item.content}</AppText>
            <AppText tone="muted" variant="caption">{relativeTime(item.createdAt)}</AppText>
            {item.authorUserId === userId || post.data?.authorUserId === userId ? (
              <AppButton label={t('community.deleteComment')} onPress={() => void remove.mutate(item.id)} variant="secondary" />
            ) : (
              <AppButton label={t('community.report')} onPress={() => void report.mutate({ targetType: 'Comment', targetId: item.id, reason: 'Inappropriate' })} variant="secondary" />
            )}
          </View>
        )}
      />
      <View style={{ flexDirection: 'row', gap: theme.spacing.sm, padding: theme.spacing.md }}>
        <TextInput
          onChangeText={setText}
          placeholder={t('community.commentPlaceholder')}
          placeholderTextColor={theme.colors.muted}
          style={{ borderColor: theme.colors.border, borderRadius: theme.radius.md, borderWidth: 1, color: theme.colors.text, flex: 1, padding: theme.spacing.sm }}
          value={text}
        />
        <AppButton
          disabled={text.trim().length === 0 || text.trim().length > commentLimit}
          label={t('community.send')}
          loading={add.isPending}
          onPress={() => {
            const content = text.trim();
            add.mutate(content, {
              onSuccess: () => setText(''),
              onError: (error) => Alert.alert(errorText(error, t('common.offline'))),
            });
          }}
        />
      </View>
    </ScreenState>
  );
}
