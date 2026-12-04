import { View } from 'react-native';
import Svg, { Circle } from 'react-native-svg';
import { useTheme } from '../../app/providers/ThemeProvider';
import { AppText } from '../../components/ui/AppText';

export function ProgressRing({ percent, size = 96 }: { percent: number; size?: number }) {
  const theme = useTheme();
  const value = Math.max(0, Math.min(100, Math.round(percent)));
  const stroke = 8;
  const radius = (size - stroke) / 2;
  const circumference = 2 * Math.PI * radius;
  const progress = value / 100;
  const offset = circumference * (1 - progress);

  return (
    <View accessibilityLabel={`${value}%`} style={{ height: size, width: size }}>
      <Svg height={size} width={size}>
        <Circle
          cx={size / 2}
          cy={size / 2}
          fill="none"
          r={radius}
          stroke={theme.colors.surfaceMuted}
          strokeWidth={stroke}
        />
        {value > 0 ? (
          <Circle
            cx={size / 2}
            cy={size / 2}
            fill="none"
            r={radius}
            stroke={theme.colors.accent}
            strokeDasharray={`${circumference} ${circumference}`}
            strokeDashoffset={offset}
            strokeLinecap="round"
            strokeWidth={stroke}
            transform={`rotate(-90 ${size / 2} ${size / 2})`}
          />
        ) : null}
      </Svg>
      <View style={{ alignItems: 'center', bottom: 0, justifyContent: 'center', left: 0, position: 'absolute', right: 0, top: 0 }}>
        <AppText variant="title">{value}%</AppText>
      </View>
    </View>
  );
}

export function StatTile({ label, value }: { label: string; value: string }) {
  const theme = useTheme();
  return (
    <View style={{ backgroundColor: theme.colors.surfaceMuted, borderColor: theme.colors.border, borderRadius: theme.radius.md, borderWidth: 1, flex: 1, gap: theme.spacing.xs, minHeight: theme.control.minTouch, padding: theme.spacing.md }}>
      <AppText variant="label">{value}</AppText>
      <AppText tone="muted">{label}</AppText>
    </View>
  );
}

export function SectionTitle({ title }: { title: string }) {
  return <AppText variant="label">{title}</AppText>;
}
