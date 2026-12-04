import { View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';

export function ProgressLoadingSkeleton() {
  const theme = useTheme();
  return (
    <View accessibilityLabel="Loading" style={{ gap: theme.spacing.md }}>
      {[0, 1, 2].map((index) => (
        <View
          key={index}
          style={{
            backgroundColor: theme.colors.surfaceMuted,
            borderRadius: theme.radius.lg,
            height: index === 0 ? 140 : 96,
            opacity: 0.7,
          }}
        />
      ))}
    </View>
  );
}
