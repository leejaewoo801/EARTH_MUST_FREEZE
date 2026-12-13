import { DIAGRAM_GRID_GAP } from './diagramGrid';
import { segmentCrosses } from './marquee';
import { ROUTE_LANE_GAP } from './routeLanes';
import type { RouteLane, RouteLaneConstraints } from './routeLanes';

export type Point = { x: number; y: number };
export type Bounds = Point & { width: number; height: number };
export type RouteObstacle = Bounds & { id: string };
export const ROUTE_CLEARANCE = DIAGRAM_GRID_GAP * 2;
export const MIN_ROUTE_CLEARANCE = 2;

type SearchStep = { column: number; row: number; axis: number; cost: number; priority: number; previous?: SearchStep };

const epsilon = 1e-7;
const bendCost = 18;
const distance = (a: Point, b: Point) => Math.abs(a.x - b.x) + Math.abs(a.y - b.y);

export function expand<T extends Bounds>(box: T, margin: number): T {
  return { ...box, x: box.x - margin, y: box.y - margin, width: box.width + 2 * margin, height: box.height + 2 * margin };
}

export function overlapsInterior(box: Bounds, minX: number, minY: number, maxX: number, maxY: number) {
  return maxX > box.x + epsilon && minX < box.x + box.width - epsilon &&
    maxY > box.y + epsilon && minY < box.y + box.height - epsilon;
}

export function segmentEnters(box: Bounds, start: Point, end: Point): boolean {
  if (!overlapsInterior(box, Math.min(start.x, end.x), Math.min(start.y, end.y), Math.max(start.x, end.x), Math.max(start.y, end.y))) return false;
  // 여유 영역의 경계는 따라갈 수 있지만 사각형 내부는 통과할 수 없다.
  return start.x === end.x || start.y === end.y || segmentCrosses(expand(box, -epsilon), start, end);
}

function touchesPath(box: Bounds, points: Point[]) {
  return points.some((end, index) => index > 0 && segmentEnters(box, points[index - 1]!, end));
}

class Frontier {
  private steps: SearchStep[] = [];

  push(step: SearchStep) {
    let index = this.steps.length;
    while (index > 0) {
      const parent = Math.floor((index - 1) / 2);
      if (this.steps[parent]!.priority <= step.priority) break;
      this.steps[index] = this.steps[parent]!;
      index = parent;
    }
    this.steps[index] = step;
  }

  take() {
    const first = this.steps[0];
    const last = this.steps.pop();
    if (!last || !this.steps.length) return first;
    let index = 0;
    while (index * 2 + 1 < this.steps.length) {
      const left = index * 2 + 1;
      const right = left + 1;
      const next = this.steps[right] && this.steps[right]!.priority < this.steps[left]!.priority ? right : left;
      if (last.priority <= this.steps[next]!.priority) break;
      this.steps[index] = this.steps[next]!;
      index = next;
    }
    this.steps[index] = last;
    return first;
  }
}

const moves = [[1, 0], [-1, 0], [0, 1], [0, -1]] as const;

type LaneSearch = { guides: Set<RouteLane>; block: (start: Point, end: Point) => RouteLane | undefined };

function findPath(start: Point, end: Point, boxes: Bounds[], vertical: boolean, lanes?: LaneSearch): Point[] | undefined {
  const guides = lanes ? [...lanes.guides].flatMap(lane => [lane.start, lane.end]) : [];
  const beside = (axis: 'x' | 'y') => guides.flatMap(point => [point[axis] - ROUTE_LANE_GAP, point[axis] + ROUTE_LANE_GAP]);
  const columns = [...new Set([start.x, end.x, ...boxes.flatMap(box => [box.x, box.x + box.width]), ...beside('x')])].sort((a, b) => a - b);
  const rows = [...new Set([start.y, end.y, ...boxes.flatMap(box => [box.y, box.y + box.height]), ...beside('y')])].sort((a, b) => a - b);
  const frontier = new Frontier();
  const visited = new Map<number, number>();
  const key = (column: number, row: number, axis: number) => (row * columns.length + column) * 2 + axis;
  frontier.push({ column: columns.indexOf(start.x), row: rows.indexOf(start.y), axis: Number(vertical), cost: 0, priority: distance(start, end) });

  for (let step = frontier.take(); step; step = frontier.take()) {
    const point = { x: columns[step.column]!, y: rows[step.row]! };
    if (point.x === end.x && point.y === end.y) {
      const path = [];
      for (let part: SearchStep | undefined = step; part; part = part.previous) path.push({ x: columns[part.column]!, y: rows[part.row]! });
      return path.reverse();
    }
    const currentKey = key(step.column, step.row, step.axis);
    if ((visited.get(currentKey) ?? Infinity) < step.cost) continue;
    for (const [dx, dy] of moves) {
      const column = step.column + dx;
      const row = step.row + dy;
      const x = columns[column];
      const y = rows[row];
      if (x === undefined || y === undefined) continue;
      const next = { x, y };
      const axis = Number(dy !== 0);
      const cost = step.cost + distance(point, next) + (axis === step.axis ? 0 : bendCost);
      const nextKey = key(column, row, axis);
      if (cost >= (visited.get(nextKey) ?? Infinity) || boxes.some(box => segmentEnters(box, point, next))) continue;
      const occupied = lanes?.block(point, next);
      if (occupied) {
        lanes?.guides.add(occupied);
        continue;
      }
      visited.set(nextKey, cost);
      frontier.push({ column, row, axis, cost, priority: cost + distance(next, end), previous: step });
    }
  }
}

function simplify(points: Point[]): Point[] {
  const result: Point[] = [];
  for (const point of points) {
    const previous = result.at(-1);
    if (previous && distance(previous, point) < epsilon) continue;
    const before = result.at(-2);
    if (previous && before && (before.x === point.x && previous.x === point.x || before.y === point.y && previous.y === point.y) &&
      distance(before, previous) + distance(previous, point) <= distance(before, point) + epsilon) result.pop();
    result.push(point);
  }
  return result;
}

export function obstacleDetour(source: Point, target: Point, vertical: boolean, sourceId: string, targetId: string,
  obstacles: readonly RouteObstacle[], blockers: ReadonlySet<string>, tight: boolean, constraints?: RouteLaneConstraints) {
  const lead = tight ? MIN_ROUTE_CLEARANCE : ROUTE_CLEARANCE;
  const axis = vertical ? 'y' : 'x';
  const start = { ...source, [axis]: source[axis] + lead };
  const end = { ...target, [axis]: target[axis] - lead };
  const boxes = obstacles.map(box => {
    const spaced = expand(box, ROUTE_CLEARANCE);
    // 포트 주변이 좁으면 연결점에 바로 닿는 여유 영역만 줄인다.
    const nearPort = box.id === sourceId || box.id === targetId || segmentEnters(spaced, source, start) || segmentEnters(spaced, end, target);
    return tight && nearPort ? expand(box, MIN_ROUTE_CLEARANCE) : spaced;
  });
  const side = vertical ? 'x' : 'y';
  const portals = (port: Point, center: Point, id: string, output?: string) => {
    // 여러 선이 한 입력에 들어갈 때는 각각 다른 각도로 마지막 구간을 연결한다.
    const steps = constraints ? [0, 1, -1, 2, -2, 3, -3, 4, -4, .5, -.5, 1.5, -1.5] : [0];
    const users = constraints?.lanes.countAt(port) ?? 0;
    for (let index = 1; index <= users; index++) {
      const step = index / (users + 1);
      steps.push(step, -step);
    }
    const available: Point[] = [];
    for (const step of steps) {
      const point = { ...center, [side]: center[side] + step * ROUTE_LANE_GAP };
      if (boxes.some(box => box.id !== id && segmentEnters(box, port, point)) || constraints?.lanes.block(port, point, output)) continue;
      available.push(point);
      if (available.length === 3) break;
    }
    return available;
  };

  // 먼저 기본 경로를 막는 노드만 탐색에 넣고, 우회 경로에 걸리는 노드를 추가한다.
  // 각 노드 경계에서만 꺾어도 되므로 빈 공간 전체를 탐색할 필요가 없다.
  const relevant = new Set([sourceId, targetId, ...blockers]);
  const guides = new Set(constraints?.conflicts);
  const search = constraints ? { guides, block: (a: Point, b: Point) => constraints.lanes.block(a, b) } : undefined;
  const starts = portals(source, start, sourceId, constraints?.output);
  const ends = portals(target, end, targetId);
  for (const from of starts) for (const to of ends) {
    while (true) {
      const guideCount = guides.size;
      const path = findPath(from, to, boxes.filter(box => relevant.has(box.id)), vertical, search);
      if (!path) {
        if (guides.size === guideCount) break;
        continue;
      }
      const blocked = boxes.filter(box => !relevant.has(box.id) && touchesPath(box, path));
      if (!blocked.length) return { points: simplify([source, ...path, target]), boxes };
      for (const box of blocked) relevant.add(box.id);
    }
  }
}
