import { apiClient } from '../../../services/api/client';
import type { PageResult } from '../../../types/api';
import type {
  CalculateNutritionGoalsInput,
  FoodScanAnalyzeResult,
  FoodScanConfirmItem,
  FoodSearchPage,
  MealPlanShoppingItem,
  MealPlanSummary,
  MealType,
  NutritionDashboard,
  NutritionGoalsCalculation,
  NutritionGoalsState,
  NutritionHabitStatus,
  NutritionLog,
  NutritionLogInput,
  NutritionProfile,
  NutritionProfileInput,
  NutritionProgress,
  NutritionSummary,
  NutritionWaterSummary,
  RecipeDetail,
  RecipeListItem,
  SaveNutritionGoalsInput,
} from '../types';

export async function getNutritionProfile(signal?: AbortSignal): Promise<NutritionProfile> {
  const response = await apiClient.get<NutritionProfile>('/nutrition/profile', { signal });
  return response.data;
}

export async function saveNutritionProfile(body: NutritionProfileInput, signal?: AbortSignal): Promise<NutritionProfile> {
  const response = await apiClient.put<NutritionProfile>('/nutrition/profile', body, { signal });
  return response.data;
}

export async function getNutritionGoals(signal?: AbortSignal): Promise<NutritionGoalsState> {
  const response = await apiClient.get<NutritionGoalsState>('/nutrition/goals', { signal });
  return response.data;
}

export async function calculateNutritionGoals(body: CalculateNutritionGoalsInput, signal?: AbortSignal): Promise<NutritionGoalsCalculation> {
  const response = await apiClient.post<NutritionGoalsCalculation>('/nutrition/goals/calculate', body, { signal });
  return response.data;
}

export async function saveNutritionGoals(body: SaveNutritionGoalsInput, signal?: AbortSignal): Promise<NutritionGoalsState> {
  const response = await apiClient.put<NutritionGoalsState>('/nutrition/goals', body, { signal });
  return response.data;
}

export async function listNutritionLogs(page: number, date: string | null, signal?: AbortSignal): Promise<PageResult<NutritionLog>> {
  const response = await apiClient.get<PageResult<NutritionLog>>('/nutrition/logs', {
    params: { page, pageSize: 20, ...(date ? { date } : {}) },
    signal,
  });
  return response.data;
}

export async function createNutritionLog(body: NutritionLogInput, signal?: AbortSignal): Promise<NutritionLog> {
  const response = await apiClient.post<NutritionLog>('/nutrition/logs', body, { signal });
  return response.data;
}

export async function updateNutritionLog(
  id: string,
  body: Omit<NutritionLogInput, 'logDate' | 'source' | 'clientRequestId'>,
  signal?: AbortSignal,
): Promise<NutritionLog> {
  const response = await apiClient.put<NutritionLog>(`/nutrition/logs/${id}`, body, { signal });
  return response.data;
}

export async function deleteNutritionLog(id: string, signal?: AbortSignal): Promise<void> {
  await apiClient.delete(`/nutrition/logs/${id}`, { signal });
}

export async function getNutritionSummary(date: string, signal?: AbortSignal): Promise<NutritionSummary> {
  const response = await apiClient.get<NutritionSummary>('/nutrition/summary', { params: { date }, signal });
  return response.data;
}

export async function getNutritionDashboard(date: string, signal?: AbortSignal): Promise<NutritionDashboard> {
  const response = await apiClient.get<NutritionDashboard>('/nutrition/dashboard', { params: { date }, signal });
  return response.data;
}

export async function searchFoods(term: string, signal?: AbortSignal): Promise<FoodSearchPage> {
  const response = await apiClient.get<FoodSearchPage>('/nutrition/foods/search', { params: { term, page: 1, pageSize: 20 }, signal });
  return response.data;
}

export async function getActiveMealPlan(signal?: AbortSignal): Promise<MealPlanSummary> {
  const response = await apiClient.get<MealPlanSummary>('/nutrition/meal-plans/active', { signal });
  return response.data;
}

export async function generateMealPlan(signal?: AbortSignal): Promise<MealPlanSummary> {
  const response = await apiClient.post<MealPlanSummary>('/nutrition/meal-plans/generate', undefined, { signal });
  return response.data;
}

export async function replacePlannedItem(itemId: string, body: { foodName: string; quantity: number; unit: string; calories: number; protein: number; carbohydrates: number; fat: number }, signal?: AbortSignal) {
  const response = await apiClient.put(`/nutrition/meal-plans/items/${itemId}`, body, { signal });
  return response.data;
}

export async function logPlannedMeal(plannedMealId: string, logDate: string, clientRequestId?: string, signal?: AbortSignal) {
  const response = await apiClient.post(`/nutrition/meal-plans/meals/${plannedMealId}/log`, { logDate, clientRequestId }, { signal });
  return response.data;
}

export async function listShoppingItems(signal?: AbortSignal): Promise<MealPlanShoppingItem[]> {
  const response = await apiClient.get<MealPlanShoppingItem[]>('/nutrition/meal-plans/shopping-list', { signal });
  return response.data;
}

export async function addShoppingItem(body: { name: string; quantityLabel: string; category?: string | null }, signal?: AbortSignal): Promise<MealPlanShoppingItem> {
  const response = await apiClient.post<MealPlanShoppingItem>('/nutrition/meal-plans/shopping-list', body, { signal });
  return response.data;
}

export async function setShoppingPurchased(id: string, isPurchased: boolean, signal?: AbortSignal): Promise<MealPlanShoppingItem> {
  const response = await apiClient.put<MealPlanShoppingItem>(`/nutrition/meal-plans/shopping-list/${id}`, { isPurchased }, { signal });
  return response.data;
}

export async function listWaterLogs(date: string, signal?: AbortSignal): Promise<NutritionWaterSummary> {
  const response = await apiClient.get<NutritionWaterSummary>('/nutrition/water-logs', { params: { date }, signal });
  return response.data;
}

export async function createWaterLog(logDate: string, amountMillilitres: number, signal?: AbortSignal) {
  const response = await apiClient.post('/nutrition/water-logs', { logDate, amountMillilitres }, { signal });
  return response.data;
}

export async function deleteWaterLog(id: string, signal?: AbortSignal): Promise<void> {
  await apiClient.delete(`/nutrition/water-logs/${id}`, { signal });
}

export async function listHabits(date: string, signal?: AbortSignal): Promise<NutritionHabitStatus[]> {
  const response = await apiClient.get<NutritionHabitStatus[]>('/nutrition/habits', { params: { date }, signal });
  return response.data;
}

export async function setHabit(habitId: string, logDate: string, isCompleted: boolean, signal?: AbortSignal): Promise<NutritionHabitStatus> {
  const response = await apiClient.put<NutritionHabitStatus>(`/nutrition/habits/${habitId}`, { logDate, isCompleted }, { signal });
  return response.data;
}

export async function listRecipes(search: string | null, tag: string | null, page: number, signal?: AbortSignal): Promise<PageResult<RecipeListItem>> {
  const response = await apiClient.get<PageResult<RecipeListItem>>('/nutrition/recipes', {
    params: { page, pageSize: 20, ...(search ? { search } : {}), ...(tag ? { tag } : {}) },
    signal,
  });
  return response.data;
}

export async function getRecipe(id: string, signal?: AbortSignal): Promise<RecipeDetail> {
  const response = await apiClient.get<RecipeDetail>(`/nutrition/recipes/${id}`, { signal });
  return response.data;
}

export async function toggleRecipeFavorite(id: string, isFavorite: boolean, signal?: AbortSignal): Promise<void> {
  await apiClient.put(`/nutrition/recipes/${id}/favorite`, { isFavorite }, { signal });
}

export async function logRecipe(id: string, body: { logDate: string; mealType: string; servings: number; clientRequestId?: string }, signal?: AbortSignal): Promise<NutritionLog> {
  const response = await apiClient.post<NutritionLog>(`/nutrition/recipes/${id}/log`, body, { signal });
  return response.data;
}

export async function getNutritionProgress(from: string, to: string, signal?: AbortSignal): Promise<NutritionProgress> {
  const response = await apiClient.get<NutritionProgress>('/nutrition/progress', { params: { from, to }, signal });
  return response.data;
}

export async function syncNutritionAssessment(applySuggestedTargets: boolean, signal?: AbortSignal): Promise<NutritionProfile> {
  const response = await apiClient.post<NutritionProfile>('/nutrition/profile/sync-assessment', undefined, {
    params: { applySuggestedTargets },
    signal,
  });
  return response.data;
}

export async function analyzeFoodScan(input: {
  uri: string;
  mimeType: string;
  fileName: string;
  mealType?: string;
  memberNotes?: string;
  servingContext?: string;
}, signal?: AbortSignal): Promise<FoodScanAnalyzeResult> {
  const body = new FormData();
  body.append('image', { uri: input.uri, name: input.fileName, type: input.mimeType } as unknown as Blob);
  if (input.mealType) body.append('mealType', input.mealType);
  if (input.memberNotes) body.append('memberNotes', input.memberNotes);
  if (input.servingContext) body.append('servingContext', input.servingContext);
  const response = await apiClient.post<FoodScanAnalyzeResult>('/nutrition/food-scan/analyze', body, {
    headers: { 'Content-Type': 'multipart/form-data' },
    signal,
    timeout: 90_000,
  });
  return response.data;
}

export async function confirmFoodScan(input: {
  logDate: string;
  mealType: MealType;
  clientRequestId?: string;
  items: FoodScanConfirmItem[];
}, signal?: AbortSignal): Promise<NutritionLog[]> {
  const response = await apiClient.post<NutritionLog[]>('/nutrition/food-scan/confirm', input, { signal });
  return response.data;
}
