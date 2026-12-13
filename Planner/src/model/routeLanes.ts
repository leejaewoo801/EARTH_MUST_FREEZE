import type { Point } from './routeObstacles';

export const ROUTE_LANE_GAP = 12;
const epsilon = 1e-6;
const minimumSpacing = 4;
const offsetBucket = 6;

export type RouteLane = { start: Point; end: Point; output: string | undefined; min: number; max: number; offset: number };

function span(start: Point, end: Point) {
  const dx = end.x - start.x;
  const dy = end.y - start.y;
  if (Math.abs(dx) <= epsilon && Math.abs(dy) <= epsilon) return;
  const axis = Math.abs(dx) >= Math.abs(dy) ? 'x' : 'y';
  const across = axis === 'x' ? 'y' : 'x';
  const run = end[axis] - start[axis];
  const slope = (end[across] - start[across]) / run;
  const offset = start[across] - slope * start[axis];
  const direction = `${axis}:${Math.round(slope / epsilon)}`;
  return { direction, run, slope, offset, min: Math.min(start[axis], end[axis]), max: Math.max(start[axis], end[axis]) };
}

export const outputLaneKey = (id: string, point: Point) => JSON.stringify([id, point.x, point.y]);

export class RouteLanes {
  private lines = new Map<string, RouteLane[]>();
  private portUses = new Map<string, number>();

  private *segments(points: readonly Point[], output: string) {
    let first: ReturnType<typeof span>;
    let leading = true;
    for (let i = 1; i < points.length; i++) {
      const start = points[i - 1]!;
      const end = points[i]!;
      const line = span(start, end);
      if (!line) continue;
      first ??= line;
      leading &&= first.direction === line.direction && Math.abs(first.offset - line.offset) <= epsilon &&
        Math.sign(first.run) === Math.sign(line.run);
      yield { ...line, start, end, output: leading ? output : undefined };
    }
  }

  private overlap({ direction, slope, offset, min, max }: NonNullable<ReturnType<typeof span>>, output?: string) {
    const bucket = Math.floor(offset / offsetBucket);
    for (let neighbor = bucket - 1; neighbor <= bucket + 1; neighbor++) {
      const match = this.lines.get(`${direction}:${neighbor}`)?.find(lane => (output === undefined || output !== lane.output) &&
        Math.abs(offset - lane.offset) < minimumSpacing * Math.hypot(1, slope) &&
        Math.min(max, lane.max) - Math.max(min, lane.min) > epsilon);
      if (match) return match;
    }
  }

  block(start: Point, end: Point, output?: string) {
    const line = span(start, end);
    if (line) return this.overlap(line, output);
  }

  conflicts(points: readonly Point[], output: string): RouteLane[] {
    const matches = new Set<RouteLane>();
    for (const line of this.segments(points, output)) {
      const match = this.overlap(line, line.output);
      if (match) matches.add(match);
    }
    return [...matches];
  }

  reserve(points: readonly Point[], output: string) {
    if (points.length > 1) for (const point of [points[0]!, points.at(-1)!]) {
      const key = `${point.x},${point.y}`;
      this.portUses.set(key, (this.portUses.get(key) ?? 0) + 1);
    }
    for (const { direction, start, end, output: shared, min, max, offset } of this.segments(points, output)) {
      const key = `${direction}:${Math.floor(offset / offsetBucket)}`;
      const lanes = this.lines.get(key) ?? [];
      lanes.push({ start, end, output: shared, min, max, offset });
      this.lines.set(key, lanes);
    }
  }

  countAt({ x, y }: Point) {
    return this.portUses.get(`${x},${y}`) ?? 0;
  }
}

export type RouteLaneConstraints = { lanes: RouteLanes; output: string; conflicts: readonly RouteLane[] };
