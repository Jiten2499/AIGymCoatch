import { useTranslation } from 'react-i18next';
import { View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppButton } from '../../../components/ui/AppButton';
import { AppText } from '../../../components/ui/AppText';
import { featureCodes } from '../../../constants/access';
import { useCommunityFeed, useToggleLike } from '../../community/api/queries';
import { PostCard } from '../../community/components/PostCard';
import { useWorkspaceFeatures } from '../../licensing/api/featureQuery';

const previewCount = 3;

export function HomeCommunityPosts({ onOpenCommunity, onOpenPost, onOpenProfile }: {
  onOpenCommunity: () => void;
  onOpenPost: (postId: string) => void;
  onOpenProfile: (userId: string) => void;
}) {
  const theme = useTheme();
  const { t } = useTranslation();
  const features = useWorkspaceFeatures();
  const enabled = features.data?.[featureCodes.community] === true;
  const feed = useCommunityFeed('for-you', enabled);
  const like = useToggleLike();
  const posts = (feed.data?.pages[0]?.items ?? []).slice(0, previewCount);
  if (!enabled) {
    return null;
  }

  return (
    <View style={{ gap: theme.spacing.md }}>
      <AppText variant="title">{t('community.homePosts')}</AppText>
      {feed.isSuccess && posts.length === 0 ? <AppText tone="muted">{t('community.empty')}</AppText> : null}
      {posts.map((post) => (
        <PostCard
          key={post.id}
          onLike={() => like.mutate(post.id)}
          onMenu={() => undefined}
          onOpen={() => onOpenPost(post.id)}
          onProfile={() => onOpenProfile(post.authorUserId)}
          post={post}
          showMenu={false}
        />
      ))}
      <AppButton label={t('community.seeMorePosts')} onPress={onOpenCommunity} variant="secondary" />
    </View>
  );
}
