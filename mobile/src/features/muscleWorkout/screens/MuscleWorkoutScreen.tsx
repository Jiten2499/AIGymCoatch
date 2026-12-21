import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useMutation, useQuery } from '@tanstack/react-query';
import { useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Pressable, ScrollView, View, type ScrollViewInstance } from 'react-native';
import { SafeAreaView, useSafeAreaInsets } from 'react-native-safe-area-context';
import { Chevron } from '../../../app/navigation/TabGlyph';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { AiSparkIcon } from '../../../components/ui/AiSparkIcon';
import { AppButton } from '../../../components/ui/AppButton';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { FeatureGate } from '../../../components/access/FeatureGate';
import { featureCodes, isFeatureEnabled } from '../../../constants/access';
import { errorText } from '../../../services/api/problem';
import { createProgram, startProgram } from '../../fitness/api/fitness.api';
import { tenantKey } from '../../fitness/api/keys';
import { useFitnessAssessment } from '../../assessment/api/assessment.queries';
import { useWorkspaceProfile } from '../../profile/workspaceProfile.queries';
import { useFitnessProfile, useTenantId } from '../../fitness/api/queries';
import type { FitnessGoalType, FitnessLevel } from '../../fitness/types';
import { useWorkspaceFeatures } from '../../licensing/api/featureQuery';
import { useAiFeatureGate } from '../../licensing/useAiFeatureGate';
import type { MuscleGroupId } from '../../muscles/catalog';
import { generateMuscleWorkout, matchMuscleExercises, type MuscleWorkoutExercise, type MuscleWorkoutPreview } from '../api/muscleWorkout.api';
import { AnatomyMap } from '../components/AnatomyMap';
import { OptionDropdown } from '../components/OptionDropdown';
import { MuscleWorkoutPreviewCard } from '../components/MuscleWorkoutPreview';
import { durationOptions, goalOptions, snapDuration, toggleMuscle } from '../selection';
import type { AnatomySex } from '../vendor/musclemap/diagrams';

type Props = NativeStackScreenProps<AppStackParamList, 'MuscleWorkout'>;

const viewControl = { flex: 1, paddingHorizontal: 4 };

function anatomySex(gender: string | null | undefined): AnatomySex {
  return gender?.trim().toLowerCase() === 'female' ? 'female' : 'male';
}

export function MuscleWorkoutScreen({ navigation }: Props) {
  const theme = useTheme();
  const { t } = useTranslation();
  const insets = useSafeAreaInsets();
  const scrollRef = useRef<ScrollViewInstance>(null);
  const tenantId = useTenantId();
  const profile = useFitnessProfile();
  const assessment = useFitnessAssessment();
  const workspace = useWorkspaceProfile();
  const sex = anatomySex(assessment.data?.gender ?? workspace.data?.gender);
  const features = useWorkspaceFeatures();
  const gate = useAiFeatureGate(featureCodes.aiMuscleWorkout, { title: t('muscleWorkout.upgradeTitle'), message: t('muscleWorkout.upgradeMessage') });
  const showGenerate = isFeatureEnabled(features.data, featureCodes.aiMuscleWorkout) || gate.locked;
  const [view, setView] = useState<'front' | 'back'>('front');
  const [selected, setSelected] = useState<MuscleGroupId[]>([]);
  const [goal, setGoal] = useState<FitnessGoalType | null>(null);
  const [level, setLevel] = useState<FitnessLevel | null>(null);
  const [duration, setDuration] = useState<number | null>(null);
  const [equipment, setEquipment] = useState<string[]>([]);
  const [openMenu, setOpenMenu] = useState<'goal' | 'level' | 'duration' | 'equipment' | null>(null);
  const [preview, setPreview] = useState<MuscleWorkoutPreview | null>(null);
  const [footerHeight, setFooterHeight] = useState(96);
  const chosenGoal = goal ?? (goalOptions.includes(profile.data?.primaryGoal as typeof goalOptions[number]) ? profile.data!.primaryGoal : 'MuscleGain');
  const chosenLevel = level ?? profile.data?.fitnessLevel ?? 'Intermediate';
  const chosenDuration = duration ?? snapDuration(profile.data?.preferredWorkoutDuration);
  const equipmentCatalog = useQuery({
    queryKey: tenantKey(tenantId, 'muscleWorkout', 'equipment'),
    enabled: Boolean(tenantId),
    staleTime: 5 * 60 * 1000,
    queryFn: ({ signal }) => matchMuscleExercises({ targetMuscleGroupIds: [], experienceLevel: chosenLevel, equipment: [] }, signal),
  });
  const matches = useQuery({
    queryKey: tenantKey(tenantId, 'muscleWorkout', 'matches', selected.join(','), chosenLevel, equipment.join(',')),
    enabled: Boolean(tenantId) && selected.length > 0,
    queryFn: ({ signal }) => matchMuscleExercises({ targetMuscleGroupIds: selected, experienceLevel: chosenLevel, equipment }, signal),
  });
  const equipmentNames = equipmentCatalog.data?.equipment?.length ? equipmentCatalog.data.equipment : matches.data?.equipment ?? [];
  const generate = useMutation({
    mutationFn: () => generateMuscleWorkout({ targetMuscleGroupIds: selected, fitnessGoal: chosenGoal, experienceLevel: chosenLevel, durationMinutes: chosenDuration, equipment }),
    onSuccess: (result) => setPreview(result),
  });
  const save = useMutation({
    mutationFn: async (startAfter: boolean) => {
      if (!preview) {
        throw new Error('missing');
      }
      const program = await createProgram({
        name: preview.title,
        description: preview.description,
        goalType: chosenGoal,
        difficulty: chosenLevel,
        durationWeeks: 1,
        frequencyPerWeek: 1,
        days: [{
          dayNumber: 1,
          name: preview.title,
          description: preview.description,
          restDay: false,
          exercises: preview.exercises.map((exercise) => ({
            exerciseId: exercise.exerciseId,
            sets: exercise.sets,
            targetReps: exercise.reps,
            targetDurationSeconds: exercise.durationSeconds,
            targetDistance: null,
            targetWeight: null,
            restSeconds: exercise.restSeconds,
            notes: exercise.notes,
          })),
        }],
      });
      if (!startAfter) {
        return { programId: program.id, sessionId: null as string | null };
      }
      const session = await startProgram(program.id, program.days[0]?.id ?? null);
      return { programId: program.id, sessionId: session.id };
    },
    onSuccess: (result) => {
      if (result.sessionId) {
        navigation.navigate('WorkoutSession', { sessionId: result.sessionId });
        return;
      }
      navigation.navigate('WorkoutPlan', { programId: result.programId });
    },
  });

  const updateExercises = (exercises: MuscleWorkoutExercise[]) => {
    setPreview((current) => (current ? { ...current, exercises } : current));
  };

  return (
    <FeatureGate code={featureCodes.muscleWorkout}>
    <SafeAreaView edges={['top']} style={{ backgroundColor: theme.colors.background, flex: 1 }}>
    <View style={{ gap: theme.spacing.sm, paddingHorizontal: theme.spacing.xl, paddingTop: theme.spacing.sm }}>
      <View style={{ alignItems: 'center', flexDirection: 'row', minHeight: theme.control.minTouch }}>
        <Pressable accessibilityLabel={t('common.back')} accessibilityRole="button" onPress={() => navigation.goBack()} style={{ paddingRight: theme.spacing.md, paddingVertical: theme.spacing.sm }}>
          <Chevron color={theme.colors.text} direction="left" />
        </Pressable>
        <AppText accessibilityRole="header" style={{ flex: 1, textAlign: 'center' }} variant="title">{t('muscleWorkout.title')}</AppText>
        <View style={{ width: 28 }} />
      </View>
      <AppText tone="muted">{t('muscleWorkout.subtitle')}</AppText>
      <View style={{ flexDirection: 'row', gap: theme.spacing.sm, paddingBottom: theme.spacing.sm }}>
        <AppButton label={t('muscleWorkout.front')} onPress={() => setView('front')} style={viewControl} variant={view === 'front' ? 'primary' : 'secondary'} />
        <AppButton label={t('muscleWorkout.back')} onPress={() => setView('back')} style={viewControl} variant={view === 'back' ? 'primary' : 'secondary'} />
      </View>
    </View>
    <ScrollView ref={scrollRef} contentContainerStyle={{ gap: theme.spacing.lg, paddingHorizontal: theme.spacing.xl, paddingBottom: (preview ? theme.spacing.xl + insets.bottom : footerHeight + theme.spacing.md) + (openMenu === 'equipment' ? 240 : 0) }}>
      <View style={{ borderColor: theme.colors.border, borderRadius: theme.radius.lg, borderWidth: 1, marginHorizontal: -theme.spacing.xl, overflow: 'hidden' }}>
        {assessment.isFetched ? <AnatomyMap onToggle={(id) => { setSelected((current) => toggleMuscle(current, id)); setPreview(null); }} selected={selected} sex={sex} view={view} /> : null}
      </View>
      <OptionDropdown label={t('muscleWorkout.goal')} onSelect={(id) => setGoal(id as FitnessGoalType)} onToggle={() => setOpenMenu((current) => current === 'goal' ? null : 'goal')} open={openMenu === 'goal'} options={goalOptions.map((id) => ({ id, label: t(`journey.goalType.${id}`) }))} selected={chosenGoal} testID="dropdown-goal" />
      <OptionDropdown label={t('muscleWorkout.level')} onSelect={(id) => setLevel(id as FitnessLevel)} onToggle={() => setOpenMenu((current) => current === 'level' ? null : 'level')} open={openMenu === 'level'} options={(['Beginner', 'Intermediate', 'Advanced'] as const).map((id) => ({ id, label: t(`journey.fitnessLevel.${id}`) }))} selected={chosenLevel} testID="dropdown-level" />
      <OptionDropdown label={t('muscleWorkout.duration')} onSelect={(id) => setDuration(Number(id))} onToggle={() => setOpenMenu((current) => current === 'duration' ? null : 'duration')} open={openMenu === 'duration'} options={durationOptions.map((id) => ({ id: String(id), label: t('muscleWorkout.minutes', { count: id }) }))} selected={String(chosenDuration)} testID="dropdown-duration" />
      <OptionDropdown emptyLabel={t('muscleWorkout.equipmentAny')} label={t('muscleWorkout.equipment')} onSelect={(id) => setEquipment((current) => current.includes(id) ? current.filter((value) => value !== id) : [...current, id])} onToggle={() => { const opening = openMenu !== 'equipment'; setOpenMenu(opening ? 'equipment' : null); if (opening) { requestAnimationFrame(() => scrollRef.current?.scrollToEnd({ animated: true })); } }} open={openMenu === 'equipment'} options={equipmentNames.map((id) => ({ id, label: id }))} selected={equipment} testID="dropdown-equipment" />
      {selected.length > 0 && matches.data && matches.data.primary.length === 0 && matches.data.secondary.length === 0 ? <AppText tone="muted">{t('muscleWorkout.noExercises')}</AppText> : null}
      {matches.data && matches.data.unsupportedMuscles.length > 0 ? <AppText tone="muted">{t('muscleWorkout.unsupported', { muscles: matches.data.unsupportedMuscles.map((id) => t(`muscleWorkout.muscle.${id}`)).join(', ') })}</AppText> : null}
      {matches.data && (matches.data.primary.length > 0 || matches.data.secondary.length > 0) ? (
        <AppCard style={{ gap: theme.spacing.xs }}>
          <AppText variant="label">{t('muscleWorkout.matching')}</AppText>
          {matches.data.primary.slice(0, 5).map((exercise) => <AppText key={exercise.exerciseId}>{exercise.name}</AppText>)}
          {matches.data.secondary.slice(0, 3).map((exercise) => <AppText key={exercise.exerciseId} tone="muted">{exercise.name} · {t('muscleWorkout.secondary')}</AppText>)}
        </AppCard>
      ) : null}
      {preview ? (
        <MuscleWorkoutPreviewCard
          onChange={updateExercises}
          onRegenerate={() => { if (!generate.isPending) generate.mutate(); }}
          onSave={() => save.mutate(false)}
          onStart={() => save.mutate(true)}
          preview={preview}
          saving={save.isPending}
        />
      ) : null}
      {save.isError ? <AppText accessibilityRole="alert" tone="danger">{errorText(save.error, t('common.offline'))}</AppText> : null}
    </ScrollView>
    {preview || !showGenerate ? null : (
      <View onLayout={(event) => setFooterHeight(event.nativeEvent.layout.height)} style={{ gap: theme.spacing.sm, paddingHorizontal: theme.spacing.xl, paddingBottom: theme.spacing.md + insets.bottom, paddingTop: theme.spacing.sm }}>
        {generate.isError ? <AppText accessibilityRole="alert" tone="danger">{t('muscleWorkout.failed')}</AppText> : null}
        {generate.isError ? <AppText tone="muted">{errorText(generate.error, t('common.offline'))}</AppText> : null}
        <AppButton
          disabled={selected.length === 0 || generate.isPending}
          icon={(color) => <AiSparkIcon color={color} />}
          label={t('muscleWorkout.generate')}
          loading={generate.isPending}
          onPress={gate.guard(() => { if (selected.length > 0 && !generate.isPending) generate.mutate(); })}
        />
      </View>
    )}
    {gate.dialog}
    </SafeAreaView>
    </FeatureGate>
  );
}

