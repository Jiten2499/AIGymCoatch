import type { CompositeNavigationProp } from '@react-navigation/native';
import type { BottomTabNavigationProp } from '@react-navigation/bottom-tabs';
import type { NativeStackNavigationProp } from '@react-navigation/native-stack';
import { useNavigation } from '@react-navigation/native';
import { useTranslation } from 'react-i18next';
import { ScrollView, View } from 'react-native';
import type { AppStackParamList, MemberTabParamList } from '../../../app/navigation/types';
import { useTheme } from '../../../app/providers/ThemeProvider';
import { ScreenState } from '../../../components/feedback/ScreenState';
import { AppButton } from '../../../components/ui/AppButton';
import { AppCard } from '../../../components/ui/AppCard';
import { AppText } from '../../../components/ui/AppText';
import { useMyProfilePhoto } from '../../profile/photo';
import { useWorkspaceProfile } from '../../profile/workspaceProfile.queries';
import { useMyMemberPhoto } from '../../members/myPhoto';
import { formatNumber, formatWeekdayDate } from '../../../services/localization/format';
import { errorText, isNotFound } from '../../../services/api/problem';
import { useFitnessAssessmentCompletion } from '../../assessment/api/assessment.queries';
import { useDashboard, useFitnessProfile, useProgram, usePrograms, useSessions } from '../../fitness/api/queries';
import { CoachPhoto } from '../../plan/heroes';
import { completedDayIds, nextTrainingDay } from '../../plan/planModel';
import { useSessionStore } from '../../../store/sessionStore';
import { useWorkspaceStore } from '../../../store/workspaceStore';
import { WorkspaceSwitcher } from '../../tenant/WorkspaceSwitcher';
import { applyAuth } from '../../../services/auth/session';
import { switchWorkspace } from '../../auth/api/auth.api';
import { fitnessGoalIcons } from '../../fitness/goalPresentation';
import { useWorkoutGenerateGate } from '../../plan/useWorkoutGenerateGate';
import { CurrentProgramCard } from '../components/CurrentProgramCard';
import { HomeCommunityPosts } from '../components/HomeCommunityPosts';
import { QuickAccessCard } from '../components/QuickAccessCard';

type DashboardNavigation = CompositeNavigationProp<
  BottomTabNavigationProp<MemberTabParamList, 'Dashboard'>,
  NativeStackNavigationProp<AppStackParamList>
>;

export function DashboardScreen() {
  const theme = useTheme();
  const { t, i18n } = useTranslation();
  const navigation = useNavigation<DashboardNavigation>();
  const user = useSessionStore((state) => state.user);
  const workspace = useWorkspaceProfile();
  const generateGate = useWorkoutGenerateGate();
  const photo = useMyProfilePhoto();
  const memberPhoto = useMyMemberPhoto();
  const current = useSessionStore((state) => state.currentTenant);
  const workspaces = useWorkspaceStore((state) => state.workspaces);
  const isTrainer = workspaces.some((workspace) => workspace.id === current?.id && workspace.roles.includes('Trainer'));
  const profile = useFitnessProfile();
  const assessmentCompletion = useFitnessAssessmentCompletion();
  const dashboard = useDashboard();
  const programs = usePrograms();
  const listedPlan = programs.data?.items[0] ?? null;
  const programDetail = useProgram(listedPlan?.id ?? '');
  const sessions = useSessions(1);
  // List endpoint omits days; use the detail payload for progress and day navigation.
  const activePlan = programDetail.data ?? listedPlan;
  const doneDays = activePlan && activePlan.days.length > 0
    ? completedDayIds(activePlan, sessions.data?.items ?? [])
    : new Set<string>();
  const nextDay = activePlan && activePlan.days.length > 0 ? nextTrainingDay(activePlan, doneDays) : null;
  const missingProfile = profile.isError && isNotFound(profile.error);
  const needsAssessment = missingProfile || (assessmentCompletion.data != null && !assessmentCompletion.data.isCompleted);
  const error = dashboard.isError ? errorText(dashboard.error, t('common.offline')) : null;
  const today = nextDay;
  const recent = dashboard.data?.recentWorkouts[0] ?? null;

  const continueProgram = () => {
    if (recent?.status === 'InProgress') {
      navigation.navigate('WorkoutSession', { sessionId: recent.id });
      return;
    }
    if (today && activePlan) {
      navigation.navigate('WorkoutDay', { programId: activePlan.id, dayId: today.id, dayNumber: today.dayNumber });
      return;
    }
    generateGate.openGenerate();
  };

  return (
    <ScreenState error={error} loading={dashboard.isLoading} onRetry={() => void dashboard.refetch()}>
      <ScrollView contentContainerStyle={{ gap: theme.spacing.lg, padding: theme.spacing.xl }}>
        <View style={{ alignItems: 'center', flexDirection: 'row', gap: theme.spacing.md }}>
          <View style={{ flex: 1, gap: theme.spacing.xs }}>
            <AppText tone="muted" variant="caption">{formatWeekdayDate(new Date(), i18n.language)}</AppText>
            <AppText variant="display">{t('journey.greeting', { name: workspace.data?.firstName || user?.firstName || '' })}</AppText>
            <AppText tone="muted">{t('journey.today')}</AppText>
          </View>
          <CoachPhoto uri={memberPhoto ?? photo.data} />
        </View>
        <WorkspaceSwitcher onSelect={(workspace) => void switchWorkspace(workspace.id, workspace.membershipId).then((response) => applyAuth(response))} />
        {isTrainer ? (
          <AppCard>
            <AppText variant="label">{t('trainerTargets.title')}</AppText>
            <AppText tone="muted">{t('trainerTargets.emptyBody')}</AppText>
            <AppButton label={t('trainerTargets.title')} onPress={() => navigation.navigate('MyTargets')} />
          </AppCard>
        ) : null}
        {needsAssessment ? (
          <AppCard>
            <AppText>{t('journey.profileEmpty')}</AppText>
            <AppButton label={t('journey.completeProfile')} onPress={() => navigation.navigate('FitnessAssessmentIntro')} />
          </AppCard>
        ) : null}
        <AppCard style={{ backgroundColor: theme.colors.surfaceMuted, borderColor: dashboard.data?.currentGoal ? theme.colors.accent : theme.colors.border }}>
          <View style={{ alignItems: 'center', flexDirection: 'row', gap: theme.spacing.md }}>
            <View style={{ alignItems: 'center', backgroundColor: theme.colors.surface, borderRadius: theme.radius.pill, height: 48, justifyContent: 'center', width: 48 }}>
              <AppText variant="title">{dashboard.data?.currentGoal ? fitnessGoalIcons[dashboard.data.currentGoal.goalType] : '🎯'}</AppText>
            </View>
            <View style={{ flex: 1, gap: theme.spacing.xs }}>
              <AppText tone="accent" variant="caption">{t('journey.currentGoal').toUpperCase()}</AppText>
              <AppText variant="title">{dashboard.data?.currentGoal ? t(`journey.goalType.${dashboard.data.currentGoal.goalType}`) : t('journey.noGoalTitle')}</AppText>
              <AppText tone="muted" variant="caption">
                {dashboard.data?.currentGoal
                  ? t(`journey.goalHints.${dashboard.data.currentGoal.goalType}`)
                  : t('journey.noGoal')}
              </AppText>
            </View>
          </View>
          {dashboard.data?.currentGoal?.targetValue != null ? (
            <AppText tone="muted">{t('journey.target')}: {dashboard.data.currentGoal.targetValue}</AppText>
          ) : null}
          <AppButton
            label={dashboard.data?.currentGoal ? t('journey.updateGoal') : t('journey.setGoal')}
            onPress={() => navigation.navigate('Fitness', { section: 'goal' })}
            variant="secondary"
          />
        </AppCard>
        <CurrentProgramCard
          program={activePlan}
          completedDays={doneDays.size}
          onOpenPlan={() => {
            if (activePlan) {
              navigation.navigate('WorkoutPlan', { programId: activePlan.id });
            }
          }}
          onContinue={continueProgram}
          onGenerate={generateGate.openGenerate}
        />
        <QuickAccessCard
          onAssessment={() => navigation.navigate('FitnessAssessmentIntro')}
          onProgress={() => navigation.navigate('Progress')}
          onNutrition={() => navigation.navigate('Nutrition')}
          onHistory={() => navigation.navigate('WorkoutHistory')}
          onMuscle={() => navigation.navigate('MuscleWorkout')}
        />
        {dashboard.data?.activeChallenge ? (
          <AppCard>
            <AppText variant="label">{t('nav.challenges')}</AppText>
            <AppText>{dashboard.data.activeChallenge.name}</AppText>
            {dashboard.data.activeChallenge.currentValue !== null ? (
              <AppText tone="muted">{t('challenge.progress', { current: formatNumber(dashboard.data.activeChallenge.currentValue, i18n.language), target: formatNumber(dashboard.data.activeChallenge.targetValue, i18n.language) })}</AppText>
            ) : null}
            <AppButton label={t('nav.challenges')} onPress={() => navigation.navigate('Challenges')} variant="secondary" />
          </AppCard>
        ) : null}
        <HomeCommunityPosts
          onOpenCommunity={() => navigation.navigate('Tabs', { screen: 'Community' })}
          onOpenPost={(postId) => navigation.navigate('CommunityPost', { postId })}
          onOpenProfile={(userId) => navigation.navigate('CommunityProfile', { userId })}
        />
        {generateGate.dialog}
      </ScrollView>
    </ScreenState>
  );
}
