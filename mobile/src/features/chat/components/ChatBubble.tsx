import { View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';
import { formatBytes, formatChatClock } from '../format';
import type { ChatMessageItem } from '../types';

export function ChatBubble({ item, mine, readLabel }: { item: ChatMessageItem; mine: boolean; readLabel: string }) {
  const theme = useTheme();
  const isFile = item.messageType === 'Document' || (item.messageType === 'Image' && Boolean(item.fileName));
  return (
    <View style={{ alignSelf: mine ? 'flex-end' : 'flex-start', maxWidth: '82%' }}>
      <View style={{
        backgroundColor: mine ? theme.colors.accent : theme.colors.surface,
        borderBottomLeftRadius: mine ? 18 : 6,
        borderBottomRightRadius: mine ? 6 : 18,
        borderColor: mine ? theme.colors.accent : theme.colors.border,
        borderTopLeftRadius: 18,
        borderTopRightRadius: 18,
        borderWidth: 1,
        gap: 6,
        paddingHorizontal: 14,
        paddingVertical: 10,
      }}>
        {isFile ? (
          <View style={{ backgroundColor: mine ? 'rgba(0,0,0,0.08)' : theme.colors.surfaceMuted, borderRadius: 12, gap: 2, padding: 10 }}>
            <AppText style={{ color: mine ? theme.colors.onAccent : theme.colors.text, fontWeight: '700' }} numberOfLines={1}>
              {item.fileName ?? item.body}
            </AppText>
            <AppText style={{ color: mine ? theme.colors.onAccent : theme.colors.muted, fontSize: 12 }}>
              {[item.messageType, formatBytes(item.sizeBytes)].filter(Boolean).join(' · ')}
            </AppText>
          </View>
        ) : (
          <AppText style={{ color: mine ? theme.colors.onAccent : theme.colors.text }}>{item.body}</AppText>
        )}
        <AppText style={{ color: mine ? 'rgba(16,33,26,0.7)' : theme.colors.muted, fontSize: 11, textAlign: 'right' }}>
          {formatChatClock(item.createdAt)}{mine && item.isReadByOther ? ` · ${readLabel}` : ''}
        </AppText>
      </View>
    </View>
  );
}
