import { useNavigation } from '@react-navigation/native';
import type { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { FlatList, Pressable, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { FeatureGate } from '../../../components/access/FeatureGate';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppText } from '../../../components/ui/AppText';
import { featureCodes } from '../../../constants/access';
import { errorText } from '../../../services/api/problem';
import { useChatInbox } from '../api/queries';
import { ChatConversationRow } from '../components/ChatConversationRow';
import { ChatFab } from '../components/ChatFab';
import { ChatFilterRow } from '../components/ChatFilterRow';
import { ChatSearchField } from '../components/ChatSearchField';
import { filterInbox, inboxFilterCounts } from '../filterInbox';
import { useChatRealtime } from '../realtime';
import type { ChatInboxFilter, ChatInboxItem } from '../types';

export function ChatListScreen() {
  const theme = useTheme();
  const { t } = useTranslation();
  const navigation = useNavigation<NativeStackNavigationProp<AppStackParamList>>();
  const insets = useSafeAreaInsets();
  const [filter, setFilter] = useState<ChatInboxFilter>('all');
  const [term, setTerm] = useState('');
  const [debouncedTerm, setDebouncedTerm] = useState('');
  const inbox = useChatInbox('', debouncedTerm);
  useChatRealtime();

  useEffect(() => {
    const timer = setTimeout(() => setDebouncedTerm(term.trim()), 300);
    return () => clearTimeout(timer);
  }, [term]);

  const counts = useMemo(() => inboxFilterCounts(inbox.data), [inbox.data]);
  const rows = useMemo(() => filterInbox(inbox.data, filter), [inbox.data, filter]);
  const emptyMessage = !inbox.isLoading && rows.length === 0
    ? (debouncedTerm
      ? t('chat.noSearchResults')
      : filter === 'unread'
        ? t('chat.noUnread')
        : t('chat.empty'))
    : null;

  return (
    <FeatureGate code={featureCodes.gymChat}>
      <ScreenState
        error={inbox.isError ? errorText(inbox.error, t('common.offline')) : null}
        loading={inbox.isLoading && !inbox.data}
        onRetry={() => void inbox.refetch()}
      >
        <View style={{ backgroundColor: theme.colors.background, flex: 1 }}>
          <View style={{ gap: 14, paddingBottom: 8, paddingHorizontal: 20, paddingTop: Math.max(insets.top, 12) }}>
            <View style={{ alignItems: 'flex-start', flexDirection: 'row', justifyContent: 'space-between' }}>
              <View style={{ flex: 1, gap: 4, paddingRight: 12 }}>
                <AppText variant="title">{t('chat.messagesTitle')}</AppText>
                <AppText tone="muted">{t('chat.messagesSubtitle')}</AppText>
              </View>
              <Pressable
                accessibilityLabel={t('chat.settings')}
                accessibilityRole="button"
                hitSlop={8}
                onPress={() => navigation.navigate('Settings')}
                style={{ alignItems: 'center', backgroundColor: theme.colors.surface, borderColor: theme.colors.border, borderRadius: 18, borderWidth: 1, height: 36, justifyContent: 'center', width: 36 }}
              >
                <AppText style={{ fontSize: 16 }}>⋯</AppText>
              </Pressable>
            </View>
            <ChatSearchField
              accessibilityLabel={t('chat.search')}
              clearLabel={t('chat.clearSearch')}
              onChangeText={setTerm}
              placeholder={t('chat.searchConversations')}
              value={term}
            />
            <ChatFilterRow
              counts={counts}
              labels={{ all: t('chat.all'), unread: t('chat.unread'), trainers: t('chat.trainers'), members: t('chat.members') }}
              onChange={setFilter}
              value={filter}
            />
          </View>

          <FlatList
            contentContainerStyle={{ gap: 10, paddingBottom: 100, paddingHorizontal: 20, paddingTop: 8 }}
            data={rows}
            keyExtractor={(item) => item.conversationId}
            ListEmptyComponent={emptyMessage ? (
              <View style={{ gap: 8, paddingTop: 40 }}>
                <AppText variant="label">{emptyMessage}</AppText>
                {!debouncedTerm && filter === 'all' ? <AppText tone="muted">{t('chat.emptyStart')}</AppText> : null}
              </View>
            ) : undefined}
            renderItem={({ item }) => (
              <ChatConversationRow item={item} onPress={() => openThread(item)} />
            )}
          />

          <ChatFab label={t('chat.newChat')} onPress={() => navigation.navigate('ChatNew')} />
        </View>
      </ScreenState>
    </FeatureGate>
  );

  function openThread(item: ChatInboxItem) {
    navigation.navigate('ChatThread', {
      conversationId: item.conversationId,
      title: item.displayName,
      role: item.role,
    });
  }
}
