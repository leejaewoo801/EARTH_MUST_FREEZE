import { expect, it } from 'vitest';
import { addNode, connectNodes, diagramEdges, disconnectEdges, editEdgeRouting } from '../src/model/editor';
import { captureDiagram, pasteDiagram, removeCapturedDiagram } from '../src/model/diagramClipboard';
import { DIAGRAM_GRID_GAP } from '../src/model/diagramGrid';
import { dependencyPath } from '../src/model/filters';
import { arrange } from '../src/model/layout';
import { boxSelected, segmentCrosses, selectionBox } from '../src/model/marquee';
import { buildRoute, buildRoutes, curved, edgePaths, orthogonal } from '../src/model/routes';
import type { RouteRequest, WiredRoute } from '../src/model/routes';
import { sample } from '../src/model/sample';
import type { DiagramEdge } from '../src/model/schema';
import { deserialize, serialize } from '../src/model/schema';

it('실제로 교차하는 연결선에 브리지를 만들고 같은 노드에 연결된 경우에도 표시한다', () => {
  const routes: WiredRoute[] = [
    { id: 'a', source: 'left', target: 'right', points: [{ x: 0, y: 50 }, { x: 100, y: 50 }] },
    { id: 'b', source: 'top', target: 'bottom', points: [{ x: 50, y: 0 }, { x: 50, y: 100 }] },
  ];
  expect(edgePaths(routes, [], true).get('b')).toContain('A 6 6');
  expect(edgePaths(routes, [], false).get('b')).not.toContain('A');
  expect(edgePaths(routes, [{ x: 50, y: 50, width: 10, height: 10 }], true).get('b')).not.toContain('A');
  routes[0]!.target = 'bottom';
  expect(edgePaths(routes, [], true).get('b')).toContain('A 6 6');
});

it('꺾임점에서 실제로 교차하면 다른 선에 브리지를 표시하고 분기나 접촉에는 표시하지 않는다', () => {
  const route = (id: string, points: [number, number][]): WiredRoute =>
    ({ id, source: 'source', target: id, points: points.map(([x, y]) => ({ x, y })) });
  const elbow = route('b', [[0, 50], [50, 50], [50, 100]]);
  const diagonal = route('a', [[0, 100], [100, 0]]);
  const touching = route('a', [[0, 0], [100, 100]]);
  const branch = route('a', [[0, 50], [50, 50], [50, 0]]);
  const paths = edgePaths([elbow, diagonal], [], true);
  expect(paths.get('a')).toContain('A 6 6');
  expect(paths.get('b')).not.toContain('A');
  for (const other of [touching, branch]) {
    expect([...edgePaths([elbow, other], [], true).values()].join('')).not.toContain('A');
  }
});

it('브리지를 노드 가까이에서 여유 영역 바깥쪽으로 그린다', () => {
  const routes: WiredRoute[] = [
    { id: 'a', source: 'top', target: 'bottom', points: [{ x: 50, y: 40 }, { x: 50, y: 100 }] },
    { id: 'b', source: 'left', target: 'right', points: [{ x: 0, y: 70 }, { x: 100, y: 70 }] },
  ];
  expect(edgePaths(routes, [{ x: 20, y: 0, width: 60, height: 30 }], true).get('b'))
    .toContain('A 6 6 0 0 0 ');
});

it('노드 선분의 꺾임과 수직 위치를 처리한다', () => {
  expect(orthogonal({ x: 0, y: 0 }, { x: 100, y: 0 }, false).every(point => point.y === 0)).toBe(true);
  expect(orthogonal({ x: 0, y: 0 }, { x: 0, y: 200 }, true).every(point => point.x === 0)).toBe(true);
});

it('베지어 곡선의 교차점에도 브리지를 추가한다', () => {
  const routes: WiredRoute[] = [
    { id: 'a', source: 'top', target: 'bottom', points: [{ x: 53, y: 0 }, { x: 53, y: 100 }] },
    { id: 'b', source: 'left', target: 'right', ...curved({ x: 0, y: 20 }, { x: 110, y: 75 }, false) },
  ];
  expect(edgePaths(routes, [], true).get('b')).toMatch(/C .+ A 6 6 .+ C /);
});

it('곡선의 표본 경계 교차에 브리지를 한 번만 추가한다', () => {
  const routes: WiredRoute[] = [
    { id: 'a', source: 'top', target: 'bottom', points: [{ x: 100, y: 0 }, { x: 100, y: 100 }] },
    { id: 'b', source: 'left', target: 'right', ...curved({ x: 0, y: 20 }, { x: 200, y: 80 }, false) },
  ];
  expect(edgePaths(routes, [], true).get('b')?.match(/ A /g)).toHaveLength(1);
});

it.each(['orthogonal', 'straight', 'curve'] as const)('%s 경로가 여러 노드를 피하고 양쪽 슬롯 위치를 유지한다', style => {
  const source = { x: 100, y: 30 };
  const target = { x: 360, y: 55 };
  const obstacles = [
    { id: 'a', x: 0, y: 0, width: 100, height: 60 },
    { id: 'b', x: 360, y: 20, width: 100, height: 60 },
    { id: 'middle', x: 160, y: 0, width: 110, height: 85 },
    { id: 'upper', x: 180, y: -90, width: 70, height: 89 },
    { id: 'lower', x: 245, y: 86, width: 80, height: 74 },
  ];
  const { points, curves } = buildRoute(source, target, false, style, obstacles, 'a', 'b');
  expect(points[0]).toEqual(source);
  expect(points.at(-1)).toEqual(target);
  expect(points.length).toBeGreaterThan(2);
  const protectedBoxes = obstacles.map(box => box.id === 'a' || box.id === 'b'
    ? { ...box, x: box.x + 1, width: box.width - 2 } : box);
  expect(points.slice(1).every((point, index) => protectedBoxes.every(box => !segmentCrosses(box, points[index]!, point)))).toBe(true);
  expect(Boolean(curves)).toBe(style === 'curve');
});

it('수직 방향에서 입력 포트가 위쪽에 있는 역방향 연결도 노드를 돌아서 연결한다', () => {
  const source = { x: 60, y: 240 };
  const target = { x: 30, y: 10 };
  const obstacles = [
    { id: 'a', x: 10, y: 180, width: 110, height: 60 },
    { id: 'b', x: 0, y: 10, width: 110, height: 60 },
    { id: 'middle', x: -5, y: 95, width: 125, height: 65 },
  ];
  const { points } = buildRoute(source, target, true, 'straight', obstacles, 'a', 'b');
  expect(points[0]).toEqual(source);
  expect(points[1]!.y).toBeGreaterThan(source.y);
  expect(points.at(-2)!.y).toBeLessThan(target.y);
  expect(points.at(-1)).toEqual(target);
  expect(points.slice(1).every((point, index) => obstacles.every(box =>
    !segmentCrosses({ x: box.x + 1, y: box.y + 1, width: box.width - 2, height: box.height - 2 }, points[index]!, point)))).toBe(true);
});

it('좁은 슬롯 간격에서는 여유 폭을 줄이고 포트가 가려지면 연결선만 숨긴다', () => {
  const source = { x: 100, y: 30 };
  const target = { x: 300, y: 30 };
  const endpoints = [{ id: 'a', x: 0, y: 0, width: 100, height: 60 }, { id: 'b', x: 300, y: 0, width: 100, height: 60 }];
  const middle = { id: 'middle', x: 106, y: 12, width: 100, height: 48 };
  const route = (x: number) => buildRoute(source, target, false, 'orthogonal', [...endpoints, { ...middle, x }], 'a', 'b').points;
  const narrow = route(middle.x);
  expect(narrow.at(-1)).toEqual(target);
  expect(narrow.slice(1).every((point, index) => !segmentCrosses(middle, narrow[index]!, point))).toBe(true);
  expect(route(95)).toEqual([]);
  expect(route(190).at(-1)).toEqual(target);
});

it.each(['orthogonal', 'straight', 'curve'] as const)('%s 우회선과 노드 사이에 배경 점 두 칸을 확보한다', style => {
  const source = { x: 100, y: 30 };
  const target = { x: 500, y: 30 };
  const middle = { id: 'middle', x: 250, y: 0, width: 100, height: 60 };
  const obstacles = [
    { id: 'a', x: 0, y: 0, width: 100, height: 60 },
    { id: 'b', x: 500, y: 0, width: 100, height: 60 },
    middle,
  ];
  const gap = DIAGRAM_GRID_GAP * 2;
  const inset = gap - .001;
  const protectedArea = { x: middle.x - inset, y: middle.y - inset, width: middle.width + 2 * inset, height: middle.height + 2 * inset };
  const { points } = buildRoute(source, target, false, style, obstacles, 'a', 'b');
  expect(points.at(-1)).toEqual(target);
  expect(points.slice(1).every((point, index) => !segmentCrosses(protectedArea, points[index]!, point))).toBe(true);
  expect(points.some(point => point.y === middle.y - gap || point.y === middle.y + middle.height + gap)).toBe(true);
});

it.each([false, true])('출력 슬롯이 여러 개일 때 같은 방향의 구간을 분리한다 (세로 배치 %s)', vertical => {
  const point = (x: number, y: number) => vertical ? { x: y, y: x } : { x, y };
  const requests: RouteRequest[] = [-60, 170, 320].map((y, index) => ({
    id: String(index), source: 'building', target: `item-${index}`, style: 'orthogonal',
    from: point(100, 30 + 16 * index), to: point(260, y),
  }));
  const routes = buildRoutes(requests, [], vertical);
  expect(routes.map(route => route.points.at(-1))).toEqual(requests.map(request => request.to));
  const columns = routes.slice(1).map(route => {
    const first = route.points[1]!;
    return vertical ? first.y : first.x;
  });
  expect(Math.abs(columns[0]! - columns[1]!)).toBeGreaterThanOrEqual(4);
});

it('같은 출력 슬롯의 첫 구간은 공유하고 평행한 구간을 첫 꺾임 이후 분리한다', () => {
  const from = { x: 100, y: 50 };
  const requests: RouteRequest[] = [210, 360].map((y, index) => ({
    id: String(index), source: 'building', target: `item-${index}`, style: 'orthogonal', from, to: { x: 320, y },
  }));
  const [a, b] = buildRoutes(requests, [], false);
  expect(a!.points[1]!.y).toBe(from.y);
  expect(b!.points[1]!.y).toBe(from.y);
  expect(Math.min(a!.points[1]!.x, b!.points[1]!.x)).toBeGreaterThan(from.x);
  expect(a!.points[1]!.x).not.toBe(b!.points[1]!.x);
});

it('같은 입력에 도착하는 선을 끝까지 분리하면서 정확한 입력 포트에 연결한다', () => {
  const to = { x: 430, y: 160 };
  const requests: RouteRequest[] = [40, 280].map((y, index) => ({
    id: String(index), source: `source-${index}`, target: 'item', style: 'orthogonal', from: { x: 130, y }, to,
  }));
  const obstacles = [
    { id: 'source-0', x: 30, y: 10, width: 100, height: 60 },
    { id: 'source-1', x: 30, y: 250, width: 100, height: 60 },
    { id: 'item', x: 430, y: 130, width: 100, height: 60 },
  ];
  const [first, second] = buildRoutes(requests, obstacles, false);
  expect(first!.points.at(-1)).toEqual(to);
  expect(second!.points.at(-1)).toEqual(to);
  expect(first!.points.at(-2)!.y).toBe(to.y);
  expect(second!.points.at(-2)!.y).not.toBe(to.y);
});

it.each(['orthogonal', 'straight', 'curve'] as const)('%s 경로는 같은 노드를 우회할 때 간격을 유지하며 평행 구간을 분리한다', style => {
  const from = { x: 100, y: 40 };
  const requests: RouteRequest[] = [16, 120].map((y, index) => ({
    id: String(index), source: 'source', target: `item-${index}`, style, from, to: { x: 550, y },
  }));
  const obstacles = [
    { id: 'source', x: 0, y: 10, width: 100, height: 60 },
    { id: 'middle', x: 215, y: -60, width: 180, height: 200 },
    { id: 'item-0', x: 550, y: -14, width: 100, height: 60 },
    { id: 'item-1', x: 550, y: 90, width: 100, height: 60 },
  ];
  const routes = buildRoutes(requests, obstacles, false);
  expect(routes.map(route => route.points.at(-1))).toEqual(requests.map(request => request.to));
  for (const { points } of routes) {
    expect(points.slice(1).every((point, index) =>
      !segmentCrosses({ x: 175.01, y: -99.99, width: 259.98, height: 279.98 }, points[index]!, point))).toBe(true);
  }
  const across = routes.map(({ points }) => points.find((end, index) => end.x > 300 && points[index - 1]!.x <= 300)!.y);
  expect(Math.abs(across[0]! - across[1]!)).toBeGreaterThanOrEqual(4);
});

it('기존 파일의 수동 꺾임점을 제거하고 연결선 스타일은 저장과 복사에서 보존한다', () => {
  const edge = sample.edges.find(row => row.sourceNodeId === 'node-iron-ore' && row.targetNodeId === 'node-smelt-iron')!;
  const styled = editEdgeRouting(sample, edge.id, { style: 'curve' });
  const legacy = { ...styled, edges: styled.edges.map(row => row.id === edge.id
    ? { ...row, routingSettings: { ...row.routingSettings, waypoints: [{ x: 200, y: 90 }] } } : row) };
  expect(deserialize(JSON.stringify(legacy))).toEqual(styled);
  expect(deserialize(serialize(styled))).toEqual(styled);
  expect(deserialize(JSON.stringify({ ...sample, schemaVersion: 2 }))).toEqual(sample);
  expect(editEdgeRouting(styled, edge.id, { style: 'curve' })).toBe(styled);
  const copied = captureDiagram(styled, new Set([edge.sourceNodeId, edge.targetNodeId]), new Set(), 'copy');
  const pasted = pasteDiagram(styled, copied).project;
  expect(pasted.edges.at(-1)?.routingSettings).toEqual({ style: 'curve' });
  expect(editEdgeRouting(styled, edge.id, { style: undefined }).edges.find(row => row.id === edge.id)?.routingSettings).toEqual({});
});

it('선택한 노드만 정렬하고 변경을 되돌릴 수 있도록 원본을 보존한다', () => {
  const result = arrange(sample, diagramEdges(sample), 'TB', 90, new Set(['node-iron-ore', 'node-smelt-iron']));
  const original = sample.nodes.find(node => node.id === 'node-iron-ore')!;
  const item = result.nodes.find(node => node.id === 'node-iron-ore')!;
  const recipe = result.nodes.find(node => node.id === 'node-smelt-iron')!;
  expect(recipe.position.y - item.position.y).toBe(155);
  expect(original.position).toEqual({ x: 0, y: 55 });
  expect(result.nodes.find(node => node.id === 'node-iron')).toBe(sample.nodes.find(node => node.id === 'node-iron'));
});

it('직접 경로의 깊이를 제한하고 간접 경로에서 참조선과 다른 가지를 제외한다', () => {
  const crossReference: DiagramEdge = {
    id: 'reference', sourceNodeId: 'node-plate', targetNodeId: 'node-iron-ore', edgeType: 'reference', routingSettings: {},
  };
  const graph = [...diagramEdges(sample), crossReference];
  expect(dependencyPath(graph, ['node-plate'], 2).nodeIds).toEqual(new Set(['node-plate', 'node-roll', 'node-iron']));
  const all = dependencyPath(graph, ['node-plate']);
  expect(all.nodeIds.has('node-iron-ore')).toBe(true);
  expect(all.nodeIds.has('node-scrap')).toBe(true);
  expect(all.nodeIds.has('node-rod')).toBe(false);
  expect(all.edgeIds.has('reference')).toBe(false);
});

it('포함 선택은 객체 전체를 요구하고 교차 선택은 경계 접촉을 포함한다', () => {
  const box = selectionBox({ x: 60, y: 50 }, { x: 20, y: 10 });
  const inside = { x: 25, y: 15, width: 10, height: 20 };
  const touching = { x: 60, y: 15, width: 10, height: 20 };
  expect(boxSelected(box, inside, false)).toBe(true);
  expect(boxSelected(box, touching, false)).toBe(false);
  expect(boxSelected(box, touching, true)).toBe(true);
  expect(segmentCrosses(box, { x: 0, y: 40 }, { x: 80, y: 40 })).toBe(true);
  expect(segmentCrosses(box, { x: 0, y: 40 }, { x: 30, y: 100 })).toBe(false);
});

it('잘라낸 노드를 붙여넣으면 같은 ID와 외부 제작 연결을 복원한다', () => {
  const project = sample;
  const selection = captureDiagram(project, new Set(['node-iron']), new Set(), 'cut');
  const removed = removeCapturedDiagram(project, selection);
  expect(removed.nodes.some(node => node.id === 'node-iron')).toBe(false);
  expect(removed.recipes).toEqual(project.recipes);
  const pasted = pasteDiagram(removed, selection, { x: 30, y: 40 }).project;
  expect(pasted.nodes.find(node => node.id === 'node-iron')?.position).toEqual({ x: 30, y: 40 });
  expect(pasted.edges).toHaveLength(project.edges.length);
  expect(pasted.edges).toEqual(expect.arrayContaining(project.edges));
  const pastedAfterUndo = pasteDiagram(project, selection).project;
  expect(pastedAfterUndo.nodes).toHaveLength(project.nodes.length + 1);
  expect(pastedAfterUndo.nodes.at(-1)?.id).not.toEqual('node-iron');
  expect(pastedAfterUndo.edges).toEqual(project.edges);
});

it('슬롯마다 정확히 일치하는 입력 조합의 결과물을 독립적으로 연결한다', () => {
  const source = 'node-roll';
  const output = { sourceNodeId: source, targetNodeId: 'node-rod', sourceSlot: 1 };
  const linked = connectNodes(sample, output);
  expect(linked.edges.at(-1)).toMatchObject({ ...output, edgeType: 'output' });
  expect(linked.edges).toContainEqual(expect.objectContaining({ sourceNodeId: source, targetNodeId: 'node-plate', sourceSlot: 0 }));
  expect(() => connectNodes(linked, { ...output, targetNodeId: 'node-copper', sourceSlot: 2 })).toThrow('만들 수 없는 결과물');
  expect(diagramEdges(deserialize(serialize(linked)))).toEqual(linked.edges);
  const withoutInput = disconnectEdges(linked, linked.edges.filter(edge => edge.targetNodeId === source));
  expect(withoutInput.edges.some(edge => edge.sourceNodeId === source)).toBe(false);
  expect(() => connectNodes(withoutInput, output)).toThrow('먼저 연결');
  expect(withoutInput.recipes).toBe(sample.recipes);
});

it('한 건물 출력 슬롯에서 서로 다른 결과물로 연결하고 각각 저장한다', () => {
  const source = 'node-roll';
  const first = sample.edges.find(edge => edge.sourceNodeId === source && edge.targetNodeId === 'node-plate')!;
  const second = { sourceNodeId: source, targetNodeId: 'node-rod', sourceSlot: first.sourceSlot };
  const linked = connectNodes(sample, second);
  const outputs = diagramEdges(deserialize(serialize(linked))).filter(edge => edge.sourceNodeId === source);
  expect(outputs).toHaveLength(2);
  expect(outputs).toEqual(expect.arrayContaining([first, expect.objectContaining(second)]));
  expect(connectNodes(linked, second)).toBe(linked);
  expect(() => connectNodes(linked, { ...second, targetNodeId: 'node-copper' })).toThrow('만들 수 없는 결과물');
  expect(disconnectEdges(linked, [first]).edges.filter(edge => edge.sourceNodeId === source)).toMatchObject([second]);
});

it('건물의 한 출력 슬롯을 같은 아이템을 가리키는 여러 노드에 연결한다', () => {
  const source = 'node-smelt-iron';
  const original = sample.edges.find(edge => edge.sourceNodeId === source && edge.targetNodeId === 'node-iron')!;
  const [placed, secondIron] = addNode(sample, { type: 'item', id: 'iron' }, { x: 560, y: 170 });
  const branch = { sourceNodeId: source, sourceSlot: original.sourceSlot, targetNodeId: secondIron.id };
  const linked = connectNodes(placed, branch);
  const outputs = linked.edges.filter(edge => edge.sourceNodeId === source);
  expect(outputs).toHaveLength(2);
  expect(outputs).toContainEqual(expect.objectContaining(branch));
  expect(connectNodes(linked, branch)).toBe(linked);
  expect(() => connectNodes(linked, { ...branch, targetNodeId: 'node-steel' })).toThrow('만들 수 없는 결과물');
  const [withExtraNode, thirdIron] = addNode(linked, { type: 'item', id: 'iron' }, { x: 570, y: 260 });
  const secondSlot = { ...branch, sourceSlot: 1, targetNodeId: thirdIron.id };
  const fullyLinked = connectNodes(withExtraNode, secondSlot);
  expect(fullyLinked.edges.at(-1)).toMatchObject(secondSlot);
  expect(linked.recipes).toBe(sample.recipes);
  expect(diagramEdges(deserialize(serialize(fullyLinked)))).toEqual(fullyLinked.edges);

  const remaining = disconnectEdges(linked, [original]);
  expect(remaining.edges.filter(edge => edge.sourceNodeId === source)).toEqual([outputs[1]]);
  const input = linked.edges.find(edge => edge.targetNodeId === source)!;
  expect(disconnectEdges(linked, [input]).edges.some(edge => edge.sourceNodeId === source)).toBe(false);
});

it('이전 제작법 노드를 슬롯이 있는 건물로 변환하고 새 연결을 다시 읽는다', () => {
  const handRecipe = { ...sample.recipes[0]!, id: 'handcraft', code: 'handcraft', buildingId: null };
  const converted = deserialize(JSON.stringify({ ...sample, schemaVersion: 1,
    recipes: [...sample.recipes, handRecipe],
    nodes: [...sample.nodes.filter(node => ['node-iron-ore', 'node-smelt-iron', 'node-iron'].includes(node.id)).map(node => node.id === 'node-smelt-iron'
      ? { ...node, entityType: 'recipe', referencedEntityId: 'smelt-iron' } : node),
    { id: 'node-hand', entityType: 'recipe', referencedEntityId: 'handcraft', position: { x: 1, y: 2 } }],
    edges: [{ id: 'old-in', edgeType: 'input', sourceNodeId: 'node-iron-ore', targetNodeId: 'node-smelt-iron', routingSettings: { style: 'curve' } }],
  }));
  expect(converted.nodes).toContainEqual(expect.objectContaining({ id: 'node-smelt-iron', entityType: 'building', referencedEntityId: 'smelter' }));
  expect(converted.edges).toMatchObject([
    { id: 'old-in', targetSlot: 0, routingSettings: { style: 'curve' } }, { sourceSlot: 0, targetNodeId: 'node-iron' },
  ]);
  expect(converted.nodes.some(node => node.entityType === 'recipe')).toBe(false);
  expect(converted.recipes).toContainEqual(handRecipe);
  expect(deserialize(serialize(converted))).toEqual(converted);
});
