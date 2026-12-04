import { Pressable, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';

export function QuantityStepper({
  value,
  onChange,
  step = 0.5,
  min = 0.5,
  max = 20,
}: {
  value: number;
  onChange: (value: number) => void;
  step?: number;
  min?: number;
  max?: number;
}) {
  const theme = useTheme();
  const round = (next: number) => Math.round(next * 100) / 100;
  return (
    <View style={{ alignItems: 'center', flexDirection: 'row', gap: theme.spacing.md }}>
      <Pressable
        accessibilityLabel="Decrease quantity"
        accessibilityRole="button"
        onPress={() => onChange(round(Math.max(min, value - step)))}
        style={{ alignItems: 'center', backgroundColor: theme.colors.surfaceMuted, borderRadius: theme.radius.md, height: 44, justifyContent: 'center', width: 44 }}
      >
        <AppText style={{ fontSize: 22, fontWeight: '700' }}>−</AppText>
      </Pressable>
      <AppText style={{ minWidth: 56, textAlign: 'center' }} variant="title">{value.toFixed(1)}</AppText>
      <Pressable
        accessibilityLabel="Increase quantity"
        accessibilityRole="button"
        onPress={() => onChange(round(Math.min(max, value + step)))}
        style={{ alignItems: 'center', backgroundColor: theme.colors.surfaceMuted, borderRadius: theme.radius.md, height: 44, justifyContent: 'center', width: 44 }}
      >
        <AppText style={{ fontSize: 22, fontWeight: '700' }}>+</AppText>
      </Pressable>
    </View>
  );
}
