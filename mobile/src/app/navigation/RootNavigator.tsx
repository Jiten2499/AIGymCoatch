import { DarkTheme, NavigationContainer, type Theme as NavigationTheme } from '@react-navigation/native';
import { navigationRef } from './navigationRef';
import { consumePendingPush } from '../../services/push/pushBridge';
import { createBottomTabNavigator } from '@react-navigation/bottom-tabs';
import { createNativeStackNavigator } from '@react-navigation/native-stack';
import { StatusBar } from 'expo-status-bar';
import { useEffect } from 'react';
import { useTranslation } from 'react-i18next';
import { ActivityIndicator, View } from 'react-native';
import { ForgotPasswordScreen } from '../../features/auth/screens/ForgotPasswordScreen';
import { LoginScreen } from '../../features/auth/screens/LoginScreen';
import { RegisterScreen } from '../../features/auth/screens/RegisterScreen';
import { AiCoachScreen } from '../../features/aiCoach/screens/AiCoachScreen';
import { AiConversationScreen } from '../../features/aiCoach/screens/AiConversationScreen';
import { AttendanceScreen, BusinessDashboardScreen, BusinessSettingsScreen, StaffScreen, TrainersScreen } from '../../features/business/screens/BusinessScreens';
import { MyTargetsScreen } from '../../features/trainers/screens/MyTargetsScreen';
import { ExpenseCategoriesScreen } from '../../features/expenses/screens/ExpenseCategoriesScreen';
import { ExpenseDetailScreen } from '../../features/expenses/screens/ExpenseDetailScreen';
import { ExpenseFormScreen } from '../../features/expenses/screens/ExpenseFormScreen';
import { ExpensesScreen } from '../../features/expenses/screens/ExpensesScreen';
import { LedgerAccountsScreen } from '../../features/ledger/screens/LedgerAccountsScreen';
import { LedgerScreen } from '../../features/ledger/screens/LedgerScreen';
import { LedgerTransferScreen } from '../../features/ledger/screens/LedgerTransferScreen';
import { IntegrationsScreen } from '../../features/integrations/screens/IntegrationsScreen';
import { LeadDetailScreen } from '../../features/leads/screens/LeadDetailScreen';
import { LeadFormScreen } from '../../features/leads/screens/LeadFormScreen';
import { LeadsScreen } from '../../features/leads/screens/LeadsScreen';
import { ApprovalDetailScreen } from '../../features/approvals/screens/ApprovalDetailScreen';
import { TasksScreen } from '../../features/approvals/screens/TasksScreen';
import { ApplyLeaveScreen } from '../../features/leave/screens/ApplyLeaveScreen';
import { LeaveDetailScreen } from '../../features/leave/screens/LeaveDetailScreen';
import { MyLeavesScreen } from '../../features/leave/screens/MyLeavesScreen';
import { PackageFormScreen } from '../../features/memberships/screens/PackageFormScreen';
import { PackagesScreen } from '../../features/memberships/screens/PackagesScreen';
import { MemberDetailScreen } from '../../features/members/screens/MemberDetailScreen';
import { MemberFormScreen } from '../../features/members/screens/MemberFormScreen';
import { MembersScreen } from '../../features/members/screens/MembersScreen';
import { ChallengeDetailScreen } from '../../features/challenges/screens/ChallengeDetailScreen';
import { ChallengesScreen } from '../../features/challenges/screens/ChallengesScreen';
import { DashboardScreen } from '../../features/dashboard/screens/DashboardScreen';
import { AssessmentHubScreen } from '../../features/assessment/screens/AssessmentHubScreen';
import { AssessmentProfileScreen } from '../../features/assessment/screens/AssessmentProfileScreen';
import { FitnessAssessmentScreen } from '../../features/assessment/screens/FitnessAssessmentScreen';
import { NutritionAssessmentScreen } from '../../features/assessment/screens/NutritionAssessmentScreen';
import { WorkoutAssessmentScreen } from '../../features/assessment/screens/WorkoutAssessmentScreen';
import { PlanCalendarScreen } from '../../features/plan/screens/PlanCalendarScreen';
import { PlanGenerateScreen } from '../../features/plan/screens/PlanGenerateScreen';
import { MuscleWorkoutScreen } from '../../features/muscleWorkout/screens/MuscleWorkoutScreen';
import { FitnessScreen } from '../../features/fitness/screens/FitnessScreen';
import { ChatListScreen } from '../../features/chat/screens/ChatListScreen';
import { CommunityComposeScreen } from '../../features/community/screens/CommunityComposeScreen';
import { CommunityFeedScreen } from '../../features/community/screens/CommunityFeedScreen';
import { CommunityMembersScreen } from '../../features/community/screens/CommunityMembersScreen';
import { CommunityModerationScreen } from '../../features/community/screens/CommunityModerationScreen';
import { CommunityNotificationsScreen } from '../../features/community/screens/CommunityNotificationsScreen';
import { CommunityPostScreen } from '../../features/community/screens/CommunityPostScreen';
import { CommunityProfileScreen } from '../../features/community/screens/CommunityProfileScreen';
import { ChatNewScreen } from '../../features/chat/screens/ChatNewScreen';
import { ChatThreadScreen } from '../../features/chat/screens/ChatThreadScreen';
import { CommunicationDetailScreen } from '../../features/communications/screens/CommunicationDetailScreen';
import { NotificationsScreen } from '../../features/notifications/screens/NotificationsScreen';
import { AiNutritionScreen } from '../../features/nutrition/screens/AiNutritionScreen';
import { FoodBarcodeScreen } from '../../features/nutrition/screens/FoodBarcodeScreen';
import { FoodScanReviewScreen } from '../../features/nutrition/screens/FoodScanReviewScreen';
import { FoodScanScreen } from '../../features/nutrition/screens/FoodScanScreen';
import { FoodSearchScreen } from '../../features/nutrition/screens/FoodSearchScreen';
import { LogMealScreen } from '../../features/nutrition/screens/LogMealScreen';
import { MealPlanScreen } from '../../features/nutrition/screens/MealPlanScreen';
import { NutritionFoodDetailScreen } from '../../features/nutrition/screens/NutritionFoodDetailScreen';
import { NutritionHistoryScreen } from '../../features/nutrition/screens/NutritionHistoryScreen';
import { NutritionProfileScreen } from '../../features/nutrition/screens/NutritionProfileScreen';
import { NutritionProgressScreen } from '../../features/nutrition/screens/NutritionProgressScreen';
import { NutritionRecipeDetailScreen } from '../../features/nutrition/screens/NutritionRecipeDetailScreen';
import { NutritionRecipesScreen } from '../../features/nutrition/screens/NutritionRecipesScreen';
import { NutritionWaterHabitsScreen } from '../../features/nutrition/screens/NutritionWaterHabitsScreen';
import { NutritionScreen } from '../../features/nutrition/screens/NutritionScreen';
import { ProfileScreen } from '../../features/profile/screens/ProfileScreen';
import { ProgressScreen } from '../../features/progress/screens/ProgressScreen';
import { SettingsScreen } from '../../features/settings/screens/SettingsScreen';
import { LicenseScreen } from '../../features/licensing/screens/LicenseScreen';
import { BillingDiagnosticsScreen } from '../../features/licensing/screens/BillingDiagnosticsScreen';
import { PersonalPlansScreen } from '../../features/licensing/screens/PersonalPlansScreen';
import { MoreScreen } from '../../features/shell/MoreScreen';
import { MeasurementsScreen } from '../../features/progress/screens/MeasurementsScreen';
import { AiProgressInsightScreen } from '../../features/progress/screens/AiProgressInsightScreen';
import { ExerciseDetailScreen } from '../../features/workouts/screens/ExerciseDetailScreen';
import { SessionDetailScreen } from '../../features/workouts/screens/SessionDetailScreen';
import { WorkoutDayScreen } from '../../features/workouts/screens/WorkoutDayScreen';
import { WorkoutHistoryScreen } from '../../features/workouts/screens/WorkoutHistoryScreen';
import { MyPlanEditScreen } from '../../features/workouts/screens/MyPlanEditScreen';
import { WorkoutPlanScreen } from '../../features/workouts/screens/WorkoutPlanScreen';
import { WorkoutSessionScreen } from '../../features/workouts/screens/WorkoutSessionScreen';
import { WorkoutSummaryScreen } from '../../features/workouts/screens/WorkoutSummaryScreen';
import { WorkoutReviewScreen } from '../../features/workoutReview/screens/WorkoutReviewScreen';
import { WorkoutsScreen } from '../../features/workouts/screens/WorkoutsScreen';
import { TrainerActiveScreen } from '../../features/trainers/screens/TrainerActiveScreen';
import { TrainerAlertsScreen } from '../../features/trainers/screens/TrainerAlertsScreen';
import { TrainerExerciseEditScreen } from '../../features/trainers/screens/TrainerExerciseEditScreen';
import { TrainerExerciseLibraryScreen } from '../../features/trainers/screens/TrainerExerciseLibraryScreen';
import { TrainerMemberScreen } from '../../features/trainers/screens/TrainerMemberScreen';
import { TrainerMemberPlanScreen } from '../../features/trainers/screens/TrainerMemberPlanScreen';
import { TrainerMemberProgressScreen } from '../../features/trainers/screens/TrainerMemberProgressScreen';
import { TrainerPerformanceScreen } from '../../features/trainers/screens/TrainerPerformanceScreen';
import { TrainerPlanDayScreen } from '../../features/trainers/screens/TrainerPlanDayScreen';
import { TrainerPlanHistoryScreen } from '../../features/trainers/screens/TrainerPlanHistoryScreen';
import { TrainerPlanReviewScreen } from '../../features/trainers/screens/TrainerPlanReviewScreen';
import { TrainerScheduleScreen } from '../../features/trainers/screens/TrainerScheduleScreen';
import { TrainerSessionScreen } from '../../features/trainers/screens/TrainerSessionScreen';
import { featureCodes } from '../../constants/access';
import { useWorkspaceFeatures } from '../../features/licensing/api/featureQuery';
import { useSessionStore } from '../../store/sessionStore';
import { useWorkspaceStore } from '../../store/workspaceStore';
import { useTheme } from '../providers/ThemeProvider';
import { ChatTabBadge } from './ChatTabBadge';
import { NotificationBellButton } from './NotificationBellButton';
import { TabGlyph } from './TabGlyph';
import { TrainerTabs } from './TrainerTabs';
import { SelectRoleScreen } from '../../features/tenant/SelectRoleScreen';
import { SelectWorkspaceScreen } from '../../features/tenant/SelectWorkspaceScreen';
import type { AppStackParamList, AuthStackParamList, MemberTabParamList } from './types';

const AuthStack = createNativeStackNavigator<AuthStackParamList>();
const AppStack = createNativeStackNavigator<AppStackParamList>();
const Tabs = createBottomTabNavigator<MemberTabParamList>();

function MemberTabs() {
  const theme = useTheme();
  const { t } = useTranslation();
  const tenantType = useSessionStore((state) => state.currentTenant?.type);
  const features = useWorkspaceFeatures();
  const chatEnabled = tenantType !== 'Personal' && features.data?.[featureCodes.gymChat] === true;
  const communityEnabled = features.data?.[featureCodes.community] === true;
  return (
    <Tabs.Navigator
      screenOptions={{
        headerShadowVisible: false,
        headerStyle: { backgroundColor: theme.colors.background },
        headerTintColor: theme.colors.text,
        headerRight: () => <NotificationBellButton />,
        tabBarActiveTintColor: theme.colors.accent,
        tabBarInactiveTintColor: theme.colors.text,
        tabBarLabelPosition: 'below-icon',
        tabBarStyle: { backgroundColor: theme.colors.surface, borderTopColor: theme.colors.border },
      }}
    >
      <Tabs.Screen name="Dashboard" component={DashboardScreen} options={{ title: t('nav.dashboard'), tabBarIcon: ({ color, size }) => <TabGlyph color={color} name="home" size={size} /> }} />
      <Tabs.Screen name="Workouts" component={WorkoutsScreen} options={{ title: t('nav.workouts'), tabBarIcon: ({ color, size }) => <TabGlyph color={color} name="workout" size={size} /> }} />
      <Tabs.Screen
        name="Nutrition"
        component={NutritionScreen}
        options={{
          title: t('nav.nutrition'),
          tabBarIcon: ({ color, size }) => <TabGlyph color={color} name="nutrition" size={size} />,
        }}
      />
      <Tabs.Screen name="Progress" component={ProgressScreen} options={{ title: t('nav.progress'), tabBarIcon: ({ color, size }) => <TabGlyph color={color} name="progress" size={size} /> }} />
      <Tabs.Screen
        name="Community"
        component={CommunityFeedScreen}
        options={{
          headerShown: false,
          title: t('nav.community'),
          tabBarIcon: ({ color, size }) => <TabGlyph color={color} name="community" size={size} />,
          tabBarButton: communityEnabled ? undefined : () => null,
        }}
      />
      <Tabs.Screen
        name="Chats"
        component={ChatListScreen}
        options={{
          title: t('nav.chat'),
          tabBarIcon: ({ color, size }) => <ChatTabBadge><TabGlyph color={color} name="chat" size={size} /></ChatTabBadge>,
          tabBarButton: chatEnabled ? undefined : () => null,
        }}
      />
      <Tabs.Screen name="More" component={MoreScreen} options={{ title: t('nav.more'), tabBarIcon: ({ color, size }) => <TabGlyph color={color} name="more" size={size} /> }} />
    </Tabs.Navigator>
  );
}

function AppTabs() {
  const theme = useTheme();
  const currentId = useSessionStore((state) => state.currentTenant?.id);
  const ready = useWorkspaceStore((state) => state.ready);
  const gate = useWorkspaceStore((state) => state.gate);
  const experience = useWorkspaceStore((state) => (currentId ? state.experiences[currentId] : undefined));
  const workspaces = useWorkspaceStore((state) => state.workspaces);
  if (!ready) {
    return (
      <View style={{ alignItems: 'center', backgroundColor: theme.colors.background, flex: 1, justifyContent: 'center' }}>
        <ActivityIndicator color={theme.colors.accent} />
      </View>
    );
  }
  if (gate === 'select-gym') {
    return <SelectWorkspaceScreen />;
  }
  if (gate === 'select-role') {
    return <SelectRoleScreen />;
  }
  const roles = workspaces.find((workspace) => workspace.id === currentId)?.roles ?? [];
  const isTrainer = roles.includes('Trainer') && (!roles.includes('Member') || experience === 'trainer');
  return isTrainer ? <TrainerTabs /> : <MemberTabs />;
}

function AuthenticatedStack() {
  const { t } = useTranslation();
  return (
    <AppStack.Navigator screenOptions={{ headerShadowVisible: false }}>
      <AppStack.Screen name="Tabs" component={AppTabs} options={{ headerShown: false }} />
      <AppStack.Screen name="Fitness" component={FitnessScreen} options={{ title: t('nav.fitness') }} />
      <AppStack.Screen name="FitnessAssessmentIntro" component={AssessmentHubScreen} options={{ title: t('assessment.hubTitle') }} />
      <AppStack.Screen name="FitnessAssessment" component={FitnessAssessmentScreen} options={{ title: t('assessment.hubTitle') }} />
      <AppStack.Screen name="WorkoutAssessment" component={WorkoutAssessmentScreen} options={{ title: t('assessment.workoutCardTitle') }} />
      <AppStack.Screen name="NutritionAssessment" component={NutritionAssessmentScreen} options={{ title: t('assessment.nutritionCardTitle') }} />
      <AppStack.Screen name="AssessmentProfile" component={AssessmentProfileScreen} options={{ title: t('assessment.sharedProfile') }} />
      <AppStack.Screen name="PlanGenerate" component={PlanGenerateScreen} options={{ title: t('journey.generate') }} />
      <AppStack.Screen name="MuscleWorkout" component={MuscleWorkoutScreen} options={{ headerShown: false }} />
      <AppStack.Screen name="PlanCalendar" component={PlanCalendarScreen} options={{ title: t('journey.calendarHeader') }} />
      <AppStack.Screen name="WorkoutPlan" component={WorkoutPlanScreen} options={{ title: t('nav.workouts') }} />
      <AppStack.Screen name="MyPlanEdit" component={MyPlanEditScreen} options={{ title: t('journey.editPlan') }} />
      <AppStack.Screen name="WorkoutDay" component={WorkoutDayScreen} options={{ headerRight: () => null, title: t('journey.dayTitle') }} />
      <AppStack.Screen name="ExerciseDetail" component={ExerciseDetailScreen} options={{ title: t('journey.exerciseDetail') }} />
      <AppStack.Screen name="WorkoutSession" component={WorkoutSessionScreen} options={{ headerRight: () => null, title: t('journey.sessionTitle') }} />
      <AppStack.Screen name="WorkoutSummary" component={WorkoutSummaryScreen} options={{ title: t('journey.summaryTitle') }} />
      <AppStack.Screen name="CommunityPost" component={CommunityPostScreen} options={{ title: t('community.post') }} />
      <AppStack.Screen name="CommunityCompose" component={CommunityComposeScreen} options={{ title: t('community.create') }} />
      <AppStack.Screen name="CommunityProfile" component={CommunityProfileScreen} options={{ title: t('nav.profile') }} />
      <AppStack.Screen name="CommunityNotifications" component={CommunityNotificationsScreen} options={{ title: t('community.notifications') }} />
      <AppStack.Screen name="CommunityMembers" component={CommunityMembersScreen} options={{ title: t('community.discover') }} />
      <AppStack.Screen name="CommunityModeration" component={CommunityModerationScreen} options={{ title: t('community.moderation') }} />
      <AppStack.Screen name="WorkoutHistory" component={WorkoutHistoryScreen} options={{ title: t('journey.historyTitle') }} />
      <AppStack.Screen name="WorkoutReview" component={WorkoutReviewScreen} options={{ title: t('workoutReview.title') }} />
      <AppStack.Screen name="SessionDetail" component={SessionDetailScreen} options={{ title: t('journey.sessionDetail') }} />
      <AppStack.Screen name="Measurements" component={MeasurementsScreen} options={{ title: t('journey.measurements') }} />
      <AppStack.Screen name="AiInsight" component={AiProgressInsightScreen} options={{ title: t('journey.aiLabel') }} />
      <AppStack.Screen name="NutritionProfile" component={NutritionProfileScreen} options={{ title: t('nutrition.goals.title') }} />
      <AppStack.Screen
        name="LogMeal"
        component={LogMealScreen}
        getId={({ params }) => params?.logId ?? 'new'}
        options={{ title: t('nutrition.logFood') }}
      />
      <AppStack.Screen name="NutritionHistory" component={NutritionHistoryScreen} options={{ title: t('nutrition.history') }} />
      <AppStack.Screen name="MealPlan" component={MealPlanScreen} options={{ title: t('nutrition.mealPlan') }} />
      <AppStack.Screen name="NutritionRecipes" component={NutritionRecipesScreen} options={{ title: t('nutrition.recipes') }} />
      <AppStack.Screen name="NutritionRecipeDetail" component={NutritionRecipeDetailScreen} options={{ title: t('nutrition.recipes') }} />
      <AppStack.Screen name="NutritionWaterHabits" component={NutritionWaterHabitsScreen} options={{ title: t('nutrition.waterHabits') }} />
      <AppStack.Screen name="NutritionProgress" component={NutritionProgressScreen} options={{ title: t('nutrition.progressTitle') }} />
      <AppStack.Screen name="FoodSearch" component={FoodSearchScreen} options={{ title: t('nutrition.searchFood') }} />
      <AppStack.Screen name="FoodBarcode" component={FoodBarcodeScreen} options={{ title: t('nutrition.scanBarcode') }} />
      <AppStack.Screen name="FoodScan" component={FoodScanScreen} options={{ title: t('nutrition.aiFoodScan') }} />
      <AppStack.Screen name="FoodScanReview" component={FoodScanReviewScreen} options={{ title: t('nutrition.reviewMeal') }} />
      <AppStack.Screen name="NutritionFoodDetail" component={NutritionFoodDetailScreen} options={{ title: t('nutrition.foodDetails') }} />
      <AppStack.Screen name="AiNutrition" component={AiNutritionScreen} options={{ title: t('nutrition.aiTitle') }} />
      <AppStack.Screen name="AiCoach" component={AiCoachScreen} options={{ title: t('nav.ai') }} />
      <AppStack.Screen name="AiConversation" component={AiConversationScreen} options={{ title: t('coach.thread') }} />
      <AppStack.Screen name="Challenges" component={ChallengesScreen} options={{ title: t('nav.challenges') }} />
      <AppStack.Screen name="ChallengeDetail" component={ChallengeDetailScreen} options={{ title: t('nav.challenges') }} />
      <AppStack.Screen name="Notifications" component={NotificationsScreen} options={{ title: t('nav.notifications') }} />
      <AppStack.Screen name="Chats" component={ChatListScreen} options={{ title: t('nav.chat') }} />
      <AppStack.Screen name="ChatNew" component={ChatNewScreen} options={{ title: t('chat.newMessage') }} />
      <AppStack.Screen name="ChatThread" component={ChatThreadScreen} options={{ title: t('nav.chat') }} />
      <AppStack.Screen name="CommunicationDetail" component={CommunicationDetailScreen} options={{ title: t('notification.circularBadge') }} />
      <AppStack.Screen name="Profile" component={ProfileScreen} options={{ title: t('nav.profile') }} />
      <AppStack.Screen name="Settings" component={SettingsScreen} options={{ title: t('nav.settings') }} />
      <AppStack.Screen name="PersonalPlans" component={PersonalPlansScreen} options={{ title: t('licensing.catalogueTitle') }} />
      <AppStack.Screen name="BillingDiagnostics" component={BillingDiagnosticsScreen} options={{ title: t('licensing.billingDiagnosticsTitle') }} />
      <AppStack.Screen name="BusinessDashboard" component={BusinessDashboardScreen} options={{ title: t('nav.business') }} />
      <AppStack.Screen name="Members" component={MembersScreen} options={{ title: t('nav.members') }} />
      <AppStack.Screen name="MemberDetail" component={MemberDetailScreen} options={{ title: t('nav.members') }} />
      <AppStack.Screen name="MemberForm" component={MemberFormScreen} options={{ title: t('members.add') }} />
      <AppStack.Screen name="Staff" component={StaffScreen} options={{ title: t('nav.staff') }} />
      <AppStack.Screen name="Trainers" component={TrainersScreen} options={{ title: t('nav.trainers') }} />
      <AppStack.Screen name="MyTargets" component={MyTargetsScreen} options={{ title: t('trainerTargets.title') }} />
      <AppStack.Screen name="TrainerMember" component={TrainerMemberScreen} options={{ title: t('trainer.member') }} />
      <AppStack.Screen name="TrainerMemberProgress" component={TrainerMemberProgressScreen} options={{ title: t('trainer.progress') }} />
      <AppStack.Screen name="TrainerMemberPlan" component={TrainerMemberPlanScreen} options={{ title: t('trainer.plans') }} />
      <AppStack.Screen name="TrainerPlanDay" component={TrainerPlanDayScreen} options={{ title: t('trainer.editDay') }} />
      <AppStack.Screen name="TrainerExerciseLibrary" component={TrainerExerciseLibraryScreen} options={{ title: t('trainer.library') }} />
      <AppStack.Screen name="TrainerExerciseEdit" component={TrainerExerciseEditScreen} options={{ title: t('trainer.editExercise') }} />
      <AppStack.Screen name="TrainerPlanReview" component={TrainerPlanReviewScreen} options={{ title: t('trainer.reviewChanges') }} />
      <AppStack.Screen name="TrainerPlanHistory" component={TrainerPlanHistoryScreen} options={{ title: t('trainer.history') }} />
      <AppStack.Screen name="TrainerSchedule" component={TrainerScheduleScreen} options={{ title: t('trainer.schedule') }} />
      <AppStack.Screen name="TrainerPerformance" component={TrainerPerformanceScreen} options={{ title: t('trainer.performance') }} />
      <AppStack.Screen name="TrainerSession" component={TrainerSessionScreen} options={{ title: t('trainer.session') }} />
      <AppStack.Screen name="TrainerActive" component={TrainerActiveScreen} options={{ title: t('trainer.activeSession') }} />
      <AppStack.Screen name="TrainerAlerts" component={TrainerAlertsScreen} options={{ title: t('trainer.alerts') }} />
      <AppStack.Screen name="Memberships" component={PackagesScreen} options={{ title: t('nav.memberships') }} />
      <AppStack.Screen name="Tasks" component={TasksScreen} options={{ title: t('nav.tasks') }} />
      <AppStack.Screen name="ApprovalDetail" component={ApprovalDetailScreen} options={{ title: t('tasks.approvals') }} />
      <AppStack.Screen name="PackageForm" component={PackageFormScreen} options={{ title: t('memberships.edit') }} />
      <AppStack.Screen name="Leads" component={LeadsScreen} options={{ title: t('nav.leads') }} />
      <AppStack.Screen name="LeadDetail" component={LeadDetailScreen} options={{ title: t('nav.leads') }} />
      <AppStack.Screen name="LeadForm" component={LeadFormScreen} options={{ title: t('leads.add') }} />
      <AppStack.Screen name="Expenses" component={ExpensesScreen} options={{ title: t('nav.expenses') }} />
      <AppStack.Screen name="ExpenseDetail" component={ExpenseDetailScreen} options={{ title: t('nav.expenses') }} />
      <AppStack.Screen name="ExpenseForm" component={ExpenseFormScreen} options={{ title: t('expenses.add') }} />
      <AppStack.Screen name="ExpenseCategories" component={ExpenseCategoriesScreen} options={{ title: t('expenses.categories') }} />
      <AppStack.Screen name="Ledger" component={LedgerScreen} options={{ title: t('nav.ledger') }} />
      <AppStack.Screen name="LedgerTransfer" component={LedgerTransferScreen} options={{ title: t('ledger.transfer') }} />
      <AppStack.Screen name="LedgerAccounts" component={LedgerAccountsScreen} options={{ title: t('ledger.accounts') }} />
      <AppStack.Screen name="Integrations" component={IntegrationsScreen} options={{ title: t('nav.integrations') }} />
      <AppStack.Screen name="Attendance" component={AttendanceScreen} options={{ title: t('nav.attendance') }} />
      <AppStack.Screen name="MyLeaves" component={MyLeavesScreen} options={{ title: t('nav.myLeaves') }} />
      <AppStack.Screen name="ApplyLeave" component={ApplyLeaveScreen} options={{ title: t('nav.applyLeave') }} />
      <AppStack.Screen name="LeaveDetail" component={LeaveDetailScreen} options={{ title: t('nav.myLeaves') }} />
      <AppStack.Screen name="BusinessSettings" component={BusinessSettingsScreen} options={{ title: t('nav.businessSettings') }} />
      <AppStack.Screen name="Licenses" component={LicenseScreen} options={{ title: t('nav.licenses') }} />
    </AppStack.Navigator>
  );
}

export function RootNavigator() {
  const theme = useTheme();
  const status = useSessionStore((state) => state.status);
  useEffect(() => {
    if (status === 'authenticated') {
      consumePendingPush();
    }
  }, [status]);
  const navigationTheme: NavigationTheme = {
    ...DarkTheme,
    dark: theme.scheme === 'dark',
    colors: {
      ...DarkTheme.colors,
      background: theme.colors.background,
      card: theme.colors.surface,
      text: theme.colors.text,
      primary: theme.colors.accent,
      border: theme.colors.border,
      notification: theme.colors.accent,
    },
  };

  return (
    <NavigationContainer ref={navigationRef} theme={navigationTheme} onReady={consumePendingPush}>
      <StatusBar style={theme.scheme === 'dark' ? 'light' : 'dark'} />
      {status === 'unknown' ? (
        <View style={{ alignItems: 'center', backgroundColor: theme.colors.background, flex: 1, justifyContent: 'center' }}>
          <ActivityIndicator color={theme.colors.accent} />
        </View>
      ) : status === 'authenticated' ? (
        <AuthenticatedStack />
      ) : (
        <AuthStack.Navigator screenOptions={{ headerShadowVisible: false }}>
          <AuthStack.Screen name="Login" component={LoginScreen} options={{ headerShown: false }} />
          <AuthStack.Screen name="Register" component={RegisterScreen} options={{ title: '' }} />
          <AuthStack.Screen name="ForgotPassword" component={ForgotPasswordScreen} options={{ title: '' }} />
        </AuthStack.Navigator>
      )}
    </NavigationContainer>
  );
}
