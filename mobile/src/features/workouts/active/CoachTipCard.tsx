import { View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { formatNoteLine, parseExerciseNote } from '../workoutDayFormat';

type CoachTipCardProps = {
  instructions: string | null | undefined;
  notes: string | null | undefined;
};

export function CoachTipCard({ instructions, notes }: CoachTipCardProps) {
  const theme = useTheme();
  const { t } = useTranslation();
  const { rpe, tip } = parseExerciseNote(notes);
  const body = (instructions?.split('\n').map((line) => line.trim()).filter(Boolean)[0] ?? tip) || null;
  const meta = formatNoteLine(rpe, tip && tip !== body ? tip : null);
  if (!body && !meta) {
    return null;
  }

  return (
    <AppCard style={{ backgroundColor: theme.colors.surfaceMuted, borderColor: theme.colors.border, gap: theme.spacing.xs, padding: theme.spacing.md }}>
      <AppText tone="accent" variant="caption">
        {t('journey.coachTip').toUpperCase()}
      </AppText>
      {body ? <AppText>{body}</AppText> : null}
      {meta ? (
        <AppText tone="muted" variant="caption">
          {meta}
        </AppText>
      ) : null}
    </AppCard>
  );
}
