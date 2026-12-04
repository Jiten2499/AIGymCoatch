import { Pressable, TextInput, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { TrainerIcon } from '../../trainers/icons';

export function ChatComposer({
  value,
  onChangeText,
  onSend,
  onAttach,
  placeholder,
  attachLabel,
  sendLabel,
  bottomInset,
}: {
  value: string;
  onChangeText: (value: string) => void;
  onSend: () => void;
  onAttach: () => void;
  placeholder: string;
  attachLabel: string;
  sendLabel: string;
  bottomInset: number;
}) {
  const theme = useTheme();
  const canSend = value.trim().length > 0;
  return (
    <View style={{
      backgroundColor: theme.colors.background,
      borderTopColor: theme.colors.border,
      borderTopWidth: 1,
      flexDirection: 'row',
      gap: 10,
      paddingBottom: bottomInset,
      paddingHorizontal: 12,
      paddingTop: 10,
    }}>
      <Pressable
        accessibilityLabel={attachLabel}
        accessibilityRole="button"
        onPress={onAttach}
        style={{ alignItems: 'center', backgroundColor: theme.colors.surface, borderColor: theme.colors.border, borderRadius: 22, borderWidth: 1, height: 44, justifyContent: 'center', width: 44 }}
      >
        <TrainerIcon color={theme.colors.muted} name="plus" size={18} />
      </Pressable>
      <View style={{ backgroundColor: theme.colors.surface, borderColor: theme.colors.border, borderRadius: 22, borderWidth: 1, flex: 1, justifyContent: 'center', minHeight: 44, paddingHorizontal: 14 }}>
        <TextInput
          accessibilityLabel={placeholder}
          multiline
          onChangeText={onChangeText}
          placeholder={placeholder}
          placeholderTextColor={theme.colors.muted}
          style={{ color: theme.colors.text, fontSize: 15, maxHeight: 110, paddingVertical: 10 }}
          value={value}
        />
      </View>
      <Pressable
        accessibilityLabel={sendLabel}
        accessibilityRole="button"
        disabled={!canSend}
        onPress={onSend}
        style={{
          alignItems: 'center',
          backgroundColor: canSend ? theme.colors.accent : theme.colors.surfaceMuted,
          borderRadius: 22,
          height: 44,
          justifyContent: 'center',
          opacity: canSend ? 1 : 0.7,
          width: 44,
        }}
      >
        <TrainerIcon color={canSend ? theme.colors.onAccent : theme.colors.muted} name="send" size={18} />
      </Pressable>
    </View>
  );
}
