import type { TaskClassification } from '../types/api.types';

export const taskColorOptions: readonly TaskClassification[] = ['Undecided', 'Green', 'Red', 'Excluded'];

export const taskColorLabels: Record<TaskClassification, string> = {
  Undecided: 'Undecided',
  Green: 'Green',
  Red: 'Red',
  Excluded: 'Not classified',
};
