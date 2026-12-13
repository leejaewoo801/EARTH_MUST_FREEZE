import { slotViolation } from './entityOptions';
import type { Building, DiagramEdge, DiagramNode, Project, Recipe } from './schema';

export type SlotConnection = Pick<DiagramEdge, 'sourceNodeId' | 'targetNodeId' | 'sourceSlot' | 'targetSlot'>;
type Port = { direction: 'input' | 'output'; buildingId: string; itemId: string; slot: number | undefined };
export type BuildingPorts = {
  building: Building;
  inputs: Map<number, string>;
  outputTargets: Map<number, Set<string>>;
  recipes: Recipe[];
  allowedOutputs: Set<string>;
};

function portFor(nodes: ReadonlyMap<string, DiagramNode>, items: ReadonlySet<string>, edge: SlotConnection): Port | undefined {
  const source = nodes.get(edge.sourceNodeId);
  const target = nodes.get(edge.targetNodeId);
  if (source?.entityType === 'item' && target?.entityType === 'building' && items.has(source.referencedEntityId)) {
    return { direction: 'input', buildingId: target.id, itemId: source.referencedEntityId, slot: edge.targetSlot };
  }
  if (source?.entityType === 'building' && target?.entityType === 'item' && items.has(target.referencedEntityId)) {
    return { direction: 'output', buildingId: source.id, itemId: target.referencedEntityId, slot: edge.sourceSlot };
  }
}

function matchRecipes(recipes: Recipe[], inputs: Map<number, string>) {
  const connected = new Set(inputs.values());
  return recipes.filter(recipe => {
    const required = new Set(recipe.inputs.map(row => row.itemId));
    return required.size === connected.size && [...required].every(id => connected.has(id));
  });
}

export function inspectBuildingGraph(project: Project) {
  const nodes = new Map(project.nodes.map(node => [node.id, node]));
  const items = new Set(project.items.map(item => item.id));
  const buildings = new Map(project.buildings.map(building => [building.id, building]));
  const recipesByBuilding = new Map<string, Recipe[]>();
  for (const recipe of project.recipes) {
    const building = recipe.buildingId && buildings.get(recipe.buildingId);
    if (!building || slotViolation(recipe, building)) continue;
    const recipes = recipesByBuilding.get(building.id) ?? [];
    recipes.push(recipe);
    recipesByBuilding.set(building.id, recipes);
  }
  const ports = new Map<string, BuildingPorts>();
  for (const node of project.nodes) {
    const building = node.entityType === 'building' && buildings.get(node.referencedEntityId);
    if (building) ports.set(node.id, { building, inputs: new Map(), outputTargets: new Map(), recipes: [], allowedOutputs: new Set() });
  }
  const accepted = new Set<DiagramEdge>();
  const edgePorts: { edge: DiagramEdge; port: Port }[] = [];
  for (const edge of project.edges) {
    if (edge.edgeType === 'reference') {
      if (nodes.has(edge.sourceNodeId) && nodes.has(edge.targetNodeId)) accepted.add(edge);
      continue;
    }
    const port = portFor(nodes, items, edge);
    if (port?.direction === edge.edgeType) edgePorts.push({ edge, port });
  }
  for (const { edge, port } of edgePorts) {
    if (port.direction !== 'input') continue;
    const state = ports.get(port.buildingId);
    const slot = port.slot;
    if (!state || slot === undefined || !Number.isInteger(slot) || slot < 0 || slot >= state.building.inputSlots || state.inputs.has(slot) || [...state.inputs.values()].includes(port.itemId)) continue;
    state.inputs.set(slot, port.itemId);
    accepted.add(edge);
  }
  for (const state of ports.values()) {
    if (state.building.inputSlots > 0 && !state.inputs.size) continue;
    state.recipes = matchRecipes(recipesByBuilding.get(state.building.id) ?? [], state.inputs);
    for (const recipe of state.recipes) for (const output of recipe.outputs) {
      if (items.has(output.itemId)) state.allowedOutputs.add(output.itemId);
    }
  }
  for (const { edge, port } of edgePorts) {
    if (port.direction !== 'output') continue;
    const state = ports.get(port.buildingId);
    const slot = port.slot;
    if (!state || slot === undefined || !Number.isInteger(slot) || slot < 0 || slot >= state.building.outputSlots || !state.allowedOutputs.has(port.itemId)) continue;
    const targets = state.outputTargets.get(slot) ?? new Set<string>();
    if (targets.has(edge.targetNodeId)) continue;
    targets.add(edge.targetNodeId);
    state.outputTargets.set(slot, targets);
    accepted.add(edge);
  }
  return { nodes, items, ports, edges: accepted.size === project.edges.length ? project.edges : project.edges.filter(edge => accepted.has(edge)) };
}

export function connectionError(graph: ReturnType<typeof inspectBuildingGraph>, edge: SlotConnection): string | undefined {
  const port = portFor(graph.nodes, graph.items, edge);
  if (!port) return '아이템과 건물 사이에만 연결할 수 있습니다.';
  const state = graph.ports.get(port.buildingId);
  if (!state) return '연결할 건물을 찾을 수 없습니다.';
  const output = port.direction === 'output';
  const count = output ? state.building.outputSlots : state.building.inputSlots;
  const label = output ? '출력' : '입력';
  if (port.slot === undefined || !Number.isInteger(port.slot) || port.slot < 0 || port.slot >= count) return `건물의 ${label} 슬롯을 선택하세요.`;
  if (!output) {
    if (state.inputs.has(port.slot)) return '이미 사용 중인 입력 슬롯입니다.';
    if ([...state.inputs.values()].includes(port.itemId)) return '같은 아이템을 입력 슬롯에 한 번만 연결할 수 있습니다.';
    return;
  }
  if (state.building.inputSlots > 0 && !state.inputs.size) return '건물 입력 슬롯에 아이템을 먼저 연결하세요.';
  if (!state.allowedOutputs.has(port.itemId)) return state.building.inputSlots === 0
    ? '입력 재료가 없는 제작법의 결과물만 연결할 수 있습니다.'
    : '연결된 입력 조합으로 만들 수 없는 결과물입니다.';
  if (state.outputTargets.get(port.slot)?.has(edge.targetNodeId)) return '이미 연결된 아이템 노드입니다.';
}

export function affectedBuildingIds(edges: readonly DiagramEdge[], removedNodeIds: ReadonlySet<string>) {
  return new Set(edges.filter(edge => edge.edgeType === 'input' && removedNodeIds.has(edge.sourceNodeId)).map(edge => edge.targetNodeId));
}
