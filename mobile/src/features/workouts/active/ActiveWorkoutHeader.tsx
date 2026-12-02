import { View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';

type ActiveWorkoutHeaderProps = {
  label: string;
  current: number;
  total: number;
  progress: number;
};

export function ActiveWorkoutHeader({ label, current, total, progress }: ActiveWorkoutHeaderProps) {
  const theme = useTheme();
  const { t } = useTranslation();
  const width = `${Math.round(Math.max(0, Math.min(1, progress)) * 100)}%`;

  return (
    <View style={{ gap: theme.spacing.sm }}>
      <View style={{ alignItems: 'center', flexDirection: 'row', justifyContent: 'space-between' }}>
        <AppText tone="accent" variant="caption" style={{ flex: 1 }}>
          {label}
        </AppText>
        <AppText tone="muted" variant="caption">
          {current} / {total}
        </AppText>
      </View>
      <View style={{ backgroundColor: theme.colors.border, borderRadius: theme.radius.pill, height: 6, overflow: 'hidden' }}>
        <View style={{ backgroundColor: theme.colors.accent, borderRadius: theme.radius.pill, height: '100%', width }} />
      </View>
      <AppText tone="muted" variant="caption">
        {t('journey.workoutProgress')}
      </AppText>
    </View>
  );
}
