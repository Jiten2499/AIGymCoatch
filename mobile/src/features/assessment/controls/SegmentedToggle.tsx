import { Pressable, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';

type Option = { value: string; label: string };

export function SegmentedToggle({ value, options, onChange, label }: { value: string; options: readonly Option[]; onChange: (value: string) => void; label?: string }) {
  const theme = useTheme();
  return (
    <View accessibilityRole="tablist" style={{ gap: theme.spacing.sm }}>
      {label ? <AppText variant="label">{label}</AppText> : null}
      <View style={{ backgroundColor: theme.colors.surfaceMuted, borderRadius: theme.radius.pill, flexDirection: 'row', padding: 4 }}>
        {options.map((option) => {
          const selected = option.value === value;
          return (
            <Pressable
              accessibilityRole="tab"
              accessibilityState={{ selected }}
              key={option.value}
              onPress={() => onChange(option.value)}
              style={{
                backgroundColor: selected ? theme.colors.accent : 'transparent',
                borderRadius: theme.radius.pill,
                flex: 1,
                minHeight: theme.control.minTouch - 8,
                justifyContent: 'center',
                paddingHorizontal: theme.spacing.md,
              }}
            >
              <AppText style={{ color: selected ? theme.colors.onAccent : theme.colors.text, textAlign: 'center' }} variant="label">
                {option.label}
              </AppText>
            </Pressable>
          );
        })}
      </View>
    </View>
  );
}
