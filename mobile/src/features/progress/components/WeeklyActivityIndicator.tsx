import { View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';
import type { WeekDayMark } from '../progressMath';

export function WeeklyActivityIndicator({ days }: { days: WeekDayMark[] }) {
  const theme = useTheme();
  return (
    <View style={{ flexDirection: 'row', justifyContent: 'space-between' }}>
      {days.map((day) => {
        const filled = day.completed;
        return (
          <View key={day.key} style={{ alignItems: 'center', gap: 6 }}>
            <AppText tone="muted" variant="caption">{day.label}</AppText>
            <View
              accessibilityLabel={`${day.label}${filled ? ' completed' : day.isFuture ? ' upcoming' : ''}`}
              style={{
                alignItems: 'center',
                backgroundColor: filled ? theme.colors.accent : theme.colors.surfaceMuted,
                borderColor: day.isToday ? theme.colors.accent : theme.colors.border,
                borderRadius: 16,
                borderWidth: day.isToday || !filled ? 1 : 0,
                height: 32,
                justifyContent: 'center',
                opacity: day.isFuture && !filled ? 0.55 : 1,
                width: 32,
              }}
            >
              {filled ? <AppText style={{ color: theme.colors.onAccent, fontWeight: '700' }}>✓</AppText> : null}
            </View>
          </View>
        );
      })}
    </View>
  );
}
