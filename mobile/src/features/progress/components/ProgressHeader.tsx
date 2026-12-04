import { View } from 'react-native';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';

export function ProgressHeader({ title, subtitle }: { title: string; subtitle: string }) {
  const theme = useTheme();
  return (
    <View style={{ gap: theme.spacing.xs }}>
      <AppText variant="title">{title}</AppText>
      <AppText tone="muted">{subtitle}</AppText>
    </View>
  );
}
