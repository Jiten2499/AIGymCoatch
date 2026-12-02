import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { View } from 'react-native';
import { FormField } from '../../../components/forms/FormField';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { AppTextInput } from '../../../components/ui/AppTextInput';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { fitnessLevels } from '../../fitness/types';
import { CardGrid } from '../AssessmentFields';
import { OptionChips } from '../controls/OptionChips';
import { SelectionCard } from '../SelectionCard';
import { assessmentGoals } from '../types';
import { issueMessage, type DraftEditor } from '../wizard';

const goalIcons: Record<string, string> = {
  WeightLoss: '🔥',
  MuscleGain: '💪',
  Recomposition: '⚖️',
  WeightMaintenance: '🎯',
  Strength: '🏋️',
  Endurance: '🏃',
  GeneralFitness: '✨',
  AthleticPerformance: '🏆',
};

const levelIcons: Record<string, string> = {
  Beginner: '🌱',
  Intermediate: '⚡',
  Advanced: '🚀',
};

export function GoalsStep({ draft, issues, patch }: DraftEditor) {
  const { t } = useTranslation();
  const theme = useTheme();
  const secondaryOptions = assessmentGoals
    .filter((value) => value !== draft.primaryGoal)
    .map((value) => ({ value, label: t(`assessment.goals.${value}`) }));

  return (
    <View style={{ gap: theme.spacing.lg }}>
      <AppCard style={{ backgroundColor: theme.colors.surfaceMuted, borderColor: theme.colors.accent }}>
        <AppText tone="accent" variant="label">{t('assessment.goalSetupEyebrow')}</AppText>
        <AppText variant="title">{t('assessment.workoutWelcomeTitle')}</AppText>
        <AppText tone="muted">{t('assessment.workoutWelcomeBody')}</AppText>
        <AppText tone="muted" variant="caption">{t('assessment.time')}</AppText>
      </AppCard>

      <GoalSection number="1" title={t('assessment.primaryGoal')} hint={t('assessment.primaryGoalHint')} required>
        <CardGrid>
          {assessmentGoals.map((value) => (
            <SelectionCard
              description={t(`assessment.goalHints.${value}`)}
              icon={goalIcons[value]}
              key={value}
              onPress={() => patch((current) => ({
                ...current,
                primaryGoal: value,
                secondaryGoal: current.secondaryGoal === value ? '' : current.secondaryGoal,
              }))}
              selected={draft.primaryGoal === value}
              title={t(`assessment.goals.${value}`)}
            />
          ))}
        </CardGrid>
        {issueMessage(issues, 'primaryGoal') ? <AppText accessibilityRole="alert" tone="danger" variant="caption">{t(issueMessage(issues, 'primaryGoal') ?? '')}</AppText> : null}
        {draft.primaryGoal ? (
          <View style={{ backgroundColor: theme.colors.surfaceMuted, borderRadius: theme.radius.md, gap: theme.spacing.xs, padding: theme.spacing.md }}>
            <AppText tone="accent" variant="caption">{t('assessment.selectedFocus')}</AppText>
            <AppText variant="label">{goalIcons[draft.primaryGoal]} {t(`assessment.goals.${draft.primaryGoal}`)}</AppText>
          </View>
        ) : null}
      </GoalSection>

      <GoalSection number="2" title={t('assessment.secondaryGoalOptional')} hint={t('assessment.secondaryGoalHint')}>
        <OptionChips
          label={t('assessment.secondaryGoal')}
          onChange={(value) => patch((current) => ({ ...current, secondaryGoal: value }))}
          options={[{ value: '', label: t('assessment.none') }, ...secondaryOptions]}
          value={draft.secondaryGoal}
        />
      </GoalSection>

      <GoalSection number="3" title={t('assessment.goalTimeline')} hint={t('assessment.goalTimelineHint')}>
        <OptionChips
          label={t('assessment.chooseTimeline')}
          onChange={(value) => patch((current) => ({ ...current, goalTimeline: value }))}
          options={['OneMonth', 'ThreeMonths', 'SixMonths', 'TwelveMonths', 'Custom'].map((value) => ({ value, label: t(`assessment.timelines.${value}`) }))}
          value={draft.goalTimeline}
        />
        {draft.goalTimeline === 'Custom' ? (
          <FormField error={issueMessage(issues, 'customGoalTimelineDays') ? t(issueMessage(issues, 'customGoalTimelineDays') ?? '') : undefined} label={t('assessment.customDays')} required>
            <AppTextInput invalid={Boolean(issueMessage(issues, 'customGoalTimelineDays'))} keyboardType="number-pad" onChangeText={(value) => patch((current) => ({ ...current, customGoalTimelineDays: value }))} value={draft.customGoalTimelineDays} />
          </FormField>
        ) : null}
      </GoalSection>

      <GoalSection number="4" title={t('assessment.fitnessLevel')} hint={t('assessment.fitnessLevelHint')} required>
        <CardGrid>
          {fitnessLevels.map((value) => (
            <SelectionCard
              description={t(`assessment.levelHints.${value}`)}
              fullWidth
              icon={levelIcons[value]}
              key={value}
              onPress={() => patch((current) => ({ ...current, fitnessLevel: value }))}
              selected={draft.fitnessLevel === value}
              title={t(`journey.fitnessLevel.${value}`)}
            />
          ))}
        </CardGrid>
        {issueMessage(issues, 'fitnessLevel') ? <AppText accessibilityRole="alert" tone="danger" variant="caption">{t(issueMessage(issues, 'fitnessLevel') ?? '')}</AppText> : null}
      </GoalSection>

      <GoalSection number="5" title={t('assessment.planEmphasis')} hint={t('assessment.planEmphasisHint')}>
        <OptionChips
          label={t('assessment.priority')}
          onChange={(value) => patch((current) => ({ ...current, priority: value }))}
          options={['FatLoss', 'MuscleDevelopment', 'Strength', 'OverallFitness'].map((value) => ({ value, label: t(`assessment.priorities.${value}`) }))}
          value={draft.priority}
        />
        <FormField hint={t('assessment.goalDescriptionHint')} label={t('assessment.goalDescription')}>
          <AppTextInput
            multiline
            onChangeText={(value) => patch((current) => ({ ...current, goalDescription: value }))}
            placeholder={t('assessment.goalDescriptionPlaceholder')}
            style={{ minHeight: 96, paddingTop: theme.spacing.md, textAlignVertical: 'top' }}
            value={draft.goalDescription}
          />
        </FormField>
      </GoalSection>
    </View>
  );
}

function GoalSection({ number, title, hint, required = false, children }: { number: string; title: string; hint: string; required?: boolean; children: ReactNode }) {
  const theme = useTheme();
  return (
    <AppCard>
      <View style={{ alignItems: 'flex-start', flexDirection: 'row', gap: theme.spacing.md }}>
        <View style={{ alignItems: 'center', backgroundColor: theme.colors.accent, borderRadius: theme.radius.pill, height: 28, justifyContent: 'center', width: 28 }}>
          <AppText style={{ color: theme.colors.onAccent }} variant="label">{number}</AppText>
        </View>
        <View style={{ flex: 1, gap: theme.spacing.xs }}>
          <AppText variant="label">{title}{required ? <AppText tone="danger" variant="label"> *</AppText> : null}</AppText>
          <AppText tone="muted" variant="caption">{hint}</AppText>
        </View>
      </View>
      {children}
    </AppCard>
  );
}
