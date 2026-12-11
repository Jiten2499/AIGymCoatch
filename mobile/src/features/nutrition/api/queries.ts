import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { isNotFound } from '../../../services/api/problem';
import { tenantKey } from '../../fitness/api/keys';
import { useTenantId } from '../../fitness/api/queries';
import {
  addShoppingItem,
  analyzeFoodScan,
  confirmFoodScan,
  createNutritionLog,
  createWaterLog,
  deleteNutritionLog,
  updateNutritionLog,
  deleteWaterLog,
  generateMealPlan,
  getActiveMealPlan,
  calculateNutritionGoals,
  getNutritionDashboard,
  getNutritionGoals,
  getNutritionProfile,
  getNutritionProgress,
  getNutritionSummary,
  getRecipe,
  listHabits,
  listNutritionLogs,
  listRecipes,
  listShoppingItems,
  listWaterLogs,
  logPlannedMeal,
  logRecipe,
  replacePlannedItem,
  saveNutritionGoals,
  saveNutritionProfile,
  searchFoods,
  setHabit,
  setShoppingPurchased,
  syncNutritionAssessment,
  toggleRecipeFavorite,
} from './nutrition.api';
import type { CalculateNutritionGoalsInput, FoodScanConfirmItem, MealType, NutritionLogInput, NutritionProfileInput, SaveNutritionGoalsInput } from '../types';

function invalidateNutrition(client: ReturnType<typeof useQueryClient>, tenantId: string) {
  return Promise.all([
    client.invalidateQueries({ queryKey: tenantKey(tenantId, 'nutrition') }),
    client.invalidateQueries({ queryKey: tenantKey(tenantId, 'dashboard') }),
  ]);
}

export function useNutritionProfile() {
  const tenantId = useTenantId();
  return useQuery({
    queryKey: tenantKey(tenantId, 'nutrition', 'profile'),
    enabled: Boolean(tenantId),
    retry: (count, error) => !isNotFound(error) && count < 1,
    queryFn: ({ signal }) => getNutritionProfile(signal),
  });
}

export function useSaveNutritionProfile() {
  const tenantId = useTenantId();
  const client = useQueryClient();
  return useMutation({
    mutationFn: (body: NutritionProfileInput) => saveNutritionProfile(body),
    onSuccess: async (profile) => {
      client.setQueryData(tenantKey(tenantId, 'nutrition', 'profile'), profile);
      await invalidateNutrition(client, tenantId);
    },
  });
}

export function useNutritionGoals() {
  const tenantId = useTenantId();
  return useQuery({
    queryKey: tenantKey(tenantId, 'nutrition', 'goals'),
    enabled: Boolean(tenantId),
    queryFn: ({ signal }) => getNutritionGoals(signal),
  });
}

export function useCalculateNutritionGoals() {
  return useMutation({
    mutationFn: (body: CalculateNutritionGoalsInput) => calculateNutritionGoals(body),
  });
}

export function useSaveNutritionGoals() {
  const tenantId = useTenantId();
  const client = useQueryClient();
  return useMutation({
    mutationFn: (body: SaveNutritionGoalsInput) => saveNutritionGoals(body),
    onSuccess: async (goals) => {
      client.setQueryData(tenantKey(tenantId, 'nutrition', 'goals'), goals);
      client.setQueryData(tenantKey(tenantId, 'nutrition', 'profile'), goals.profile);
      await invalidateNutrition(client, tenantId);
    },
  });
}

export function useSyncNutritionAssessment() {
  const tenantId = useTenantId();
  const client = useQueryClient();
  return useMutation({
    mutationFn: (applySuggestedTargets: boolean) => syncNutritionAssessment(applySuggestedTargets),
    onSuccess: async () => invalidateNutrition(client, tenantId),
  });
}

export function useNutritionSummary(date: string) {
  const tenantId = useTenantId();
  return useQuery({
    queryKey: tenantKey(tenantId, 'nutrition', 'summary', date),
    enabled: Boolean(tenantId && date),
    queryFn: ({ signal }) => getNutritionSummary(date, signal),
  });
}

export function useNutritionDashboard(date: string) {
  const tenantId = useTenantId();
  return useQuery({
    queryKey: tenantKey(tenantId, 'nutrition', 'dashboard', date),
    enabled: Boolean(tenantId && date),
    queryFn: ({ signal }) => getNutritionDashboard(date, signal),
  });
}

export function useNutritionLogs(page: number, date: string | null) {
  const tenantId = useTenantId();
  return useQuery({
    queryKey: tenantKey(tenantId, 'nutrition', 'logs', date ?? 'all', page),
    enabled: Boolean(tenantId),
    queryFn: ({ signal }) => listNutritionLogs(page, date, signal),
  });
}

export function useCreateNutritionLog() {
  const tenantId = useTenantId();
  const client = useQueryClient();
  return useMutation({
    mutationFn: (body: NutritionLogInput) => createNutritionLog(body),
    onSuccess: async () => invalidateNutrition(client, tenantId),
  });
}

export function useUpdateNutritionLog() {
  const tenantId = useTenantId();
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: { id: string; body: Omit<NutritionLogInput, 'logDate' | 'source' | 'clientRequestId'> }) =>
      updateNutritionLog(input.id, input.body),
    onSuccess: async () => invalidateNutrition(client, tenantId),
  });
}

export function useDeleteNutritionLog() {
  const tenantId = useTenantId();
  const client = useQueryClient();
  return useMutation({
    mutationFn: (id: string) => deleteNutritionLog(id),
    onSuccess: async () => invalidateNutrition(client, tenantId),
  });
}

export function useFoodSearch(term: string) {
  const tenantId = useTenantId();
  return useQuery({
    queryKey: tenantKey(tenantId, 'nutrition', 'foods', term),
    enabled: Boolean(tenantId),
    queryFn: ({ signal }) => searchFoods(term, signal),
  });
}

export function useActiveMealPlan() {
  const tenantId = useTenantId();
  return useQuery({
    queryKey: tenantKey(tenantId, 'nutrition', 'meal-plan', 'active'),
    enabled: Boolean(tenantId),
    retry: (count, error) => !isNotFound(error) && count < 1,
    queryFn: ({ signal }) => getActiveMealPlan(signal),
  });
}

export function useGenerateMealPlan() {
  const tenantId = useTenantId();
  const client = useQueryClient();
  return useMutation({
    mutationFn: () => generateMealPlan(),
    onSuccess: async () => invalidateNutrition(client, tenantId),
  });
}

export function useReplacePlannedItem() {
  const tenantId = useTenantId();
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: { itemId: string; foodName: string; quantity: number; unit: string; calories: number; protein: number; carbohydrates: number; fat: number }) =>
      replacePlannedItem(input.itemId, input),
    onSuccess: async () => invalidateNutrition(client, tenantId),
  });
}

export function useLogPlannedMeal() {
  const tenantId = useTenantId();
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: { plannedMealId: string; logDate: string; clientRequestId?: string }) =>
      logPlannedMeal(input.plannedMealId, input.logDate, input.clientRequestId),
    onSuccess: async () => invalidateNutrition(client, tenantId),
  });
}

export function useShoppingList() {
  const tenantId = useTenantId();
  return useQuery({
    queryKey: tenantKey(tenantId, 'nutrition', 'shopping'),
    enabled: Boolean(tenantId),
    retry: (count, error) => !isNotFound(error) && count < 1,
    queryFn: ({ signal }) => listShoppingItems(signal),
  });
}

export function useAddShoppingItem() {
  const tenantId = useTenantId();
  const client = useQueryClient();
  return useMutation({
    mutationFn: (body: { name: string; quantityLabel: string; category?: string | null }) => addShoppingItem(body),
    onSuccess: async () => invalidateNutrition(client, tenantId),
  });
}

export function useSetShoppingPurchased() {
  const tenantId = useTenantId();
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: { id: string; isPurchased: boolean }) => setShoppingPurchased(input.id, input.isPurchased),
    onSuccess: async () => invalidateNutrition(client, tenantId),
  });
}

export function useWaterLogs(date: string) {
  const tenantId = useTenantId();
  return useQuery({
    queryKey: tenantKey(tenantId, 'nutrition', 'water', date),
    enabled: Boolean(tenantId && date),
    queryFn: ({ signal }) => listWaterLogs(date, signal),
  });
}

export function useCreateWaterLog() {
  const tenantId = useTenantId();
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: { logDate: string; amountMillilitres: number }) => createWaterLog(input.logDate, input.amountMillilitres),
    onSuccess: async () => invalidateNutrition(client, tenantId),
  });
}

export function useDeleteWaterLog() {
  const tenantId = useTenantId();
  const client = useQueryClient();
  return useMutation({
    mutationFn: (id: string) => deleteWaterLog(id),
    onSuccess: async () => invalidateNutrition(client, tenantId),
  });
}

export function useHabits(date: string) {
  const tenantId = useTenantId();
  return useQuery({
    queryKey: tenantKey(tenantId, 'nutrition', 'habits', date),
    enabled: Boolean(tenantId && date),
    queryFn: ({ signal }) => listHabits(date, signal),
  });
}

export function useSetHabit() {
  const tenantId = useTenantId();
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: { habitId: string; logDate: string; isCompleted: boolean }) => setHabit(input.habitId, input.logDate, input.isCompleted),
    onSuccess: async () => invalidateNutrition(client, tenantId),
  });
}

export function useRecipes(search: string, tag: string | null) {
  const tenantId = useTenantId();
  return useQuery({
    queryKey: tenantKey(tenantId, 'nutrition', 'recipes', search, tag ?? 'all'),
    enabled: Boolean(tenantId),
    queryFn: ({ signal }) => listRecipes(search || null, tag, 1, signal),
  });
}

export function useRecipe(id: string) {
  const tenantId = useTenantId();
  return useQuery({
    queryKey: tenantKey(tenantId, 'nutrition', 'recipe', id),
    enabled: Boolean(tenantId && id),
    queryFn: ({ signal }) => getRecipe(id, signal),
  });
}

export function useToggleRecipeFavorite() {
  const tenantId = useTenantId();
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: { id: string; isFavorite: boolean }) => toggleRecipeFavorite(input.id, input.isFavorite),
    onSuccess: async () => invalidateNutrition(client, tenantId),
  });
}

export function useLogRecipe() {
  const tenantId = useTenantId();
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: { id: string; logDate: string; mealType: string; servings: number; clientRequestId?: string }) =>
      logRecipe(input.id, input),
    onSuccess: async () => invalidateNutrition(client, tenantId),
  });
}

export function useAnalyzeFoodScan() {
  return useMutation({
    mutationFn: (input: { uri: string; mimeType: string; fileName: string; mealType?: string; memberNotes?: string; servingContext?: string }) =>
      analyzeFoodScan(input),
  });
}

export function useConfirmFoodScan() {
  const tenantId = useTenantId();
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: { logDate: string; mealType: MealType; clientRequestId?: string; items: FoodScanConfirmItem[] }) =>
      confirmFoodScan(input),
    onSuccess: async () => invalidateNutrition(client, tenantId),
  });
}

export function useNutritionProgress(from: string, to: string) {
  const tenantId = useTenantId();
  return useQuery({
    queryKey: tenantKey(tenantId, 'nutrition', 'progress', from, to),
    enabled: Boolean(tenantId && from && to),
    queryFn: ({ signal }) => getNutritionProgress(from, to, signal),
  });
}
