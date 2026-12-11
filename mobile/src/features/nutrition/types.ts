export const dietaryPreferences = ['Vegetarian', 'Vegan', 'NonVegetarian', 'Custom'] as const;
export const mealTypes = ['Breakfast', 'MidMorning', 'Lunch', 'EveningSnack', 'Dinner', 'Snack'] as const;
export const nutritionLogSources = ['QuickAdd', 'MealPlan', 'Recipe', 'Manual', 'FoodScan'] as const;

export type DietaryPreference = (typeof dietaryPreferences)[number];
export type MealType = (typeof mealTypes)[number];
export type NutritionLogSource = (typeof nutritionLogSources)[number];

export type NutritionProfile = {
  id: string;
  dailyCalorieTarget: number;
  proteinTarget: number;
  carbTarget: number;
  fatTarget: number;
  dietaryPreference: DietaryPreference;
  mealFrequency: number;
  waterTargetMl: number;
};

export type NutritionLog = {
  id: string;
  logDate: string;
  mealType: MealType;
  foodName: string;
  quantity: number;
  unit: string;
  calories: number;
  protein: number;
  carbohydrates: number;
  fat: number;
  source: NutritionLogSource;
  notes: string | null;
};

export type NutritionSummary = {
  date: string;
  calories: number;
  protein: number;
  carbohydrates: number;
  fat: number;
  calorieTarget: number;
  proteinTarget: number;
  carbTarget: number;
  fatTarget: number;
  caloriesRemaining: number;
  caloriesExceeded: number;
  proteinRemaining: number;
  carbRemaining: number;
  fatRemaining: number;
  progressPercent: number;
};

export type WaterLog = { id: string; logDate: string; amountMillilitres: number; loggedAt: string };
export type NutritionWaterSummary = { consumedMl: number; targetMl: number; remainingMl: number; entries: WaterLog[] };
export type NutritionHabitStatus = { habitId: string; code: string; name: string; description: string | null; isCompleted: boolean };
export type NutritionInsight = { code: string; message: string };
export type NutritionMealGroup = {
  mealType: MealType;
  loggedCalories: number;
  plannedCalories: number | null;
  loggedItemCount: number;
  hasPlan: boolean;
  logs: NutritionLog[];
};

export type PlannedMealItem = {
  id: string;
  foodName: string;
  quantity: number;
  unit: string;
  calories: number;
  protein: number;
  carbohydrates: number;
  fat: number;
  substitutionGroup: string | null;
  displayOrder: number;
};

export type PlannedMeal = {
  id: string;
  mealType: MealType;
  mealName: string;
  scheduledTime: string | null;
  displayOrder: number;
  calories: number;
  protein: number;
  carbohydrates: number;
  fat: number;
  items: PlannedMealItem[];
};

export type MealPlanSummary = {
  id: string;
  name: string;
  calorieTarget: number;
  proteinTarget: number;
  carbTarget: number;
  fatTarget: number;
  startDate: string;
  meals: PlannedMeal[];
};

export type MealPlanShoppingItem = {
  id: string;
  name: string;
  quantityLabel: string;
  category: string | null;
  isPurchased: boolean;
  isManual: boolean;
  displayOrder: number;
};

export type RecipeListItem = {
  id: string;
  name: string;
  description: string | null;
  category: string | null;
  tags: string | null;
  preparationTimeMinutes: number;
  cookingTimeMinutes: number;
  servings: number;
  caloriesPerServing: number;
  proteinPerServing: number;
  carbPerServing: number;
  fatPerServing: number;
  isFavorite: boolean;
};

export type RecipeIngredient = { id: string; name: string; quantity: number; unit: string; displayOrder: number };

export type RecipeDetail = RecipeListItem & {
  instructions: string;
  ingredients: RecipeIngredient[];
};

export type NutritionProgressDay = {
  date: string;
  calories: number;
  protein: number;
  carbohydrates: number;
  fat: number;
  calorieTarget: number;
  waterMl: number;
  waterTargetMl: number;
  loggedMealCount: number;
  plannedMealCount: number;
};

export type NutritionProgress = {
  from: string;
  to: string;
  days: NutritionProgressDay[];
  averageCalories: number;
  averageProtein: number;
  averageCarbs: number;
  averageFat: number;
};

export type NutritionDashboard = {
  date: string;
  summary: NutritionSummary;
  water: NutritionWaterSummary;
  meals: NutritionMealGroup[];
  habits: NutritionHabitStatus[];
  insights: NutritionInsight[];
  activePlan: MealPlanSummary | null;
};

export type FoodCatalogueItem = {
  id: string;
  name: string;
  category: string;
  preparation: string | null;
  defaultUnit: string;
  defaultServingGrams: number;
  caloriesPer100g: number;
  proteinPer100g: number;
  carbohydratesPer100g: number;
  fatPer100g: number;
};

export type FoodSearchPage = {
  available: boolean;
  reason: string;
  items: FoodCatalogueItem[];
  page: number;
  pageSize: number;
  totalCount: number;
};

export type FoodScanCandidate = {
  detectedName: string;
  preparation: string | null;
  foodCategory: string | null;
  estimatedQuantity: number;
  unit: string;
  estimatedWeightGrams: number | null;
  confidenceLevel: string;
  requiresConfirmation: boolean;
  notes: string | null;
  matchStatus: string;
  matchedFoodId: string | null;
  matchedFoodName: string | null;
  candidates: FoodCatalogueItem[];
  calories: number | null;
  protein: number | null;
  carbohydrates: number | null;
  fat: number | null;
  nutritionFromCatalogue: boolean;
};

export type FoodScanAnalyzeResult = {
  analysisStatus: string;
  detectedFoods: FoodScanCandidate[];
  clarificationRequired: boolean;
  clarificationQuestions: { question: string; relatedFoodIndex: number | null }[];
  generalNotes: string[];
  totalCalories: number | null;
  totalProtein: number | null;
  totalCarbohydrates: number | null;
  totalFat: number | null;
};

export type FoodScanConfirmItem = {
  foodName: string;
  foodId?: string | null;
  quantity: number;
  unit: string;
  weightGrams?: number | null;
  calories: number;
  protein: number;
  carbohydrates: number;
  fat: number;
  notes?: string | null;
};

export type NutritionLogInput = {
  logDate: string;
  mealType: MealType;
  foodName: string;
  quantity: number;
  unit: string;
  calories: number;
  protein: number;
  carbohydrates: number;
  fat: number;
  source?: NutritionLogSource;
  notes?: string | null;
  clientRequestId?: string | null;
};

export type NutritionProfileInput = Omit<NutritionProfile, 'id'>;

export const nutritionGoals = ['LoseFat', 'MaintainWeight', 'BuildMuscle'] as const;
export const nutritionGoalPaces = ['Gentle', 'Moderate', 'Gradual', 'Maintain'] as const;
export const nutritionCalculationModes = ['Automatic', 'Manual'] as const;

export type NutritionGoalKind = (typeof nutritionGoals)[number];
export type NutritionGoalPace = (typeof nutritionGoalPaces)[number];
export type NutritionCalculationMode = (typeof nutritionCalculationModes)[number];

export type NutritionGoalsAssessment = {
  assessmentExists: boolean;
  isCompleted: boolean;
  ageYears: number | null;
  gender: string | null;
  heightCm: number | null;
  weightKg: number | null;
  targetWeightKg: number | null;
  activityLevel: string | null;
  primaryGoal: string | null;
  dietaryPreference: DietaryPreference | null;
  mealsPerDay: number | null;
  missingFields: string[];
  canCalculateAutomatic: boolean;
  blocksAggressiveGoals: boolean;
  safetyFlags: string[];
};

export type NutritionGoalsExplanation = {
  bmr: number | null;
  tdee: number | null;
  activityMultiplier: number;
  calorieAdjustment: number;
  dailyCalorieTarget: number;
  proteinGrams: number;
  carbohydrateGrams: number;
  fatGrams: number;
  waterTargetMl: number;
  proteinCalories: number;
  carbohydrateCalories: number;
  fatCalories: number;
  proteinBasis: string;
  fatBasis: string;
  carbohydrateBasis: string;
  waterBasis: string;
  bmrLabel?: string;
  tdeeLabel?: string;
  adjustmentLabel?: string;
  calorieLabel?: string;
  proteinLabel?: string;
  fatLabel?: string;
  carbohydrateLabel?: string;
  waterLabel?: string;
};

export type NutritionGoalsMealShare = {
  mealIndex: number;
  label: string;
  calorieSharePercent: number;
};

export type NutritionGoalsCalculation = {
  succeeded: boolean;
  canUseAutomatic: boolean;
  blocksAggressiveGoals: boolean;
  missingFields: string[];
  warnings: string[];
  algorithmVersion: string;
  bmr: number | null;
  tdee: number | null;
  calorieAdjustment: number;
  recommendedCalories: number | null;
  minCalories: number | null;
  maxCalories: number | null;
  dailyCalorieTarget: number | null;
  proteinGrams: number | null;
  carbohydrateGrams: number | null;
  fatGrams: number | null;
  waterTargetMl: number | null;
  explanation: NutritionGoalsExplanation | null;
  failureCode: string | null;
  failureMessage: string | null;
  assumptions?: string[] | null;
  mealDistribution?: NutritionGoalsMealShare[] | null;
  confidence?: string | null;
  suitabilityStatus?: string | null;
  requiresProfessionalReview?: boolean;
  promptVersion?: string | null;
  aiProvider?: string | null;
  aiModel?: string | null;
  assessmentSnapshotJson?: string | null;
  rawRecommendationJson?: string | null;
  validatedRecommendationJson?: string | null;
  validationStatus?: string | null;
  generatedAt?: string | null;
};

export type NutritionGoalsState = {
  assessment: NutritionGoalsAssessment;
  profile: NutritionProfile;
  calculationMode: NutritionCalculationMode;
  nutritionGoal: NutritionGoalKind | null;
  goalPace: NutritionGoalPace | null;
  bmr: number | null;
  tdee: number | null;
  calorieAdjustment: number | null;
  recommendedCalories: number | null;
  recommendedProteinGrams: number | null;
  recommendedCarbGrams: number | null;
  recommendedFatGrams: number | null;
  recommendedWaterMl: number | null;
  calculationAlgorithmVersion: string | null;
  explanation: NutritionGoalsExplanation | null;
  manualOverrideFields: string[];
  calculatedAt: string | null;
  needsRecalculation: boolean;
  allowedPaces: NutritionGoalPace[];
};

export type CalculateNutritionGoalsInput = {
  goal: NutritionGoalKind;
  pace: NutritionGoalPace;
  calorieOverride?: number | null;
};

export type SaveNutritionGoalsInput = {
  calculationMode: NutritionCalculationMode;
  nutritionGoal: NutritionGoalKind | null;
  goalPace: NutritionGoalPace | null;
  dailyCalorieTarget: number;
  proteinTarget: number;
  carbTarget: number;
  fatTarget: number;
  waterTargetMl: number;
  mealFrequency: number;
  dietaryPreference: DietaryPreference;
  manualOverrideFields?: string[];
  bmr?: number | null;
  tdee?: number | null;
  calorieAdjustment?: number | null;
  recommendedCalories?: number | null;
  calculationAlgorithmVersion?: string | null;
  explanation?: NutritionGoalsExplanation | null;
  assessmentFingerprint?: string | null;
  recommendedProteinGrams?: number | null;
  recommendedCarbGrams?: number | null;
  recommendedFatGrams?: number | null;
  recommendedWaterMl?: number | null;
  aiProvider?: string | null;
  aiModel?: string | null;
  aiPromptVersion?: string | null;
  aiAssessmentSnapshotJson?: string | null;
  aiRawRecommendationJson?: string | null;
  aiValidatedRecommendationJson?: string | null;
  aiValidationStatus?: string | null;
  aiGeneratedAt?: string | null;
};
