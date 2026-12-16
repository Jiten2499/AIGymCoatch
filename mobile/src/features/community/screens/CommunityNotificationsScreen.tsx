import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useTranslation } from 'react-i18next';
import { FlatList, Pressable } from 'react-native';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppButton } from '../../../components/ui/AppButton';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { errorText } from '../../../services/api/problem';
import { apiClient } from '../../../services/api/client';
import { relativeTime } from '../communityRules';
import { useCommunityNotifications, useMarkCommunityRead } from '../api/queries';

type Props = NativeStackScreenProps<AppStackParamList, 'CommunityNotifications'>;

export function CommunityNotificationsScreen({ navigation }: Props) {
  const theme = useTheme();
  const { t } = useTranslation();
  const notes = useCommunityNotifications();
  const read = useMarkCommunityRead();
  const items = notes.data?.pages.flatMap((page) => page.items) ?? [];

  return (
    <ScreenState empty={notes.isSuccess && items.length === 0} emptyBody={t('community.notificationsEmpty')} emptyTitle={t('community.notifications')} error={notes.isError ? errorText(notes.error, t('common.offline')) : null} loading={notes.isLoading} onRetry={() => void notes.refetch()}>
      <FlatList
        contentContainerStyle={{ gap: theme.spacing.md, padding: theme.spacing.lg }}
        data={items}
        keyExtractor={(item) => item.id}
        ListHeaderComponent={<AppButton label={t('community.markAllRead')} loading={read.isPending} onPress={() => read.mutate()} variant="secondary" />}
        onEndReached={() => {
          if (notes.hasNextPage && !notes.isFetchingNextPage) {
            void notes.fetchNextPage();
          }
        }}
        renderItem={({ item }) => (
          <Pressable onPress={() => {
            void apiClient.post(`/notifications/${item.id}/read`);
            if (item.type === 'CommunityFollow' && item.referenceId) {
              navigation.navigate('CommunityProfile', { userId: item.referenceId });
              return;
            }
            if (item.referenceId) {
              navigation.navigate('CommunityPost', { postId: item.referenceId });
            }
          }}
          >
            <AppCard>
              <AppText variant="label">{item.title}</AppText>
              <AppText>{item.message}</AppText>
              <AppText tone="muted">{relativeTime(item.createdAt)} · {item.isRead ? t('notification.read') : t('notification.unread')}</AppText>
            </AppCard>
          </Pressable>
        )}
      />
    </ScreenState>
  );
}
