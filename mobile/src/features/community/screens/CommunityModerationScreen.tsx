import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useTranslation } from 'react-i18next';
import { FlatList, View } from 'react-native';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppButton } from '../../../components/ui/AppButton';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { errorText } from '../../../services/api/problem';
import { relativeTime } from '../communityRules';
import { useCommunityReports, useResolveReport } from '../api/queries';

type Props = NativeStackScreenProps<AppStackParamList, 'CommunityModeration'>;

export function CommunityModerationScreen({ navigation }: Props) {
  const theme = useTheme();
  const { t } = useTranslation();
  const reports = useCommunityReports();
  const resolve = useResolveReport();
  return (
    <ScreenState empty={reports.isSuccess && (reports.data?.length ?? 0) === 0} emptyBody={t('community.reportsEmpty')} emptyTitle={t('community.moderation')} error={reports.isError ? errorText(reports.error, t('common.offline')) : null} loading={reports.isLoading} onRetry={() => void reports.refetch()}>
      <FlatList
        contentContainerStyle={{ gap: theme.spacing.md, padding: theme.spacing.lg }}
        data={reports.data ?? []}
        keyExtractor={(item) => item.id}
        renderItem={({ item }) => (
          <AppCard>
            <AppText variant="label">{item.reason}</AppText>
            <AppText>{item.description}</AppText>
            <AppText tone="muted">{item.targetType} · {relativeTime(item.createdAt)}</AppText>
            <View style={{ gap: theme.spacing.sm }}>
              <AppButton label={t('community.openTarget')} onPress={() => item.targetType === 'Post' ? navigation.navigate('CommunityPost', { postId: item.targetId }) : undefined} variant="secondary" />
              {item.targetType === 'Post' ? <AppButton label={t('community.hide')} onPress={() => resolve.mutate({ id: item.id, action: 'HidePost' })} /> : null}
              <AppButton label={t('community.removeContent')} onPress={() => resolve.mutate({ id: item.id, action: item.targetType === 'Comment' ? 'RemoveComment' : 'RemovePost' })} />
              <AppButton label={t('community.dismiss')} onPress={() => resolve.mutate({ id: item.id, action: 'Dismiss' })} variant="secondary" />
            </View>
          </AppCard>
        )}
      />
    </ScreenState>
  );
}
