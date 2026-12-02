import { View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppButton } from '../../../components/ui/AppButton';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { formatClock } from './useRestTimer';

type RestTimerCardProps = {
  remaining: number;
  paused: boolean;
  nextLabel: string;
  onAdd15: () => void;
  onSkip: () => void;
  onTogglePause: () => void;
};

export function RestTimerCard({ remaining, paused, nextLabel, onAdd15, onSkip, onTogglePause }: RestTimerCardProps) {
  const theme = useTheme();
  const { t } = useTranslation();

  return (
    <AppCard style={{ backgroundColor: theme.colors.surfaceMuted, borderColor: theme.colors.accent, gap: theme.spacing.md }}>
      <AppText tone="accent" variant="caption">
        {t('journey.restTime').toUpperCase()}
      </AppText>
      <AppText variant="display" style={{ textAlign: 'center' }}>
        {formatClock(remaining)}
      </AppText>
      <AppText tone="muted" style={{ textAlign: 'center' }}>
        {nextLabel}
      </AppText>
      <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: theme.spacing.sm }}>
        <View style={{ flex: 1, minWidth: 100 }}>
          <AppButton label={t('journey.add15')} onPress={onAdd15} variant="secondary" />
        </View>
        <View style={{ flex: 1, minWidth: 100 }}>
          <AppButton label={paused ? t('journey.resumeTimer') : t('journey.pauseTimer')} onPress={onTogglePause} variant="secondary" />
        </View>
        <View style={{ flex: 1, minWidth: 100 }}>
          <AppButton label={t('journey.skipRest')} onPress={onSkip} />
        </View>
      </View>
    </AppCard>
  );
}
