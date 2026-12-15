import type { NavigatorScreenParams } from '@react-navigation/native';
import type { FoodScanAnalyzeResult, MealType, NutritionLogSource } from '../../features/nutrition/types';

export type AuthStackParamList = {
  Login: undefined;
  Register: undefined;
  ForgotPassword: undefined;
};

export type MemberTabParamList = {
  Dashboard: undefined;
  Workouts: undefined;
  Nutrition: undefined;
  Progress: undefined;
  Chats: undefined;
  More: undefined;
};

export type TrainerTabParamList = {
  Home: undefined;
  Members: undefined;
  Plans: undefined;
  Chats: undefined;
  More: undefined;
};

export type AppStackParamList = {
  Tabs: NavigatorScreenParams<MemberTabParamList> | undefined;
  Fitness: { section?: 'profile' | 'goal' } | undefined;
  WorkoutPlan: { programId: string };
  WorkoutDay: { programId: string; dayId: string; dayNumber?: number };
  ExerciseDetail: { exerciseId: string };
  WorkoutSession: { sessionId: string };
  WorkoutSummary: { sessionId: string };
  WorkoutHistory: undefined;
  SessionDetail: { sessionId: string };
  /** Without a sessionId the latest completed workout is reviewed. autoGenerate starts the AI review when none is stored. */
  WorkoutReview: { sessionId?: string; autoGenerate?: boolean } | undefined;
  Measurements: undefined;
  AiInsight: undefined;
  NutritionProfile: undefined;
  LogMeal: {
    mealType?: string;
    date?: string;
    /** When set, LogMeal opens in edit mode with prefilled values. */
    logId?: string;
    foodName?: string;
    quantity?: number;
    unit?: string;
    calories?: number;
    protein?: number;
    carbohydrates?: number;
    fat?: number;
    notes?: string | null;
    source?: NutritionLogSource;
  } | undefined;
  NutritionHistory: undefined;
  MealPlan: undefined;
  NutritionRecipes: undefined;
  NutritionRecipeDetail: { recipeId: string };
  NutritionWaterHabits: undefined;
  NutritionProgress: undefined;
  FoodSearch: { mealType?: string; date?: string; filter?: string } | undefined;
  FoodBarcode: undefined;
  FoodScan: { mealType?: string; date?: string } | undefined;
  FoodScanReview: {
    analysis: FoodScanAnalyzeResult;
    mealType: MealType;
    date: string;
  };
  NutritionFoodDetail: {
    foodName: string;
    category?: string;
    unit: string;
    basisQuantity: number;
    calories: number;
    protein: number;
    carbohydrates: number;
    fat: number;
    mealType?: string;
    date?: string;
    /** Starting quantity for the serving stepper. Defaults to one basis serving when omitted. */
    initialQuantity?: number;
  };
  AiNutrition: undefined;
  AiCoach: undefined;
  AiConversation: { conversationId?: string; draft?: string } | undefined;
  Challenges: undefined;
  ChallengeDetail: { challengeId: string; page: number };
  Notifications: undefined;
  Chats: undefined;
  ChatNew: undefined;
  ChatThread: { conversationId: string; title: string; role: string };
  CommunicationDetail: { communicationId: string };
  Profile: undefined;
  Settings: undefined;
  PersonalPlans: undefined;
  BillingDiagnostics: undefined;
  BusinessDashboard: undefined;
  Members: undefined;
  MemberDetail: { memberId: string };
  MemberForm: { memberId?: string } | undefined;
  Staff: undefined;
  Trainers: undefined;
  MyTargets: undefined;
  TrainerMember: { memberId: string; tab?: 'overview' | 'plan' | 'progress' };
  TrainerMemberProgress: { memberId: string; assessmentId?: string; start?: 'record' };
  TrainerMemberPlan: { memberId: string; programId: string };
  TrainerPlanDay: { memberId: string; programId: string; dayNumber: number };
  TrainerExerciseLibrary: { memberId?: string; programId?: string; dayNumber?: number; replaceIndex?: number } | undefined;
  TrainerExerciseEdit: { memberId: string; programId: string; dayNumber: number; exerciseIndex: number };
  TrainerPlanReview: { memberId: string; programId: string };
  TrainerPlanHistory: { memberId: string; programId: string };
  TrainerSchedule: undefined;
  TrainerPerformance: undefined;
  FitnessAssessment: undefined;
  FitnessAssessmentIntro: undefined;
  WorkoutAssessment: undefined;
  NutritionAssessment: undefined;
  AssessmentProfile: undefined;
  PlanGenerate: undefined;
  MuscleWorkout: undefined;
  PlanCalendar: { programId: string };
  MyPlanEdit: { programId: string };
  TrainerSession: { sessionId: string };
  TrainerActive: { sessionId: string };
  TrainerAlerts: undefined;
  Memberships: undefined;
  Tasks: undefined;
  ApprovalDetail: { requestId: string };
  PackageForm: { packageId?: string } | undefined;
  Leads: undefined;
  LeadDetail: { leadId: string };
  LeadForm: { leadId?: string } | undefined;
  Expenses: undefined;
  ExpenseDetail: { expenseId: string };
  ExpenseForm: { expenseId?: string } | undefined;
  ExpenseCategories: undefined;
  Ledger: undefined;
  LedgerTransfer: undefined;
  LedgerAccounts: undefined;
  Integrations: undefined;
  Attendance: undefined;
  MyLeaves: undefined;
  ApplyLeave: undefined;
  LeaveDetail: { leaveId: string };
  BusinessSettings: undefined;
  Licenses: undefined;
};
