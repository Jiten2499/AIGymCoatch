import { View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppButton } from '../../../components/ui/AppButton';

export function StickyPrimaryAction({
  label,
  loading,
  disabled,
  onPress,
}: {
  label: string;
  loading?: boolean;
  disabled?: boolean;
  onPress: () => void;
}) {
  const theme = useTheme();
  const insets = useSafeAreaInsets();
  return (
    <View
      style={{
        backgroundColor: theme.colors.background,
        borderTopColor: theme.colors.border,
        borderTopWidth: 1,
        paddingBottom: Math.max(insets.bottom, theme.spacing.md),
        paddingHorizontal: theme.spacing.xl,
        paddingTop: theme.spacing.md,
      }}
    >
      <AppButton disabled={disabled || loading} label={label} loading={loading} onPress={onPress} />
    </View>
  );
}
