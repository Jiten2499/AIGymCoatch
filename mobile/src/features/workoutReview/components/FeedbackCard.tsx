import { View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';
import { tint, toneColor, type ReviewTone } from './reviewTones';

type Props = {
  tone: ReviewTone;
  title: string;
  glyph: string;
  items: readonly string[];
};

/** One titled list of AI feedback. Renders nothing when the AI returned no items, so no placeholder text appears. */
export function FeedbackCard({ tone, title, glyph, items }: Props) {
  const theme = useTheme();
  if (items.length === 0) {
    return null;
  }

  const color = toneColor(theme.colors, tone);
  return (
    <View
      accessibilityLabel={title}
      accessibilityRole="summary"
      style={{ backgroundColor: tint(color), borderColor: color, borderRadius: theme.radius.lg, borderWidth: 1, gap: theme.spacing.sm, padding: theme.spacing.lg }}
    >
      <AppText accessibilityRole="header" style={{ color }} variant="label">{title}</AppText>
      {items.map((item) => (
        <View key={item} style={{ flexDirection: 'row', gap: theme.spacing.sm }}>
          <AppText accessibilityElementsHidden importantForAccessibility="no" style={{ color }}>{glyph}</AppText>
          <AppText style={{ flex: 1 }}>{item}</AppText>
        </View>
      ))}
    </View>
  );
}
