import { useNavigation } from '@react-navigation/native';
import type { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { FlatList, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { FeatureGate } from '../../../components/access/FeatureGate';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppButton } from '../../../components/ui/AppButton';
import { AppText } from '../../../components/ui/AppText';
import { featureCodes } from '../../../constants/access';
import { errorText } from '../../../services/api/problem';
import { useChatRecipients, useOpenChat } from '../api/queries';
import { ChatPersonRow } from '../components/ChatPersonRow';
import { ChatSearchField } from '../components/ChatSearchField';
import type { ChatPerson } from '../types';

export function ChatNewScreen() {
  const theme = useTheme();
  const { t } = useTranslation();
  const navigation = useNavigation<NativeStackNavigationProp<AppStackParamList>>();
  const insets = useSafeAreaInsets();
  const [term, setTerm] = useState('');
  const [debouncedTerm, setDebouncedTerm] = useState('');
  const [selected, setSelected] = useState<ChatPerson | null>(null);
  const recipients = useChatRecipients(debouncedTerm, true);
  const open = useOpenChat();

  useEffect(() => {
    const timer = setTimeout(() => setDebouncedTerm(term.trim()), 300);
    return () => clearTimeout(timer);
  }, [term]);

  const people = useMemo(() => {
    const rows = [...(recipients.data ?? [])];
    rows.sort((a, b) => a.displayName.localeCompare(b.displayName));
    return rows;
  }, [recipients.data]);

  return (
    <FeatureGate code={featureCodes.gymChat}>
      <ScreenState
        error={recipients.isError ? errorText(recipients.error, t('common.offline')) : null}
        loading={recipients.isLoading && !recipients.data}
        onRetry={() => void recipients.refetch()}
      >
        <View style={{ backgroundColor: theme.colors.background, flex: 1, paddingBottom: Math.max(insets.bottom, 12) }}>
          <View style={{ gap: 14, paddingHorizontal: 20, paddingTop: 12 }}>
            <AppText tone="muted">{t('chat.newMessageHint')}</AppText>
            <ChatSearchField
              accessibilityLabel={t('chat.searchPeople')}
              clearLabel={t('chat.clearSearch')}
              onChangeText={(value) => { setTerm(value); setSelected(null); }}
              placeholder={t('chat.searchPeople')}
              value={term}
            />
            <View style={{ backgroundColor: theme.colors.surface, borderColor: theme.colors.border, borderRadius: 16, borderWidth: 1, gap: 4, padding: 14 }}>
              <AppText variant="label">{t('chat.directMessage')}</AppText>
              <AppText tone="muted">{t('chat.directMessageHint')}</AppText>
            </View>
            <AppText variant="label">{t('chat.recipients')}</AppText>
          </View>

          <FlatList
            contentContainerStyle={{ gap: 10, paddingBottom: 24, paddingHorizontal: 20, paddingTop: 8 }}
            data={people}
            keyExtractor={(item) => item.userId}
            ListEmptyComponent={(
              <AppText tone="muted">{recipients.isLoading ? t('common.loading') : t('chat.noRecipients')}</AppText>
            )}
            renderItem={({ item }) => (
              <ChatPersonRow
                person={item}
                selected={selected?.userId === item.userId}
                onPress={() => setSelected(item)}
              />
            )}
          />

          <View style={{ paddingHorizontal: 20 }}>
            <AppButton
              label={selected ? t('chat.startChatWith', { name: selected.displayName }) : t('chat.startChat')}
              loading={open.isPending}
              onPress={() => {
                if (!selected) return;
                open.mutate(selected.userId, {
                  onSuccess: (conversation) => {
                    navigation.navigate('ChatThread', {
                      conversationId: conversation.conversationId,
                      title: conversation.displayName,
                      role: conversation.role,
                    });
                  },
                });
              }}
              variant={selected ? 'primary' : 'secondary'}
            />
            {open.isError ? <AppText accessibilityRole="alert" tone="danger">{errorText(open.error, t('common.offline'))}</AppText> : null}
          </View>
        </View>
      </ScreenState>
    </FeatureGate>
  );
}
