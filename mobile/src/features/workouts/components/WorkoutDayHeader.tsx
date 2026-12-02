import type { ReactNode } from 'react';
import { View } from 'react-native';
import Svg, { Path } from 'react-native-svg';
import { useTranslation } from 'react-i18next';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppText } from '../../../components/ui/AppText';
import type { ProgramDay, WorkoutProgram } from '../../fitness/types';
import { ScenePhoto } from '../../plan/heroes';
import { estimateDayMinutes, focusFromDayName } from '../workoutDayFormat';

type WorkoutDayHeaderProps = {
  program: WorkoutProgram;
  day: ProgramDay;
};

function SummaryBadge({ icon, label }: { icon: ReactNode; label: string }) {
  const theme = useTheme();
  return (
    <View
      style={{
        alignItems: 'center',
        backgroundColor: theme.colors.surfaceMuted,
        borderRadius: theme.radius.pill,
        flexDirection: 'row',
        gap: theme.spacing.xs,
        paddingHorizontal: theme.spacing.md,
        paddingVertical: theme.spacing.sm,
      }}
    >
      {icon}
      <AppText tone="accent" variant="caption">{label}</AppText>
    </View>
  );
}

function ClockIcon({ color }: { color: string }) {
  return (
    <Svg height={14} viewBox="0 0 24 24" width={14}>
      <Path d="M12 7v5l3 2" fill="none" stroke={color} strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.8} />
      <Path d="M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18" fill="none" stroke={color} strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.8} />
    </Svg>
  );
}

function DumbbellIcon({ color }: { color: string }) {
  return (
    <Svg height={14} viewBox="0 0 24 24" width={14}>
      <Path d="M6 8v8M18 8v8M4 10v4M20 10v4M6 12h12" fill="none" stroke={color} strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.8} />
    </Svg>
  );
}

function BoltIcon({ color }: { color: string }) {
  return (
    <Svg height={14} viewBox="0 0 24 24" width={14}>
      <Path d="M13 2 4 14h7l-1 8 9-12h-7z" fill="none" stroke={color} strokeLinecap="round" strokeLinejoin="round" strokeWidth={1.8} />
    </Svg>
  );
}

export function WorkoutDayHeader({ program, day }: WorkoutDayHeaderProps) {
  const theme = useTheme();
  const { t } = useTranslation();
  const totalDays = Math.max(program.days.length, day.dayNumber);
  const minutes = estimateDayMinutes(day.exercises);
  const focus = focusFromDayName(day.name);
  const description = day.description?.replace(/^\d{4}-\d{2}-\d{2}\.?\s*/, '').trim() || null;
  const accent = theme.colors.accent;

  return (
    <View style={{ gap: theme.spacing.sm + 2 }}>
      {!day.restDay ? <ScenePhoto height={128} label={day.name} showPlay={false} /> : null}
      <View style={{ gap: 2 }}>
        <AppText tone="accent" variant="caption">
          {t('journey.dayFocus', { current: day.dayNumber, total: totalDays, focus }).toUpperCase()}
        </AppText>
        <AppText variant="title">{day.name}</AppText>
        {description ? <AppText tone="muted" variant="caption">{description}</AppText> : null}
        {day.restDay ? <AppText tone="muted">{t('journey.restDay')}</AppText> : null}
      </View>
      {!day.restDay ? (
        <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: theme.spacing.sm }}>
          <SummaryBadge icon={<ClockIcon color={accent} />} label={t('journey.durationBadge', { count: minutes })} />
          <SummaryBadge icon={<DumbbellIcon color={accent} />} label={t('journey.exercisesDone', { count: day.exercises.length })} />
          <SummaryBadge icon={<BoltIcon color={accent} />} label={focus.charAt(0) + focus.slice(1).toLowerCase()} />
        </View>
      ) : null}
    </View>
  );
}
