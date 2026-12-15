import { FEMALE_BACK } from './female-back';
import { FEMALE_FRONT } from './female-front';
import { MALE_BACK } from './male-back';
import { MALE_FRONT } from './male-front';
import type { BodyDiagram } from './types';

export type AnatomySex = 'male' | 'female';
export type AnatomyView = 'front' | 'back';

const diagrams: Record<AnatomySex, Record<AnatomyView, BodyDiagram>> = {
  male: { front: MALE_FRONT, back: MALE_BACK },
  female: { front: FEMALE_FRONT, back: FEMALE_BACK },
};

export function bodyDiagram(sex: AnatomySex, view: AnatomyView): BodyDiagram {
  return diagrams[sex][view];
}

export const anatomyViewBox = '0 0 1024 1536';
