import { Pressable, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { MemberPhoto } from '../../../components/ui/MemberPhoto';
import { AppText } from '../../../components/ui/AppText';
import { chatPersonPhotoPath } from '../photo';
import type { ChatPerson } from '../types';
import { ChatRoleBadge } from './ChatRoleBadge';

export function ChatPersonRow({
  person,
  selected,
  onPress,
}: {
  person: ChatPerson;
  selected?: boolean;
  onPress: () => void;
}) {
  const theme = useTheme();
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityState={{ selected: Boolean(selected) }}
      accessibilityLabel={person.displayName}
      onPress={onPress}
      style={{
        alignItems: 'center',
        backgroundColor: theme.colors.surface,
        borderColor: selected ? theme.colors.accent : theme.colors.border,
        borderRadius: 16,
        borderWidth: 1,
        flexDirection: 'row',
        gap: 12,
        minHeight: 68,
        paddingHorizontal: 12,
        paddingVertical: 10,
      }}
    >
      <MemberPhoto label={person.displayName} path={chatPersonPhotoPath(person.userId, person.hasPhoto)} size={44} />
      <View style={{ flex: 1, gap: 4 }}>
        <AppText variant="label">{person.displayName}</AppText>
        <ChatRoleBadge role={person.role} />
      </View>
      <View style={{
        alignItems: 'center',
        borderColor: selected ? theme.colors.accent : theme.colors.border,
        borderRadius: 999,
        borderWidth: 2,
        height: 22,
        justifyContent: 'center',
        width: 22,
      }}>
        {selected ? <View style={{ backgroundColor: theme.colors.accent, borderRadius: 999, height: 12, width: 12 }} /> : null}
      </View>
    </Pressable>
  );
}
