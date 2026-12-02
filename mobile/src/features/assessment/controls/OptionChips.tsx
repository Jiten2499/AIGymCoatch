import { Pressable, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';
import { FormField } from '../../../components/forms/FormField';

type Option = { value: string; label: string };

export function OptionChips({
  label,
  value,
  options,
  onChange,
  required,
  error,
}: {
  label: string;
  value: string;
  options: readonly Option[];
  onChange: (value: string) => void;
  required?: boolean;
  error?: string;
}) {
  const theme = useTheme();
  return (
    <FormField error={error} label={label} required={required}>
      <View accessibilityRole="radiogroup" style={{ flexDirection: 'row', flexWrap: 'wrap', gap: theme.spacing.sm }}>
        {options.map((option) => {
          const selected = option.value === value;
          return (
            <Pressable
              accessibilityRole="radio"
              accessibilityState={{ selected }}
              key={option.value}
              onPress={() => onChange(option.value)}
              style={{
                alignItems: 'center',
                backgroundColor: selected ? theme.colors.accent : theme.colors.surface,
                borderColor: selected ? theme.colors.accent : theme.colors.border,
                borderRadius: theme.radius.lg,
                borderWidth: 1,
                justifyContent: 'center',
                minHeight: theme.control.minTouch,
                minWidth: 56,
                paddingHorizontal: theme.spacing.lg,
              }}
            >
              <AppText style={{ color: selected ? theme.colors.onAccent : theme.colors.text }} variant="label">
                {option.label}
              </AppText>
            </Pressable>
          );
        })}
      </View>
    </FormField>
  );
}
