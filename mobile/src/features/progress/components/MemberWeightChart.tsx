import { useState } from 'react';
import { View } from 'react-native';
import Svg, { Circle, Line, Polyline, Text as SvgText } from 'react-native-svg';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';

type Point = { date: string; weight: number };

export function MemberWeightChart({ points, unit }: { points: Point[]; unit: string }) {
  const theme = useTheme();
  const [width, setWidth] = useState(0);
  const height = 168;

  if (points.length < 2) {
    return null;
  }

  return (
    <View accessibilityLabel={`Weight chart ${points.length} points`} onLayout={(event) => setWidth(event.nativeEvent.layout.width)}>
      {width > 0 ? (
        <ChartSvg
          accent={theme.colors.accent}
          grid={theme.colors.border}
          height={height}
          muted={theme.colors.muted}
          points={points}
          themeColor={theme.colors.text}
          width={width}
        />
      ) : null}
      <AppText tone="muted" variant="caption">
        {points[0].date} → {points[points.length - 1].date} · {unit}
      </AppText>
    </View>
  );
}

function ChartSvg({
  points,
  width,
  height,
  themeColor,
  grid,
  accent,
  muted,
}: {
  points: Point[];
  width: number;
  height: number;
  themeColor: string;
  grid: string;
  accent: string;
  muted: string;
}) {
  const padLeft = 32;
  const padRight = 8;
  const padTop = 12;
  const padBottom = 24;
  const innerWidth = Math.max(width - padLeft - padRight, 1);
  const innerHeight = height - padTop - padBottom;
  const weights = points.map((point) => point.weight);
  const min = Math.min(...weights);
  const max = Math.max(...weights);
  const span = max - min || 1;
  const xAt = (index: number) => padLeft + (index / (points.length - 1)) * innerWidth;
  const yAt = (weight: number) => padTop + (1 - (weight - min) / span) * innerHeight;
  const coordinates = points.map((point, index) => `${xAt(index)},${yAt(point.weight)}`).join(' ');
  const ticks = [max, (max + min) / 2, min];

  return (
    <Svg height={height} width={width}>
      {ticks.map((tick, index) => (
        <Line key={`g-${index}`} stroke={grid} strokeWidth={1} x1={padLeft} x2={width - padRight} y1={yAt(tick)} y2={yAt(tick)} />
      ))}
      {ticks.map((tick, index) => (
        <SvgText key={`t-${index}`} fill={muted} fontSize={10} x={0} y={yAt(tick) + 3}>
          {String(Math.round(tick * 10) / 10)}
        </SvgText>
      ))}
      <Polyline fill="none" points={coordinates} stroke={accent} strokeLinejoin="round" strokeWidth={3} />
      {points.map((point, index) => (
        <Circle key={`${point.date}-${index}`} cx={xAt(index)} cy={yAt(point.weight)} fill={themeColor === accent ? accent : accent} r={4} />
      ))}
    </Svg>
  );
}
