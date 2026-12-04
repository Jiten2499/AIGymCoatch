import { Pressable, ScrollView } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';
import { addDays } from '../dates';

export function DaySelector({ value, today, onChange, todayLabel }: { value: string; today: string; onChange: (date: string) => void; todayLabel: string }) {
  const theme = useTheme();
  const days = Array.from({ length: 7 }, (_, index) => addDays(today, index - 5));
  return (
    <ScrollView horizontal showsHorizontalScrollIndicator={false} contentContainerStyle={{ gap: 8 }}>
      {days.map((day) => {
        const selected = day === value;
        const label = day === today ? todayLabel : day.slice(5);
        return (
          <Pressable
            key={day}
            accessibilityRole="button"
            accessibilityState={{ selected }}
            onPress={() => onChange(day)}
            style={{
              backgroundColor: selected ? theme.colors.accent : theme.colors.surface,
              borderColor: theme.colors.border,
              borderRadius: 14,
              borderWidth: 1,
              minWidth: 64,
              paddingHorizontal: 12,
              paddingVertical: 10,
            }}
          >
            <AppText style={{ color: selected ? theme.colors.onAccent : theme.colors.text, fontWeight: '600', textAlign: 'center' }}>{label}</AppText>
          </Pressable>
        );
      })}
    </ScrollView>
  );
}

export { addDays };
