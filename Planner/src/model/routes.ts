import type { DiagramEdge } from './schema';
import { outputLaneKey, ROUTE_LANE_GAP, RouteLanes } from './routeLanes';
import { expand, MIN_ROUTE_CLEARANCE, obstacleDetour, overlapsInterior, ROUTE_CLEARANCE, segmentEnters } from './routeObstacles';
import type { Bounds, Point, RouteObstacle } from './routeObstacles';

export type { Bounds } from './routeObstacles';
type Cubic = [Point, Point, Point, Point];
type CurveSection = { curve: Cubic; start: number; end: number };
export type WiredRoute = { id: string; source: string; target: string; points: Point[]; curves?: CurveSection[] };
export type RouteRequest = Pick<WiredRoute, 'id' | 'source' | 'target'> & {
  from: Point; to: Point; style: DiagramEdge['routingSettings']['style'];
};
type RouteGeometry = Pick<WiredRoute, 'points' | 'curves'>;
type Hop = { from: number; to: number; radius: number; sweep: number };
type Part = { start: Point; end: Point; curve?: Cubic; hops: Hop[] };
type Segment = { route: WiredRoute; ordinal: number; part: Part; from: number; to: number;
  start: Point; end: Point; minX: number; maxX: number; minY: number; maxY: number };

export function orthogonal(source: Point, target: Point, vertical: boolean, offset = 0): Point[] {
  const a = vertical ? { x: source.y, y: source.x } : source;
  const b = vertical ? { x: target.y, y: target.x } : target;
  const middle = Math.round((a.x + b.x) / 2 + offset);
  const turn = (a.y + b.y) / 2 + (Math.abs(a.y - b.y) < 25 ? 47 : 0) + offset;
  const points = b.x - a.x > 58 ? [a, { x: middle, y: a.y }, { x: middle, y: b.y }, b] : [
    a, { x: a.x + 23 + offset / 3, y: a.y }, { x: a.x + 23 + offset / 3, y: turn },
    { x: b.x - 23 - offset / 3, y: turn }, { x: b.x - 23 - offset / 3, y: b.y }, b,
  ];
  return points.filter((point, index) => index === 0 || point.x !== points[index - 1]?.x || point.y !== points[index - 1]?.y)
    .map(point => vertical ? { x: point.y, y: point.x } : point);
}

const radius = 6;
const magnitude = (point: Point) => Math.hypot(point.x, point.y);
const subtract = (a: Point, b: Point): Point => ({ x: a.x - b.x, y: a.y - b.y });
const cross = (a: Point, b: Point) => a.x * b.y - a.y * b.x;
const mix = (start: Point, vector: Point, fraction: number) => ({ x: start.x + vector.x * fraction, y: start.y + vector.y * fraction });
const coordinates = ({ x, y }: Point) => `${x} ${y}`;

function cubicPoint([a, b, c, d]: Cubic, t: number) {
  const f = 1 - t;
  return {
    x: f ** 3 * a.x + 3 * f ** 2 * t * b.x + 3 * f * t ** 2 * c.x + t ** 3 * d.x,
    y: f ** 3 * a.y + 3 * f ** 2 * t * b.y + 3 * f * t ** 2 * c.y + t ** 3 * d.y,
  };
}

function tangent([a, b, c, d]: Cubic, t: number) {
  const f = 1 - t;
  return {
    x: 3 * (f ** 2 * (b.x - a.x) + 2 * f * t * (c.x - b.x) + t ** 2 * (d.x - c.x)),
    y: 3 * (f ** 2 * (b.y - a.y) + 2 * f * t * (c.y - b.y) + t ** 2 * (d.y - c.y)),
  };
}

function curveDelta(source: Point, target: Point, vertical: boolean): Point {
  const forward = vertical ? target.y - source.y : target.x - source.x;
  const span = forward > 0 ? Math.max(16, forward / 2) : 24 + Math.sqrt(-forward) * 5;
  return vertical ? { x: 0, y: span } : { x: span, y: 0 };
}

function appendCurve(points: Point[], curve: Cubic, count = Math.min(36, Math.max(10, Math.ceil(magnitude(subtract(curve[3], curve[0])) / 24)))): CurveSection {
  const start = points.length - 1;
  for (let i = 1; i <= count; i++) points.push(cubicPoint(curve, i / count));
  return { curve, start, end: points.length - 1 };
}

export function curved(source: Point, target: Point, vertical: boolean): Pick<WiredRoute, 'points' | 'curves'> {
  const delta = curveDelta(source, target, vertical);
  const points = [source];
  const section = appendCurve(points, [source, mix(source, delta, 1), mix(target, delta, -1), target]);
  return { points, curves: [section] };
}

function curveEnters(box: Bounds, [a, b, c, d]: Cubic, depth = 0): boolean {
  // 제어점의 범위를 벗어나는 곡선은 없다. 범위가 겹칠 때만 곡선을 나눠 더 좁은 범위를 검사한다.
  if (!overlapsInterior(box, Math.min(a.x, b.x, c.x, d.x), Math.min(a.y, b.y, c.y, d.y),
    Math.max(a.x, b.x, c.x, d.x), Math.max(a.y, b.y, c.y, d.y))) return false;
  if (depth === 10) return true;
  const ab = mix(a, subtract(b, a), .5);
  const bc = mix(b, subtract(c, b), .5);
  const cd = mix(c, subtract(d, c), .5);
  const left = mix(ab, subtract(bc, ab), .5);
  const right = mix(bc, subtract(cd, bc), .5);
  const middle = mix(left, subtract(right, left), .5);
  return curveEnters(box, [a, ab, left, middle], depth + 1) || curveEnters(box, [middle, right, cd, d], depth + 1);
}

function roundedDetour(path: Point[], obstacles: readonly Bounds[]): RouteGeometry {
  const points = [path[0]!];
  const curves: CurveSection[] = [];
  const lineTo = (end: Point) => {
    const start = points.at(-1)!;
    const delta = subtract(end, start);
    if (magnitude(delta) > 0) curves.push(appendCurve(points, [start, mix(start, delta, 1 / 3), mix(start, delta, 2 / 3), end], 1));
  };
  for (let i = 1; i < path.length - 1; i++) {
    const corner = path[i]!;
    const back = subtract(path[i - 1]!, corner);
    const forward = subtract(path[i + 1]!, corner);
    const size = Math.min(8, magnitude(back) / 2, magnitude(forward) / 2);
    const start = mix(corner, back, size / magnitude(back));
    const end = mix(corner, forward, size / magnitude(forward));
    const curve: Cubic = [start, mix(start, subtract(corner, start), .5523), mix(end, subtract(corner, end), .5523), end];
    if (obstacles.some(box => curveEnters(box, curve))) lineTo(corner);
    else {
      lineTo(start);
      curves.push(appendCurve(points, curve));
    }
  }
  lineTo(path.at(-1)!);
  return { points, curves };
}

export function buildRoute(source: Point, target: Point, vertical: boolean, style: DiagramEdge['routingSettings']['style'],
  obstacles: readonly RouteObstacle[], sourceId: string, targetId: string, lanes?: RouteLanes): RouteGeometry {
  const direct: RouteGeometry = style === 'curve' ? curved(source, target, vertical)
    : { points: style === 'straight' ? [source, target] : orthogonal(source, target, vertical) };
  const blockersOf = ({ points, curves }: RouteGeometry) => obstacles.filter(box => {
    const bounds = box.id === sourceId || box.id === targetId ? box : expand(box, ROUTE_CLEARANCE);
    return curves ? curves.some(({ curve }) => curveEnters(bounds, curve))
      : points.some((end, i) => i > 0 && segmentEnters(bounds, points[i - 1]!, end));
  });
  const blockers = blockersOf(direct);
  const output = outputLaneKey(sourceId, source);
  const conflicts = lanes?.conflicts(direct.points, output) ?? [];
  const forward = vertical ? target.y - source.y : target.x - source.x;
  if (!blockers.length && !conflicts.length && (style !== 'straight' || forward > 0)) return direct;

  // 단순 직각 경로는 가운데 구간을 옆으로 옮겨 먼저 분리해 본다.
  if (lanes && conflicts.length && style !== 'curve' && forward > 58) {
    for (const offset of [-1, 1, -2, 2, -3, 3]) {
      const points = orthogonal(source, target, vertical, offset * ROUTE_LANE_GAP);
      if (!lanes.conflicts(points, output).length && !blockersOf({ points }).length) return { points };
    }
  }

  const blockedIds = new Set(blockers.map(box => box.id));
  const constraints = lanes && { lanes, output, conflicts };
  const detour = obstacleDetour(source, target, vertical, sourceId, targetId, obstacles, blockedIds, false, constraints)
    ?? obstacleDetour(source, target, vertical, sourceId, targetId, obstacles, blockedIds, true, constraints);
  if (detour) {
    if (style === 'curve') {
      const rounded = roundedDetour(detour.points, detour.boxes);
      if (!lanes?.conflicts(rounded.points, output).length) return rounded;
    }
    return { points: detour.points };
  }
  // 안전한 경로가 없으면 연결은 보존하고 노드 배치가 바뀔 때 다시 계산한다.
  return { points: [] };
}

export function buildRoutes(requests: RouteRequest[], obstacles: readonly RouteObstacle[], vertical: boolean): WiredRoute[] {
  const lanes = new RouteLanes();
  return requests.map(({ id, source, target, from, to, style }) => {
    const geometry = buildRoute(from, to, vertical, style, obstacles, source, target, lanes);
    lanes.reserve(geometry.points, outputLaneKey(source, from));
    return { id, source, target, ...geometry };
  });
}

function interleaved(a: Segment, t: number, b: Segment, u: number) {
  // 꺾임점에서는 네 방향이 번갈아 나오는 경우에만 실제 교차다. 닿거나 갈라지는 선에는 호를 그리지 않는다.
  const arms = (segment: Segment, fraction: number, owner: number) => {
    const previous = fraction === 0 ? segment.route.points[segment.ordinal - 2] : segment.start;
    if (!previous) return [];
    const point = mix(segment.start, subtract(segment.end, segment.start), fraction);
    return [previous, segment.end].map(end => ({ owner, angle: Math.atan2(end.y - point.y, end.x - point.x) }));
  };
  const ordered = [...arms(a, t, 0), ...arms(b, u, 1)].sort((first, second) => first.angle - second.angle);
  return ordered.length === 4 && ordered.every((arm, index) => {
    const next = ordered[(index + 1) % ordered.length]!;
    const gap = (next.angle - arm.angle + 2 * Math.PI) % (2 * Math.PI);
    return arm.owner !== next.owner && gap > 1e-7;
  });
}

function position(part: Part, fraction: number): Point {
  return part.curve ? cubicPoint(part.curve, fraction) : mix(part.start, subtract(part.end, part.start), fraction);
}

function direction(part: Part, fraction: number): Point {
  return part.curve ? tangent(part.curve, fraction) : subtract(part.end, part.start);
}

function intersection(a: Segment, b: Segment) {
  const av = subtract(a.end, a.start);
  const bv = subtract(b.end, b.start);
  const divider = cross(av, bv);
  if (Math.abs(divider) < 1e-8) return;
  const delta = subtract(b.start, a.start);
  const t = cross(delta, bv) / divider;
  const u = cross(delta, av) / divider;
  const epsilon = 1e-8;
  // 구간 끝은 다음 구간의 시작에서만 처리해 같은 교차를 두 번 세지 않는다.
  if (t < -epsilon || t >= 1 - epsilon || u < -epsilon || u >= 1 - epsilon) return;
  const first = t <= epsilon ? 0 : t;
  const second = u <= epsilon ? 0 : u;
  if ((first === 0 || second === 0) && !interleaved(a, first, b, second)) return;
  let x = a.from + (a.to - a.from) * first;
  let y = b.from + (b.to - b.from) * second;
  // 곡선은 표본 선분에서 찾은 교차를 실제 베지어 경로 위에서 보정한다.
  if (a.part.curve || b.part.curve) {
    for (let i = 0; i < 4; i++) {
      const da = direction(a.part, x);
      const db = direction(b.part, y);
      const difference = subtract(position(b.part, y), position(a.part, x));
      const determinant = cross(da, db);
      if (Math.abs(determinant) < epsilon) break;
      const nextX = x + cross(difference, db) / determinant;
      const nextY = y + cross(difference, da) / determinant;
      if (nextX < 0 || nextX > 1 || nextY < 0 || nextY > 1) break;
      x = nextX;
      y = nextY;
    }
  }
  if (magnitude(subtract(position(a.part, x), position(b.part, y))) > .5) return;
  return { x, y };
}

type BridgeObstacle = { padded: Bounds; safe: Bounds };

function addHop(part: Part, fraction: number, boxes: BridgeObstacle[]) {
  const speed = magnitude(direction(part, fraction));
  const available = Math.min(fraction, 1 - fraction) * speed * .95;
  for (const size of [Math.min(radius, available), radius * 2 / 3, radius / 3]) {
    if (size < 2 || size > available) continue;
    const from = fraction - size / speed;
    const to = fraction + size / speed;
    if (part.hops.some(hop => from < hop.to && to > hop.from)) continue;
    const start = position(part, from);
    const end = position(part, to);
    const chord = subtract(end, start);
    const length = magnitude(chord);
    if (length < 1e-7) continue;
    const middle = mix(start, chord, .5);
    // 호의 반원 범위를 검사해 장애물 쪽이면 반대 방향으로 그린다.
    const sweep = Number(Math.abs(chord.x) >= Math.abs(chord.y) ? chord.x > 0 : chord.y > 0);
    for (const side of [sweep, 1 - sweep]) {
      const normal = { x: chord.y * (side ? 1 : -1), y: chord.x * (side ? -1 : 1) };
      const extent = Math.max(length / 2, size);
      const minX = normal.x <= 0 ? middle.x - extent : Math.min(start.x, end.x);
      const maxX = normal.x >= 0 ? middle.x + extent : Math.max(start.x, end.x);
      const minY = normal.y <= 0 ? middle.y - extent : Math.min(start.y, end.y);
      const maxY = normal.y >= 0 ? middle.y + extent : Math.max(start.y, end.y);
      if (boxes.some(({ padded, safe }) => overlapsInterior(
        segmentEnters(padded, start, end) ? safe : padded, minX, minY, maxX, maxY))) continue;
      part.hops.push({ from, to, radius: size, sweep: side });
      return true;
    }
  }
  return false;
}

function drawPart(part: Part, from: number, to: number): string {
  const end = position(part, to);
  if (!part.curve) return ` L ${coordinates(end)}`;
  // 교차 인근만 호로 대체하고 나머지는 원래 베지어 곡선의 부분 구간으로 이어 그린다.
  const start = position(part, from);
  const span = (to - from) / 3;
  return ` C ${coordinates(mix(start, direction(part, from), span))} ${coordinates(mix(end, direction(part, to), -span))} ${coordinates(end)}`;
}

export function edgePaths(routes: WiredRoute[], boxes: Bounds[], bridges: boolean): Map<string, string> {
  const lanes: Segment[] = [];
  const parts = new Map<string, Part[]>();
  for (const route of routes) {
    const list: Part[] = [];
    let sectionIndex = 0;
    let sectionPart: Part | undefined;
    for (let i = 1; i < route.points.length; i++) {
      const start = route.points[i - 1]!;
      const end = route.points[i]!;
      if (start.x === end.x && start.y === end.y) continue;
      while (route.curves?.[sectionIndex] && i > route.curves[sectionIndex]!.end) {
        sectionIndex++;
        sectionPart = undefined;
      }
      const section = route.curves?.[sectionIndex];
      const part: Part = sectionPart ?? { start, end, curve: section?.curve, hops: [] };
      if (!sectionPart) list.push(part);
      if (section) sectionPart = part;
      if (bridges) {
        const count = section ? section.end - section.start : 1;
        const from = section ? (i - 1 - section.start) / count : 0;
        lanes.push({ route, ordinal: i, part, from, to: from + 1 / count, start, end,
          minX: Math.min(start.x, end.x), maxX: Math.max(start.x, end.x), minY: Math.min(start.y, end.y), maxY: Math.max(start.y, end.y) });
      }
    }
    parts.set(route.id, list);
  }
  const obstacles = bridges ? boxes.map(box => ({ padded: expand(box, ROUTE_CLEARANCE), safe: expand(box, MIN_ROUTE_CLEARANCE) })) : [];
  // X축으로 정렬하고 구간이 겹치는 선분만 교차 후보로 유지한다.
  let active: Segment[] = [];
  for (const current of lanes.sort((a, b) => a.minX - b.minX || a.ordinal - b.ordinal)) {
    active = active.filter(lane => lane.maxX >= current.minX);
    for (const lane of active) {
      if (lane.maxY < current.minY || lane.minY > current.maxY) continue;
      const a = lane.route;
      const b = current.route;
      if (a.id === b.id) continue;
      const hit = intersection(lane, current);
      if (!hit) continue;
      // 교차점이 꺾임점에 너무 가까우면 다른 선에 호를 그린다.
      if (a.id.localeCompare(b.id) > 0) {
        if (!addHop(lane.part, hit.x, obstacles)) addHop(current.part, hit.y, obstacles);
      } else if (!addHop(current.part, hit.y, obstacles)) addHop(lane.part, hit.x, obstacles);
    }
    active.push(current);
  }
  const result = new Map<string, string>();
  for (const route of routes) {
    const first = route.points[0];
    if (!first) continue;
    let path = `M ${coordinates(first)}`;
    for (const part of parts.get(route.id) ?? []) {
      let previous = 0;
      for (const hop of part.hops.sort((a, b) => a.from - b.from)) {
        path += drawPart(part, previous, hop.from);
        path += ` A ${hop.radius} ${hop.radius} 0 0 ${hop.sweep} ${coordinates(position(part, hop.to))}`;
        previous = hop.to;
      }
      path += drawPart(part, previous, 1);
    }
    result.set(route.id, path);
  }
  return result;
}
