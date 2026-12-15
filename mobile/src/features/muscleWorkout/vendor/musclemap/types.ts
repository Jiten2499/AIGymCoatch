/** Local copy of the framework-free @musclemap/assets diagram types. */

export type BodySide = 'LEFT' | 'RIGHT' | 'CENTER';

export type MusclePath = {
  group: string;
  side: 'LEFT' | 'CENTER';
  d: string;
  id?: string;
};

export type OutlinePath = {
  id: string;
  side: 'LEFT' | 'CENTER';
  d: string;
};

export type BodyDiagram = {
  id: string;
  sex: 'MALE' | 'FEMALE';
  view: 'FRONT' | 'BACK';
  viewBox: string;
  centerX: number;
  regionBox?: Record<string, string>;
  outline: OutlinePath[];
  muscles: MusclePath[];
};
