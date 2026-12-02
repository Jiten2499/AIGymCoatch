import { useTranslation } from 'react-i18next';
import { View } from 'react-native';
import { AppButton } from '../../../components/ui/AppButton';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { ageYears } from '../draft';
import { lengthToDisplay, weightToDisplay } from '../units';
import type { DraftEditor, WorkoutStepId } from '../wizard';

type Props = DraftEditor & { onEdit: (step: WorkoutStepId) => void };

export function WorkoutReviewStep({ draft, onEdit }: Props) {
  const { t } = useTranslation();
  const imperial = draft.measurementUnit === 'Imperial';
  const sections: Array<{ step: WorkoutStepId; title: string; lines: string[] }> = [
    {
      step: 'goals',
      title: t('assessment.wizard.goals'),
      lines: [
        draft.primaryGoal ? t(`assessment.goals.${draft.primaryGoal}`) : t('assessment.missing'),
        draft.fitnessLevel ? t(`journey.fitnessLevel.${draft.fitnessLevel}`) : t('assessment.missing'),
      ],
    },
    {
      step: 'body',
      title: t('assessment.wizard.body'),
      lines: [
        ageYears(draft.dateOfBirth) == null ? t('assessment.missing') : t('assessment.age', { count: ageYears(draft.dateOfBirth) ?? 0 }),
        `${lengthToDisplay(draft.heightCm, draft.measurementUnit) || '—'} ${imperial ? 'in' : 'cm'}`,
        `${weightToDisplay(draft.currentWeightKg, draft.measurementUnit) || '—'} ${imperial ? 'lb' : 'kg'}`,
      ],
    },
    {
      step: 'activity',
      title: t('assessment.wizard.activity'),
      lines: [
        draft.lifestyle.activityLevel ? t(`journey.activityLevel.${draft.lifestyle.activityLevel}`) : t('assessment.missing'),
        draft.lifestyle.occupation || t('assessment.missing'),
      ],
    },
    {
      step: 'training',
      title: t('assessment.wizard.training'),
      lines: [
        draft.workout.location ? t(`assessment.locations.${draft.workout.location}`) : t('assessment.missing'),
        draft.workout.daysPerWeek ? t('assessment.reviewWorkout', { days: draft.workout.daysPerWeek, location: draft.workout.location || '—' }) : t('assessment.missing'),
        draft.health.hasInjuries ? t('assessment.injuryNoted') : t('assessment.noInjuryNoted'),
      ],
    },
  ];

  return (
    <View style={{ gap: 12 }}>
      <AppText variant="title">{t('assessment.reviewTitle')}</AppText>
      <AppText tone="muted">{t('assessment.reviewHint')}</AppText>
      {sections.map((section) => (
        <AppCard key={section.step}>
          <View style={{ flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between', gap: 12 }}>
            <AppText variant="label">{section.title}</AppText>
            <AppButton label={t('assessment.edit')} onPress={() => onEdit(section.step)} variant="secondary" />
          </View>
          {section.lines.map((line, index) => <AppText key={`${section.step}-${index}`} tone="muted">{line}</AppText>)}
        </AppCard>
      ))}
    </View>
  );
}
