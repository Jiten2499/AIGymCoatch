import { useNavigation, useRoute, type RouteProp } from '@react-navigation/native';
import * as ImagePicker from 'expo-image-picker';
import { useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Dimensions, FlatList, Keyboard, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { MemberPhoto } from '../../../components/ui/MemberPhoto';
import { AppText } from '../../../components/ui/AppText';
import { errorText } from '../../../services/api/problem';
import { useSessionStore } from '../../../store/sessionStore';
import { composerBottomPadding } from '../composerInset';
import { useChatMessages, useMarkChatRead, useSendChatAttachment, useSendChatMessage } from '../api/queries';
import { ChatBubble } from '../components/ChatBubble';
import { ChatComposer } from '../components/ChatComposer';
import { ChatRoleBadge } from '../components/ChatRoleBadge';
import { useChatRealtime } from '../realtime';
import type { ChatMessageItem } from '../types';

export function ChatThreadScreen() {
  const theme = useTheme();
  const { t } = useTranslation();
  const navigation = useNavigation();
  const route = useRoute<RouteProp<AppStackParamList, 'ChatThread'>>();
  const userId = useSessionStore((state) => state.user?.id);
  const messages = useChatMessages(route.params.conversationId);
  const send = useSendChatMessage(route.params.conversationId);
  const attach = useSendChatAttachment(route.params.conversationId);
  const markRead = useMarkChatRead(route.params.conversationId);
  const [draft, setDraft] = useState('');
  const [typing, setTyping] = useState<string | null>(null);
  const composerBottom = useComposerBottom(theme.spacing.md);
  useChatRealtime(route.params.conversationId, setTyping);

  const items = useMemo(() => [...(messages.data ?? [])].reverse(), [messages.data]);
  const latestIncoming = useMemo(
    () => [...items].reverse().find((item) => item.senderUserId !== userId),
    [items, userId],
  );

  useLayoutEffect(() => {
    navigation.setOptions({
      headerTitle: () => (
        <View style={{ alignItems: 'center', flexDirection: 'row', gap: 10, maxWidth: 240 }}>
          <MemberPhoto label={route.params.title} path={null} size={34} />
          <View style={{ flexShrink: 1, gap: 2 }}>
            <AppText numberOfLines={1} variant="label">{route.params.title}</AppText>
            <View style={{ alignItems: 'center', flexDirection: 'row', gap: 6 }}>
              <ChatRoleBadge role={route.params.role} />
              {typing ? <AppText tone="muted" style={{ fontSize: 11 }}>{t('chat.typing')}</AppText> : null}
            </View>
          </View>
        </View>
      ),
    });
  }, [navigation, route.params.role, route.params.title, t, typing]);

  useEffect(() => {
    if (latestIncoming) {
      markRead.mutate(latestIncoming.id);
    }
  }, [latestIncoming?.id]);

  return (
    <View style={{ backgroundColor: theme.colors.background, flex: 1 }}>
      <FlatList
        contentContainerStyle={{ gap: 10, paddingHorizontal: 16, paddingVertical: 16 }}
        data={items}
        keyExtractor={(item) => item.id}
        ListEmptyComponent={messages.isLoading ? <AppText tone="muted">{t('common.loading')}</AppText> : <AppText tone="muted">{t('chat.threadEmpty')}</AppText>}
        renderItem={({ item }: { item: ChatMessageItem }) => (
          <ChatBubble item={item} mine={item.senderUserId === userId} readLabel={t('chat.read')} />
        )}
      />
      {send.isError || attach.isError ? (
        <AppText style={{ paddingHorizontal: 16 }} tone="danger">
          {errorText(send.error ?? attach.error, t('common.offline'))}
        </AppText>
      ) : null}
      <ChatComposer
        attachLabel={t('chat.attach')}
        bottomInset={composerBottom}
        onAttach={() => void pickImage()}
        onChangeText={setDraft}
        onSend={() => {
          const body = draft.trim();
          if (!body) return;
          setDraft('');
          send.mutate(body);
        }}
        placeholder={t('chat.placeholder')}
        sendLabel={t('chat.send')}
        value={draft}
      />
    </View>
  );

  async function pickImage() {
    const result = await ImagePicker.launchImageLibraryAsync({ mediaTypes: ['images'], quality: 0.8 });
    const asset = result.assets?.[0];
    if (!asset) {
      return;
    }
    attach.mutate({ uri: asset.uri, fileName: asset.fileName ?? 'photo.jpg', contentType: asset.mimeType ?? 'image/jpeg' });
  }
}

function useComposerBottom(spacing: number) {
  const insets = useSafeAreaInsets();
  const restingHeight = useRef(Dimensions.get('window').height);
  const [keyboardHeight, setKeyboardHeight] = useState(0);
  const [windowShrink, setWindowShrink] = useState(0);

  useEffect(() => {
    const measure = (keyboard: number) => {
      const height = Dimensions.get('window').height;
      setWindowShrink(Math.max(0, restingHeight.current - height));
      setKeyboardHeight(keyboard);
    };
    const show = Keyboard.addListener('keyboardDidShow', (event) => {
      const keyboard = event.endCoordinates.height;
      requestAnimationFrame(() => measure(keyboard));
    });
    const dimensions = Dimensions.addEventListener('change', () => {
      setWindowShrink((current) => {
        const shrink = Math.max(0, restingHeight.current - Dimensions.get('window').height);
        return shrink === 0 ? current : shrink;
      });
    });
    const hide = Keyboard.addListener('keyboardDidHide', () => {
      restingHeight.current = Dimensions.get('window').height;
      setWindowShrink(0);
      setKeyboardHeight(0);
    });
    return () => {
      show.remove();
      dimensions.remove();
      hide.remove();
    };
  }, []);

  return composerBottomPadding(spacing, insets.bottom, keyboardHeight, windowShrink);
}
