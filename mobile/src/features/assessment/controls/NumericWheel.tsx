import { useEffect, useMemo, useRef } from 'react';
import { ScrollView, type NativeScrollEvent, type NativeSyntheticEvent, type ScrollViewInstance, View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';

const itemHeight = 44;
const visible = 5;

type NumericWheelProps = {
  value: number;
  min: number;
  max: number;
  step?: number;
  formatLabel?: (value: number) => string;
  onChange: (value: number) => void;
  accessibilityLabel?: string;
};

export function NumericWheel({ value, min, max, step = 1, formatLabel, onChange, accessibilityLabel }: NumericWheelProps) {
  const theme = useTheme();
  const listRef = useRef<ScrollViewInstance>(null);
  const values = useMemo(() => {
    const next: number[] = [];
    const scale = step < 1 ? Math.round(1 / step) : 1;
    for (let current = min; current <= max + step / 2; current = Math.round((current + step) * scale) / scale) {
      next.push(Number(current.toFixed(step < 1 ? 1 : 0)));
    }
    return next;
  }, [max, min, step]);

  const clamped = values.reduce((closest, item) => (Math.abs(item - value) < Math.abs(closest - value) ? item : closest), values[0] ?? min);
  const index = Math.max(0, values.indexOf(clamped));

  useEffect(() => {
    const timer = requestAnimationFrame(() => {
      listRef.current?.scrollTo({ y: index * itemHeight, animated: false });
    });
    return () => cancelAnimationFrame(timer);
  }, [index, values.length]);

  const onMomentumEnd = (event: NativeSyntheticEvent<NativeScrollEvent>) => {
    const nextIndex = Math.round(event.nativeEvent.contentOffset.y / itemHeight);
    const next = values[Math.max(0, Math.min(values.length - 1, nextIndex))];
    if (next != null && next !== value) {
      onChange(next);
    }
  };

  return (
    <View
      accessibilityLabel={accessibilityLabel}
      accessibilityRole="adjustable"
      accessibilityValue={{ min, max, now: clamped }}
      style={{ alignItems: 'center', height: itemHeight * visible, overflow: 'hidden' }}
    >
      <View
        pointerEvents="none"
        style={{
          backgroundColor: `${theme.colors.accent}33`,
          borderColor: theme.colors.accent,
          borderRadius: theme.radius.md,
          borderWidth: 1,
          height: itemHeight,
          left: 12,
          position: 'absolute',
          right: 12,
          top: itemHeight * 2,
          zIndex: 0,
        }}
      />
      <ScrollView
        contentContainerStyle={{ paddingVertical: itemHeight * 2 }}
        decelerationRate="fast"
        nestedScrollEnabled
        onMomentumScrollEnd={onMomentumEnd}
        onScrollEndDrag={onMomentumEnd}
        ref={listRef}
        showsVerticalScrollIndicator={false}
        snapToInterval={itemHeight}
        style={{ width: '100%', zIndex: 1 }}
      >
        {values.map((item) => {
          const selected = item === clamped;
          return (
            <View key={String(item)} style={{ alignItems: 'center', height: itemHeight, justifyContent: 'center' }}>
              <AppText tone={selected ? 'accent' : 'muted'} variant={selected ? 'title' : 'body'}>
                {formatLabel ? formatLabel(item) : String(item)}
              </AppText>
            </View>
          );
        })}
      </ScrollView>
    </View>
  );
}
