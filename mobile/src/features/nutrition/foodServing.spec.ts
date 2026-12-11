import { foodDetailParamsFromCatalogue, isWeightUnit } from './foodServing';
import type { FoodCatalogueItem } from './types';

function food(partial: Partial<FoodCatalogueItem>): FoodCatalogueItem {
  return {
    id: 'food-1',
    name: 'Apple',
    category: 'Fruit',
    preparation: 'Raw',
    defaultUnit: 'piece',
    defaultServingGrams: 150,
    caloriesPer100g: 52,
    proteinPer100g: 0.3,
    carbohydratesPer100g: 13.8,
    fatPer100g: 0.2,
    ...partial,
  };
}

describe('foodServing', () => {
  it('detects weight units', () => {
    expect(isWeightUnit('g')).toBe(true);
    expect(isWeightUnit('Piece')).toBe(false);
    expect(isWeightUnit('bowl')).toBe(false);
  });

  it('defaults count units to one serving with scaled macros', () => {
    const params = foodDetailParamsFromCatalogue(food({}), 'Breakfast', '2026-12-10');
    expect(params.unit).toBe('piece');
    expect(params.basisQuantity).toBe(1);
    expect(params.initialQuantity).toBe(1);
    expect(params.calories).toBe(78);
    expect(params.protein).toBe(0.45);
    expect(params.carbohydrates).toBe(20.7);
    expect(params.fat).toBe(0.3);
  });

  it('keeps gram foods on a 100 g basis with default serving grams', () => {
    const params = foodDetailParamsFromCatalogue(food({
      name: 'Paneer',
      defaultUnit: 'g',
      defaultServingGrams: 100,
      caloriesPer100g: 265,
      proteinPer100g: 18.3,
      carbohydratesPer100g: 1.2,
      fatPer100g: 20.8,
    }));
    expect(params.basisQuantity).toBe(100);
    expect(params.initialQuantity).toBe(100);
    expect(params.calories).toBe(265);
    expect(params.unit).toBe('g');
  });
});
