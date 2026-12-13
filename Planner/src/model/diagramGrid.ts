import type { DiagramNode } from './schema';

export const DIAGRAM_GRID_GAP = 20;

export const snapCoordinate = (coordinate: number) => Math.round(coordinate / DIAGRAM_GRID_GAP) * DIAGRAM_GRID_GAP;

export function snapNodePosition({ x, y }: DiagramNode['position']): DiagramNode['position'] {
  return { x: snapCoordinate(x), y: snapCoordinate(y) };
}
