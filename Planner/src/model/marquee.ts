import type { Bounds } from './routes';

type Point = Pick<Bounds, 'x' | 'y'>;

export function selectionBox(start: Point, end: Point): Bounds {
  return { x: Math.min(start.x, end.x), y: Math.min(start.y, end.y), width: Math.abs(end.x - start.x), height: Math.abs(end.y - start.y) };
}

export function boxSelected(box: Bounds, object: Bounds, crossing: boolean): boolean {
  const right = box.x + box.width;
  const bottom = box.y + box.height;
  const objectRight = object.x + object.width;
  const objectBottom = object.y + object.height;
  return crossing
    ? object.x <= right && objectRight >= box.x && object.y <= bottom && objectBottom >= box.y
    : object.x >= box.x && objectRight <= right && object.y >= box.y && objectBottom <= bottom;
}

export function segmentCrosses(box: Bounds, start: Point, end: Point): boolean {
  let from = 0;
  let to = 1;
  // X와 Y에서 상자 안으로 들어오는 선분 구간을 차례로 좁힌다.
  for (const axis of ['x', 'y'] as const) {
    const min = box[axis];
    const max = min + (axis === 'x' ? box.width : box.height);
    const delta = end[axis] - start[axis];
    if (!delta) {
      if (start[axis] < min || start[axis] > max) return false;
      continue;
    }
    const entry = (min - start[axis]) / delta;
    const exit = (max - start[axis]) / delta;
    from = Math.max(from, Math.min(entry, exit));
    to = Math.min(to, Math.max(entry, exit));
    if (from > to) return false;
  }
  return true;
}
