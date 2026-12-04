import { Pressable, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { MemberPhoto } from '../../../components/ui/MemberPhoto';
import { AppText } from '../../../components/ui/AppText';
import { formatChatTime } from '../format';
import { chatPersonPhotoPath } from '../photo';
import type { ChatInboxItem } from '../types';
import { ChatRoleBadge } from './ChatRoleBadge';

export function ChatConversationRow({ item, onPress }: { item: ChatInboxItem; onPress: () => void }) {
  const theme = useTheme();
  const unread = item.unreadCount > 0;
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityLabel={`${item.displayName}${unread ? `, ${item.unreadCount} unread` : ''}`}
      onPress={onPress}
      style={{
        alignItems: 'center',
        backgroundColor: theme.colors.surface,
        borderColor: theme.colors.border,
        borderRadius: 16,
        borderWidth: 1,
        flexDirection: 'row',
        gap: 12,
        minHeight: 76,
        paddingHorizontal: 12,
        paddingVertical: 12,
      }}
    >
      <MemberPhoto label={item.displayName} path={chatPersonPhotoPath(item.otherUserId, item.hasPhoto)} size={48} />
      <View style={{ flex: 1, gap: 4, minWidth: 0 }}>
        <View style={{ alignItems: 'center', flexDirection: 'row', gap: 8 }}>
          <AppText numberOfLines={1} style={{ flexShrink: 1, fontWeight: unread ? '700' : '600' }} variant="label">{item.displayName}</AppText>
          <ChatRoleBadge role={item.role} />
        </View>
        <AppText numberOfLines={1} tone={unread ? 'default' : 'muted'} style={{ fontWeight: unread ? '600' : '400' }}>
          {item.lastPreview || ' '}
        </AppText>
      </View>
      <View style={{ alignItems: 'flex-end', gap: 8, minWidth: 52 }}>
        <AppText tone="muted" style={{ fontSize: 12 }}>{formatChatTime(item.lastMessageAt)}</AppText>
        {unread ? (
          <View style={{ alignItems: 'center', backgroundColor: theme.colors.accent, borderRadius: 999, justifyContent: 'center', minHeight: 22, minWidth: 22, paddingHorizontal: 6 }}>
            <AppText style={{ color: theme.colors.onAccent, fontSize: 11, fontWeight: '700' }}>{item.unreadCount > 99 ? '99+' : item.unreadCount}</AppText>
          </View>
        ) : null}
      </View>
    </Pressable>
  );
}
