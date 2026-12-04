import { View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';
import type { ChatRole } from '../types';

export function ChatRoleBadge({ role }: { role: ChatRole | string }) {
  const theme = useTheme();
  return (
    <View style={{ alignSelf: 'flex-start', backgroundColor: theme.colors.surfaceMuted, borderRadius: 999, paddingHorizontal: 8, paddingVertical: 2 }}>
      <AppText style={{ color: theme.colors.muted, fontSize: 11, fontWeight: '600' }}>{role}</AppText>
    </View>
  );
}
