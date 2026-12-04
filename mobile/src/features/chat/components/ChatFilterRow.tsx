import { Pressable, ScrollView, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';
import type { ChatInboxFilter } from '../types';

const filters: ChatInboxFilter[] = ['all', 'unread', 'trainers', 'members'];

export function ChatFilterRow({
  value,
  counts,
  labels,
  onChange,
}: {
  value: ChatInboxFilter;
  counts: Record<ChatInboxFilter, number>;
  labels: Record<ChatInboxFilter, string>;
  onChange: (filter: ChatInboxFilter) => void;
}) {
  const theme = useTheme();
  return (
    <ScrollView horizontal showsHorizontalScrollIndicator={false} contentContainerStyle={{ gap: 8, paddingRight: 8 }}>
      {filters.map((filter) => {
        const selected = value === filter;
        return (
          <Pressable
            accessibilityLabel={`${labels[filter]} ${counts[filter]}`}
            accessibilityRole="button"
            accessibilityState={{ selected }}
            key={filter}
            onPress={() => onChange(filter)}
            style={{
              alignItems: 'center',
              backgroundColor: selected ? theme.colors.accent : theme.colors.surface,
              borderColor: selected ? theme.colors.accent : theme.colors.border,
              borderRadius: 999,
              borderWidth: 1,
              flexDirection: 'row',
              gap: 6,
              minHeight: 36,
              paddingHorizontal: 14,
            }}
          >
            <AppText style={{ color: selected ? theme.colors.onAccent : theme.colors.text, fontWeight: '700' }}>{labels[filter]}</AppText>
            <View style={{ backgroundColor: selected ? 'rgba(0,0,0,0.12)' : theme.colors.surfaceMuted, borderRadius: 999, minWidth: 22, paddingHorizontal: 6, paddingVertical: 2 }}>
              <AppText style={{ color: selected ? theme.colors.onAccent : theme.colors.accent, fontSize: 11, fontWeight: '700', textAlign: 'center' }}>{counts[filter]}</AppText>
            </View>
          </Pressable>
        );
      })}
    </ScrollView>
  );
}
