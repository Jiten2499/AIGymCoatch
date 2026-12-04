import { View } from 'react-native';
import Svg, { Circle } from 'react-native-svg';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';

export function CalorieProgressRing({
  consumed,
  target,
  remaining,
  exceeded,
  remainingLabel,
  exceededLabel,
}: {
  consumed: number;
  target: number;
  remaining: number;
  exceeded: number;
  remainingLabel: string;
  exceededLabel: string;
  consumedLabel?: string;
  targetLabel?: string;
}) {
  const theme = useTheme();
  const size = 112;
  const stroke = 10;
  const radius = (size - stroke) / 2;
  const circumference = 2 * Math.PI * radius;
  const progress = target > 0 ? Math.min(1, consumed / target) : 0;
  const offset = circumference * (1 - progress);
  const percent = target > 0 ? Math.min(999, Math.round((consumed / target) * 100)) : 0;

  return (
    <View style={{ alignItems: 'center', flexDirection: 'row', gap: theme.spacing.lg }}>
      <View style={{ height: size, width: size }}>
        <Svg height={size} width={size}>
          <Circle cx={size / 2} cy={size / 2} fill="none" r={radius} stroke={theme.colors.surfaceMuted} strokeWidth={stroke} />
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
        </Svg>
        <View style={{ alignItems: 'center', bottom: 0, justifyContent: 'center', left: 0, position: 'absolute', right: 0, top: 0, paddingHorizontal: 8 }}>
          <AppText style={{ fontSize: 18, fontWeight: '700' }}>{Math.round(consumed).toLocaleString()}</AppText>
          <AppText tone="muted" variant="caption">of {Math.round(target).toLocaleString()}</AppText>
        </View>
      </View>
      <View style={{ flex: 1, gap: theme.spacing.sm, minWidth: 0 }}>
        {exceeded > 0 ? (
          <AppText tone="danger" variant="label">{exceededLabel}: {Math.round(exceeded)} kcal</AppText>
        ) : (
          <AppText variant="label">{remainingLabel} {Math.round(remaining)} kcal</AppText>
        )}
        <View style={{ backgroundColor: theme.colors.surfaceMuted, borderRadius: theme.radius.pill, height: 8, overflow: 'hidden' }}>
          <View style={{ backgroundColor: theme.colors.accent, height: '100%', width: `${Math.min(100, percent)}%` }} />
        </View>
        <AppText tone="muted" variant="caption">{percent}% of daily goal</AppText>
      </View>
    </View>
  );
}
