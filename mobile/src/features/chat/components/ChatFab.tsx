import { Pressable } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { TrainerIcon } from '../../trainers/icons';

export function ChatFab({ label, onPress, bottomOffset = 16 }: { label: string; onPress: () => void; bottomOffset?: number }) {
  const theme = useTheme();
  const insets = useSafeAreaInsets();
  return (
    <Pressable
      accessibilityLabel={label}
      accessibilityRole="button"
      onPress={onPress}
      style={{
        alignItems: 'center',
        backgroundColor: theme.colors.accent,
        borderRadius: 28,
        bottom: Math.max(insets.bottom, 8) + bottomOffset,
        elevation: 4,
        height: 56,
        justifyContent: 'center',
        position: 'absolute',
        right: 20,
        shadowColor: '#000',
        shadowOpacity: 0.2,
        shadowRadius: 8,
        width: 56,
        zIndex: 2,
      }}
    >
      <TrainerIcon color={theme.colors.onAccent} name="plus" size={24} />
    </Pressable>
  );
}
