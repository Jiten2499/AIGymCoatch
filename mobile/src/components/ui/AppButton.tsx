import type { ReactNode } from 'react';
import { ActivityIndicator, Pressable, StyleSheet, View, type PressableProps } from 'react-native';
import { useTheme } from '../../app/providers/ThemeProvider';
import { AppText } from './AppText';

type AppButtonProps = Omit<PressableProps, 'children'> & {
  label: string;
  loading?: boolean;
  /** Renders before the label. Receives the label colour so the icon matches the button. */
  icon?: (color: string) => ReactNode;
  variant?: 'primary' | 'secondary';
};

export function AppButton({ label, icon, loading = false, variant = 'primary', disabled, style, ...rest }: AppButtonProps) {
  const theme = useTheme();
  const isDisabled = disabled || loading;
  const background = isDisabled ? theme.colors.surfaceMuted : variant === 'primary' ? theme.colors.accent : theme.colors.surfaceMuted;
  const labelColor = isDisabled ? theme.colors.muted : variant === 'primary' ? theme.colors.onAccent : theme.colors.text;
  return (
    <Pressable
      accessibilityLabel={label}
      accessibilityRole="button"
      accessibilityState={{ disabled: isDisabled, busy: loading }}
      disabled={isDisabled}
      style={(state) => [
        styles.button,
        { backgroundColor: background, borderRadius: theme.radius.pill, minHeight: theme.control.minTouch },
        typeof style === 'function' ? style(state) : style,
      ]}
      {...rest}
    >
      {loading ? <ActivityIndicator color={labelColor} /> : icon ? (
        <View style={styles.row}>
          {icon(labelColor)}
          <AppText variant="label" style={{ color: labelColor }}>{label}</AppText>
        </View>
      ) : <AppText variant="label" style={{ color: labelColor }}>{label}</AppText>}
    </Pressable>
  );
}

const styles = StyleSheet.create({
  row: {
    alignItems: 'center',
    flexDirection: 'row',
    gap: 8,
  },
  button: {
    alignItems: 'center',
    justifyContent: 'center',
    paddingHorizontal: 18,
  },
});
