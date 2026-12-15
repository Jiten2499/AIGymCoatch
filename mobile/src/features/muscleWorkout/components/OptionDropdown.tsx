import { Pressable, ScrollView, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';

type Option = { id: string; label: string };

type Props = {
  label: string;
  options: readonly Option[];
  selected: string | readonly string[];
  emptyLabel?: string;
  open: boolean;
  onToggle: () => void;
  onSelect: (id: string) => void;
  testID: string;
};

export function OptionDropdown({ label, options, selected, emptyLabel = '', open, onToggle, onSelect, testID }: Props) {
  const theme = useTheme();
  const multiple = Array.isArray(selected);
  const selectedIds = multiple ? selected : [selected];
  const chosen = options.filter((option) => selectedIds.includes(option.id));
  const display = chosen.length > 0 ? chosen.map((option) => option.label).join(', ') : emptyLabel;

  return (
    <View style={{ gap: theme.spacing.sm, zIndex: open ? theme.zIndex.dropdown : 0 }}>
      <AppText variant="label">{label}</AppText>
      <Pressable
        accessibilityLabel={`${label}, ${display}`}
        accessibilityRole="button"
        accessibilityState={{ expanded: open }}
        onPress={onToggle}
        testID={testID}
        style={{
          alignItems: 'center',
          backgroundColor: theme.colors.surface,
          borderColor: theme.colors.border,
          borderRadius: theme.radius.md,
          borderWidth: 1,
          flexDirection: 'row',
          gap: theme.spacing.md,
          minHeight: theme.control.minTouch,
          paddingHorizontal: theme.spacing.md,
          paddingVertical: theme.spacing.sm,
        }}
      >
        <AppText numberOfLines={1} style={{ flex: 1 }}>{display}</AppText>
        <AppText tone="muted">{open ? '▴' : '▾'}</AppText>
      </Pressable>
      {open ? (
        <ScrollView
          accessibilityRole="menu"
          keyboardShouldPersistTaps="handled"
          nestedScrollEnabled
          style={{
            backgroundColor: theme.colors.surface,
            borderColor: theme.colors.border,
            borderRadius: theme.radius.md,
            borderWidth: 1,
            maxHeight: 240,
          }}
          contentContainerStyle={{ gap: theme.spacing.xs, padding: theme.spacing.sm }}
        >
          {options.map((option) => {
            const active = selectedIds.includes(option.id);
            return (
              <Pressable
                accessibilityRole="menuitem"
                accessibilityState={{ selected: active }}
                key={option.id}
                onPress={() => {
                  onSelect(option.id);
                  if (!multiple) {
                    onToggle();
                  }
                }}
                style={{
                  alignItems: 'center',
                  backgroundColor: active ? theme.colors.surfaceMuted : theme.colors.surface,
                  borderRadius: theme.radius.md,
                  flexDirection: 'row',
                  gap: theme.spacing.md,
                  minHeight: theme.control.minTouch,
                  paddingHorizontal: theme.spacing.md,
                }}
              >
                <AppText style={{ flex: 1 }} tone={active ? 'accent' : 'default'}>{option.label}</AppText>
              </Pressable>
            );
          })}
        </ScrollView>
      ) : null}
    </View>
  );
}
