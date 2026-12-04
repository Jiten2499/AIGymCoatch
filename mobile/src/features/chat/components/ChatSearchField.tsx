import { Pressable, TextInput, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { TrainerIcon } from '../../trainers/icons';

export function ChatSearchField({
  value,
  onChangeText,
  placeholder,
  accessibilityLabel,
  clearLabel,
}: {
  value: string;
  onChangeText: (value: string) => void;
  placeholder: string;
  accessibilityLabel: string;
  clearLabel: string;
}) {
  const theme = useTheme();
  return (
    <View style={{ alignItems: 'center', backgroundColor: theme.colors.surface, borderColor: theme.colors.border, borderRadius: 14, borderWidth: 1, flexDirection: 'row', gap: 10, minHeight: 48, paddingHorizontal: 14 }}>
      <TrainerIcon color={theme.colors.muted} name="search" size={18} />
      <TextInput
        accessibilityLabel={accessibilityLabel}
        onChangeText={onChangeText}
        placeholder={placeholder}
        placeholderTextColor={theme.colors.muted}
        style={{ color: theme.colors.text, flex: 1, fontSize: 15, paddingVertical: 10 }}
        value={value}
      />
      {value ? (
        <Pressable accessibilityLabel={clearLabel} accessibilityRole="button" hitSlop={8} onPress={() => onChangeText('')}>
          <TrainerIcon color={theme.colors.muted} name="close" size={16} />
        </Pressable>
      ) : null}
    </View>
  );
}
