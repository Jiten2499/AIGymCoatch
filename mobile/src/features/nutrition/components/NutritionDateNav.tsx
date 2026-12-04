import { Pressable, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { Chevron } from '../../../app/navigation/TabGlyph';
import { AppText } from '../../../components/ui/AppText';
import { addDays } from '../dates';

export function NutritionDateNav({
  value,
  today,
  todayLabel,
  onChange,
  formatLabel,
}: {
  value: string;
  today: string;
  todayLabel: string;
  onChange: (date: string) => void;
  formatLabel: (date: string, isToday: boolean) => string;
}) {
  const theme = useTheme();
  const isToday = value === today;
  return (
    <View style={{ alignItems: 'center', backgroundColor: theme.colors.surface, borderColor: theme.colors.border, borderRadius: theme.radius.lg, borderWidth: 1, flexDirection: 'row', justifyContent: 'space-between', paddingHorizontal: theme.spacing.sm, paddingVertical: theme.spacing.sm }}>
      <Pressable
        accessibilityLabel="Previous day"
        accessibilityRole="button"
        hitSlop={8}
        onPress={() => onChange(addDays(value, -1))}
        style={{ alignItems: 'center', height: theme.control.minTouch, justifyContent: 'center', width: theme.control.minTouch }}
      >
        <Chevron color={theme.colors.text} direction="left" />
      </Pressable>
      <AppText style={{ fontWeight: '600' }} variant="label">{formatLabel(value, isToday)}</AppText>
      <Pressable
        accessibilityLabel="Next day"
        accessibilityRole="button"
        disabled={isToday}
        hitSlop={8}
        onPress={() => { if (!isToday) onChange(addDays(value, 1)); }}
        style={{ alignItems: 'center', height: theme.control.minTouch, justifyContent: 'center', opacity: isToday ? 0.35 : 1, width: theme.control.minTouch }}
      >
        <Chevron color={theme.colors.text} direction="right" />
      </Pressable>
    </View>
  );
}
