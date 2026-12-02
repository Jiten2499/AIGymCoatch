import { Pressable, View } from 'react-native';
import { useTheme } from '../../app/providers/ThemeProvider';
import { AppText } from '../../components/ui/AppText';

type SelectionCardProps = {
  title: string;
  description?: string;
  icon?: string;
  selected: boolean;
  onPress: () => void;
  mode?: 'radio' | 'checkbox';
  fullWidth?: boolean;
  testID?: string;
};

export function SelectionCard({ title, description, icon, selected, onPress, mode = 'radio', fullWidth = false, testID }: SelectionCardProps) {
  const theme = useTheme();
  return (
    <Pressable
      accessibilityRole={mode}
      accessibilityState={{ checked: selected, selected }}
      onPress={onPress}
      testID={testID}
      style={({ pressed }) => ({
        flexBasis: fullWidth ? '100%' : '47%',
        flexGrow: 1,
        gap: theme.spacing.xs,
        minHeight: theme.control.minTouch + 12,
        padding: theme.spacing.lg,
        borderWidth: selected ? 2 : 1,
        borderColor: selected ? theme.colors.accent : theme.colors.border,
        backgroundColor: selected ? theme.colors.surfaceMuted : theme.colors.surface,
        borderRadius: theme.radius.lg,
        opacity: pressed ? 0.85 : 1,
      })}
    >
      <View style={{ alignItems: 'center', flexDirection: 'row', gap: theme.spacing.sm, justifyContent: 'space-between' }}>
        <View style={{ alignItems: 'center', flexDirection: 'row', flex: 1, gap: theme.spacing.sm }}>
          {icon ? <AppText variant="title">{icon}</AppText> : null}
          <AppText variant="label" style={{ flex: 1 }}>{title}</AppText>
        </View>
        {selected ? <AppText tone="accent" variant="label">✓</AppText> : null}
      </View>
      {description ? <AppText tone="muted" variant="caption">{description}</AppText> : null}
    </Pressable>
  );
}
