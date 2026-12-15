import { Pressable, View } from 'react-native';
import Svg, { Path } from 'react-native-svg';
import { useTranslation } from 'react-i18next';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppButton } from '../../../components/ui/AppButton';
import { AiSparkIcon } from '../../../components/ui/AiSparkIcon';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import type { WorkoutProgram } from '../../fitness/types';

type CurrentProgramCardProps = {
  program: WorkoutProgram | null;
  completedDays: number;
  onOpenPlan: () => void;
  onContinue: () => void;
  onGenerate: () => void;
};

function Chevron({ color }: { color: string }) {
  return (
    <Svg height={18} viewBox="0 0 24 24" width={18}>
      <Path d="M9 6l6 6-6 6" fill="none" stroke={color} strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.8} />
    </Svg>
  );
}

export function CurrentProgramCard({ program, completedDays, onOpenPlan, onContinue, onGenerate }: CurrentProgramCardProps) {
  const theme = useTheme();
  const { t } = useTranslation();

  if (!program) {
    return (
      <AppCard style={{ backgroundColor: theme.colors.surfaceMuted, borderColor: theme.colors.border }}>
        <AppText tone="accent" variant="caption">{t('journey.planCard').toUpperCase()}</AppText>
        <AppText tone="muted">{t('journey.noWorkout')}</AppText>
        <AppButton icon={(color) => <AiSparkIcon color={color} />} label={t('journey.generateAi')} onPress={onGenerate} />
      </AppCard>
    );
  }

  const totalDays = program.days.length > 0
    ? Math.max(program.days.length, ...program.days.map((day) => day.dayNumber))
    : Math.max(program.durationWeeks * 7, 1);
  const currentDay = Math.min(Math.max(completedDays, 0), totalDays);
  const percent = totalDays > 0 ? Math.round((currentDay / totalDays) * 100) : 0;

  return (
    <AppCard style={{ backgroundColor: theme.colors.surfaceMuted, borderColor: theme.colors.border, gap: theme.spacing.md }}>
      <Pressable
        accessibilityLabel={t('journey.quickPlan')}
        accessibilityRole="button"
        onPress={onOpenPlan}
        style={{ alignItems: 'center', flexDirection: 'row', justifyContent: 'space-between' }}
      >
        <AppText tone="accent" variant="caption">{t('journey.planCard').toUpperCase()}</AppText>
        <Chevron color={theme.colors.muted} />
      </Pressable>

      <AppText variant="title">{program.name}</AppText>

      <View style={{ gap: theme.spacing.sm }}>
        <View style={{ alignItems: 'center', flexDirection: 'row', justifyContent: 'space-between' }}>
          <AppText tone="muted" variant="caption">
            {t('journey.planDay', { current: currentDay, total: totalDays })}
          </AppText>
          <AppText tone="accent" variant="caption">
            {t('journey.planPercent', { percent })}
          </AppText>
        </View>
        <View style={{ backgroundColor: theme.colors.border, borderRadius: theme.radius.pill, height: 6, overflow: 'hidden' }}>
          <View style={{ backgroundColor: theme.colors.accent, borderRadius: theme.radius.pill, height: '100%', width: `${percent}%` }} />
        </View>
      </View>

      <AppText tone="muted" variant="caption">{t('journey.planNextReady')}</AppText>
      <AppButton label={t('journey.continueProgram')} onPress={onContinue} />
    </AppCard>
  );
}
