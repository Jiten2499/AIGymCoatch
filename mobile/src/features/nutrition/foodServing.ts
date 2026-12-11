import type { AppStackParamList } from '../../app/navigation/types';
import type { FoodCatalogueItem } from './types';

type FoodDetailParams = AppStackParamList['NutritionFoodDetail'];

const weightUnits = new Set(['g', 'gram', 'grams', 'ml', 'millilitre', 'millilitres', 'milliliter', 'milliliters']);

export function isWeightUnit(unit: string | null | undefined): boolean {
  return weightUnits.has((unit ?? '').trim().toLowerCase());
}

function roundMacro(value: number): number {
  return Math.round(value * 100) / 100;
}

/** Build food-detail route params using catalogue default serving instead of always 100. */
export function foodDetailParamsFromCatalogue(
  food: FoodCatalogueItem,
  mealType?: string,
  date?: string,
): FoodDetailParams {
  const unit = food.defaultUnit?.trim() || 'g';
  const servingGrams = food.defaultServingGrams > 0 ? food.defaultServingGrams : 100;

  if (isWeightUnit(unit)) {
    return {
      foodName: food.name,
      category: food.category,
      unit,
      basisQuantity: 100,
      calories: food.caloriesPer100g,
      protein: food.proteinPer100g,
      carbohydrates: food.carbohydratesPer100g,
      fat: food.fatPer100g,
      mealType,
      date,
      initialQuantity: servingGrams,
    };
  }

  const factor = servingGrams / 100;
  return {
    foodName: food.name,
    category: food.category,
    unit,
    basisQuantity: 1,
    calories: roundMacro(food.caloriesPer100g * factor),
    protein: roundMacro(food.proteinPer100g * factor),
    carbohydrates: roundMacro(food.carbohydratesPer100g * factor),
    fat: roundMacro(food.fatPer100g * factor),
    mealType,
    date,
    initialQuantity: 1,
  };
}
