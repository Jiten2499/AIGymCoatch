import { Pressable, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AppButton } from '../../../components/ui/AppButton';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { formatNumber } from '../../../services/localization/format';
import { nutritionGoals, type NutritionGoalKind, type NutritionGoalPace, type NutritionGoalsAssessment } from '../types';

export function AssessmentSummaryCard({
  assessment,
  needsRecalculation,
  onEdit,
  language,
}: {
  assessment: NutritionGoalsAssessment | undefined;
  needsRecalculation: boolean;
  onEdit: () => void;
  language: string;
}) {
  const theme = useTheme();
  const { t } = useTranslation();
  return (
    <AppCard>
      <View style={{ alignItems: 'center', flexDirection: 'row', justifyContent: 'space-between' }}>
        <AppText variant="label">{t('nutrition.goals.assessmentTitle')}</AppText>
        <AppButton label={t('nutrition.goals.editAssessment')} onPress={onEdit} variant="secondary" />
      </View>
      {assessment?.assessmentExists ? (
        <View style={{ gap: theme.spacing.xs }}>
          <MetaRow label={t('nutrition.goals.age')} value={assessment.ageYears == null ? t('assessment.missing') : String(assessment.ageYears)} />
          <MetaRow label={t('nutrition.goals.height')} value={assessment.heightCm == null ? t('assessment.missing') : `${formatNumber(assessment.heightCm, language)} cm`} />
          <MetaRow label={t('nutrition.goals.weight')} value={assessment.weightKg == null ? t('assessment.missing') : `${formatNumber(assessment.weightKg, language)} kg`} />
          <MetaRow label={t('nutrition.goals.activity')} value={assessment.activityLevel ? t(`journey.activityLevel.${assessment.activityLevel}`) : t('assessment.missing')} />
          {needsRecalculation ? <AppText tone="accent">{t('nutrition.goals.needsRecalculation')}</AppText> : null}
        </View>
      ) : (
        <AppText tone="muted">{t('nutrition.goals.noAssessment')}</AppText>
      )}
    </AppCard>
  );
}

export function GoalSelectorCard({
  goal,
  pace,
  allowedPaces,
  blocksAggressive,
  onSelectGoal,
  onSelectPace,
}: {
  goal: NutritionGoalKind;
  pace: NutritionGoalPace;
  allowedPaces: NutritionGoalPace[];
  blocksAggressive: boolean;
  onSelectGoal: (goal: NutritionGoalKind) => void;
  onSelectPace: (pace: NutritionGoalPace) => void;
}) {
  const theme = useTheme();
  const { t } = useTranslation();
  return (
    <AppCard>
      <AppText variant="label">{t('nutrition.goals.yourGoal')}</AppText>
      <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: theme.spacing.sm }}>
        {nutritionGoals.map((item) => {
          const selected = item === goal;
          return (
            <Pressable
              key={item}
              accessibilityRole="button"
              accessibilityState={{ selected }}
              onPress={() => onSelectGoal(item)}
              style={{
                backgroundColor: selected ? theme.colors.accent : theme.colors.surfaceMuted,
                borderRadius: theme.radius.md,
                flexGrow: 1,
                minWidth: '30%',
                paddingHorizontal: theme.spacing.md,
                paddingVertical: theme.spacing.md,
              }}
            >
              <AppText style={{ color: selected ? theme.colors.onAccent : theme.colors.text, fontWeight: '700', textAlign: 'center' }}>
                {t(`nutrition.goals.goal.${item}`)}
              </AppText>
            </Pressable>
          );
        })}
      </View>
      <AppText tone="muted" variant="caption">{t('nutrition.goals.pace')}</AppText>
      <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: theme.spacing.sm }}>
        {allowedPaces.map((item) => {
          const selected = item === pace;
          return (
            <Pressable
              key={item}
              accessibilityRole="button"
              accessibilityState={{ selected }}
              onPress={() => onSelectPace(item)}
              style={{
                backgroundColor: selected ? theme.colors.accent : theme.colors.surfaceMuted,
                borderRadius: theme.radius.pill,
                paddingHorizontal: theme.spacing.md,
                paddingVertical: theme.spacing.sm,
              }}
            >
              <AppText style={{ color: selected ? theme.colors.onAccent : theme.colors.text, fontWeight: '600' }}>
                {t(`nutrition.goals.paceValue.${item}`)}
              </AppText>
            </Pressable>
          );
        })}
      </View>
      {blocksAggressive && goal !== 'MaintainWeight' ? <AppText tone="danger">{t('nutrition.goals.aggressiveBlocked')}</AppText> : null}
    </AppCard>
  );
}

export function MetaRow({ label, value }: { label: string; value: string }) {
  return (
    <View style={{ flexDirection: 'row', justifyContent: 'space-between', gap: 12 }}>
      <AppText tone="muted">{label}</AppText>
      <AppText style={{ flexShrink: 1, textAlign: 'right' }}>{value}</AppText>
    </View>
  );
}
