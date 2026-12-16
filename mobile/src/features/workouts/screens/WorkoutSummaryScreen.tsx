import type { NativeStackScreenProps } from '@react-navigation/native-stack';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ScrollView, View } from 'react-native';
import type { AppStackParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AiSparkIcon } from '../../../components/ui/AiSparkIcon';
import { AppButton } from '../../../components/ui/AppButton';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { errorText } from '../../../services/api/problem';
import { useExercise, useSession } from '../../fitness/api/queries';
import { featureCodes } from '../../../constants/access';
import { useWorkspaceFeatures } from '../../licensing/api/featureQuery';
import { useAiFeatureGate } from '../../licensing/useAiFeatureGate';

type Props = NativeStackScreenProps<AppStackParamList, 'WorkoutSummary'>;

export function WorkoutSummaryScreen({ navigation, route }: Props) {
  const theme = useTheme();
  const { t } = useTranslation();
  const session = useSession(route.params.sessionId);
  const features = useWorkspaceFeatures();
  const [shareDismissed, setShareDismissed] = useState(false);
  const insightAllowed = features.data?.[featureCodes.aiProgressInsights] === true;
  const communityEnabled = features.data?.[featureCodes.community] === true;
  const insightGate = useAiFeatureGate(featureCodes.aiProgressInsights, { title: t('journey.insightUpgradeTitle'), message: t('journey.insightRequiresSubscription') });
  const coachGate = useAiFeatureGate(featureCodes.aiCoach, { title: t('journey.coachUpgradeTitle'), message: t('journey.coachRequiresSubscription') });
  const data = session.data;
  const sets = data?.exercises.reduce((total, exercise) => total + exercise.sets.length, 0) ?? 0;
  const minutes = data?.durationSeconds ? Math.max(1, Math.round(data.durationSeconds / 60)) : null;

  return (
    <ScreenState empty={session.isSuccess && !data} emptyBody={t('journey.noSummary')} emptyTitle={t('journey.summaryTitle')} error={session.isError ? errorText(session.error, t('common.offline')) : null} loading={session.isLoading} onRetry={() => void session.refetch()}>
      <ScrollView contentContainerStyle={{ gap: theme.spacing.lg, padding: theme.spacing.xl }}>
        <View style={{ alignItems: 'center', gap: theme.spacing.xs }}>
          <View style={{ alignItems: 'center', backgroundColor: theme.colors.accent, borderRadius: 28, height: 56, justifyContent: 'center', width: 56 }}>
            <AppText style={{ color: theme.colors.onAccent }} variant="title">✓</AppText>
          </View>
          <AppText variant="display">{t('community.summaryTitle')}</AppText>
          <AppText tone="muted">{t('community.summaryBody')}</AppText>
        </View>
        {communityEnabled && data?.status === 'Completed' && !shareDismissed ? (
          <AppCard style={{ gap: theme.spacing.sm }}>
            <AppText variant="label">{t('community.shareTitle')}</AppText>
            <AppText>{t('community.shareBody')}</AppText>
            <AppButton label={t('community.shareNow')} onPress={() => navigation.navigate('CommunityCompose', { postType: 'Workout', sessionId: route.params.sessionId })} />
            <AppButton label={t('community.notNow')} onPress={() => setShareDismissed(true)} variant="secondary" />
          </AppCard>
        ) : null}
        <AppCard style={{ backgroundColor: theme.colors.surfaceMuted, borderColor: theme.colors.accent, gap: theme.spacing.sm }}>
          <AppText>{t('journey.exercisesDone', { count: data?.exercises.length ?? 0 })}</AppText>
          <AppText>{t('journey.setsDone', { count: sets })}</AppText>
          {minutes !== null ? <AppText>{t('journey.durationDone', { count: minutes })}</AppText> : null}
        </AppCard>
        {data?.exercises.map((exercise) => <SummaryExercise exerciseId={exercise.exerciseId} key={exercise.id} sets={exercise.sets.length} />)}
        <AppText tone="muted" variant="caption">{t('journey.safety')}</AppText>
        <View style={{ gap: theme.spacing.sm }}>
          {features.isSuccess && (insightAllowed || insightGate.locked) ? <AppButton icon={(color) => <AiSparkIcon color={color} />} label={t('workoutReview.reviewWithAi')} onPress={insightGate.guard(() => navigation.navigate('WorkoutReview', { sessionId: route.params.sessionId, autoGenerate: true }))} /> : null}
          {features.isSuccess && !insightAllowed && !insightGate.locked ? <AppText tone="muted">{t('journey.featureDisabled')}</AppText> : null}
          {features.isSuccess && (features.data?.[featureCodes.aiCoach] === true || coachGate.locked) ? <AppButton label={t('coach.ask')} onPress={coachGate.guard(() => navigation.navigate('AiCoach'))} variant="secondary" /> : null}
          {insightGate.dialog}
          {coachGate.dialog}
          {data?.workoutProgramId ? <AppButton label={t('journey.openCalendar')} onPress={() => navigation.navigate('PlanCalendar', { programId: data.workoutProgramId ?? '' })} variant="secondary" /> : null}
          <AppButton label={t('nav.progress')} onPress={() => navigation.navigate('Tabs', { screen: 'Progress' })} variant="secondary" />
          <AppButton label={t('journey.historyTitle')} onPress={() => navigation.navigate('WorkoutHistory')} variant="secondary" />
          <AppButton label={t('journey.backHome')} onPress={() => navigation.navigate('Tabs', { screen: 'Dashboard' })} />
        </View>
      </ScrollView>
    </ScreenState>
  );
}

function SummaryExercise({ exerciseId, sets }: { exerciseId: string; sets: number }) {
  const detail = useExercise(exerciseId);
  const { t } = useTranslation();
  return <AppText>{detail.data?.name ?? t('common.loading')} · {t('journey.setsDone', { count: sets })}</AppText>;
}
