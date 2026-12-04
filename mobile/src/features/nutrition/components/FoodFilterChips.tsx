import { Pressable, ScrollView, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';

export function FoodFilterChips({
  options,
  value,
  onChange,
}: {
  options: { id: string; label: string }[];
  value: string;
  onChange: (id: string) => void;
}) {
  const theme = useTheme();
  return (
    <View style={{ height: 40 }}>
      <ScrollView
        horizontal
        showsHorizontalScrollIndicator={false}
        contentContainerStyle={{
          alignItems: 'center',
          gap: theme.spacing.sm,
          paddingRight: theme.spacing.md,
        }}
        style={{ flexGrow: 0 }}
      >
        {options.map((option) => {
          const selected = option.id === value;
          return (
            <Pressable
              key={option.id}
              accessibilityRole="button"
              accessibilityState={{ selected }}
              onPress={() => onChange(option.id)}
              style={{
                alignItems: 'center',
                alignSelf: 'center',
                backgroundColor: selected ? theme.colors.accent : theme.colors.surface,
                borderColor: selected ? theme.colors.accent : theme.colors.border,
                borderRadius: theme.radius.pill,
                borderWidth: 1,
                height: 36,
                justifyContent: 'center',
                paddingHorizontal: theme.spacing.md,
              }}
            >
              <AppText
                numberOfLines={1}
                style={{ color: selected ? theme.colors.onAccent : theme.colors.text, fontWeight: '600' }}
                variant="caption"
              >
                {option.label}
              </AppText>
            </Pressable>
          );
        })}
      </ScrollView>
    </View>
  );
}
