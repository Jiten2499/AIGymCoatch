import { View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';
import { FoodCategoryIcon, type FoodIconKind } from './FoodCategoryIcon';

const barTone: Record<string, string> = {
  protein: '#7CFFB2',
  carbohydrates: '#C4A1FF',
  fat: '#FFB86B',
};

export function MacroProgressCard({
  label,
  consumed,
  target,
  unit = 'g',
  icon = 'protein',
  toneKey = 'protein',
}: {
  label: string;
  consumed: number;
  target: number;
  unit?: string;
  icon?: FoodIconKind;
  toneKey?: keyof typeof barTone | string;
}) {
  const theme = useTheme();
  const ratio = target > 0 ? Math.min(1, consumed / target) : 0;
  const percent = target > 0 ? Math.round(ratio * 100) : 0;
  const bar = barTone[toneKey] ?? theme.colors.accent;
  return (
    <View
      accessibilityLabel={`${label} ${Math.round(consumed)} of ${Math.round(target)} ${unit}, ${percent} percent`}
      style={{ backgroundColor: theme.colors.surface, borderColor: theme.colors.border, borderRadius: theme.radius.lg, borderWidth: 1, flex: 1, gap: theme.spacing.sm, minWidth: 0, padding: theme.spacing.md }}
    >
      <FoodCategoryIcon kind={icon} size="sm" />
      <AppText numberOfLines={1} variant="caption">{label}</AppText>
      <AppText numberOfLines={1} style={{ fontWeight: '700' }} variant="label">{Math.round(consumed)} / {Math.round(target)} {unit}</AppText>
      <View style={{ backgroundColor: theme.colors.surfaceMuted, borderRadius: theme.radius.pill, height: 6, overflow: 'hidden' }}>
        <View style={{ backgroundColor: bar, height: '100%', width: `${ratio * 100}%` }} />
      </View>
      <AppText tone="muted" variant="caption">{percent}%</AppText>
    </View>
  );
}
