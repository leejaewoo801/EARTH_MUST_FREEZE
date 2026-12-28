import { validateChapter } from './mainGoals';
import { create } from 'zustand';
import { defaultCategory, emptyProject } from './schema';
import type { DiagramEdge, DiagramNode, Entities, EntityType, Item, Project, Quantity, Ref } from './schema';
import { checkMilestoneEdit, checkTierHierarchy } from './milestones';
import { baseLevel, validateResearch } from './research';
import { clearGoalFacilities, facilityCategory, goalIssues, initialGoalLevel } from './subGoals';
import { buildingSizeSchema, invalidBuildingSize, invalidSlotCount, nextCode, offsetCodeNumber, slotCountSchema, slotViolations } from './entityOptions';
import { defaultCodeTemplates } from './preferences';
import type { CodeTemplates } from './preferences';
import { connectionError, inspectBuildingGraph } from './buildingGraph';
import type { SlotConnection } from './buildingGraph';

export const newId = () => crypto.randomUUID();
export const collectionKeys = { item: 'items', recipe: 'recipes', building: 'buildings', milestone: 'milestones', research: 'research', mainGoal: 'mainGoals', subGoal: 'subGoals' } as const;

export function entities<K extends EntityType>(project: Project, type: K): readonly Entities[K][] {
  const collections: { [T in EntityType]: Entities[T][] } = {
    item: project.items, recipe: project.recipes, building: project.buildings, milestone: project.milestones, research: project.research, mainGoal: project.mainGoals, subGoal: project.subGoals,
  };
  return collections[type];
}

export function findEntity<K extends EntityType>(project: Project, type: K, id: string): Entities[K] | undefined {
  return entities(project, type).find(entity => entity.id === id);
}

export function newRecipeName(project: Project, name: string, outputs: readonly Quantity[]): string {
  const output = outputs[0];
  const resolved = name.trim() || (output && findEntity(project, 'item', output.itemId)?.name);
  if (!resolved) throw new Error('제작법 이름을 입력하거나 출력 결과물을 추가하세요.');
  return resolved;
}

export function validateRequirements(project: Project, requirements: Quantity[]) {
  const items = new Set(project.items.map(item => item.id));
  const seen = new Set<string>();
  for (const { itemId, amount } of requirements) {
    if (seen.has(itemId)) throw new Error('같은 아이템은 한 번만 지정하세요.');
    seen.add(itemId);
    if (!items.has(itemId)) throw new Error('누락된 아이템을 교체하거나 삭제하세요.');
    if (!Number.isFinite(amount) || amount <= 0) throw new Error('필요 수량은 0보다 큰 수로 입력하세요.');
  }
}

export function saveEntity<K extends EntityType>(project: Project, type: K, entity: Entities[K]): Project {
  if ('objectives' in entity) entity = { ...entity, ...validateChapter(project, entity) };
  if ('researchBuildingId' in entity) validateResearch(project, entity);
  if ('rewardId' in entity) {
    if (!entity.name.trim()) throw new Error('서브 목표 이름을 입력하세요.');
    const error = goalIssues(project, entity)[0];
    if (error) throw new Error(error);
  }
  if ('requirements' in entity) validateRequirements(project, entity.requirements);
  if (type === 'milestone' && 'prerequisites' in entity) {
    const milestone: Entities['milestone'] = entity;
    checkMilestoneEdit(project.milestones, milestone);
    const milestones = project.milestones.map(row => {
      if (row.id === milestone.id) return milestone;
      return row.parentId === milestone.id ? { ...row, tier: milestone.tier } : row;
    });
    if (!milestones.some(row => row.id === milestone.id)) milestones.push(milestone);
    checkTierHierarchy(milestones);
    return { ...project, milestones };
  }
  const key = collectionKeys[type];
  const current = entities(project, type);
  if ('code' in entity) {
    const code = entity.code.trim();
    if (!code) throw new Error('아이디를 입력하세요.');
    if (current.some(row => row.id !== entity.id && 'code' in row && row.code === code)) throw new Error(`이미 사용 중인 아이디입니다 (${code}).`);
    entity = { ...entity, code };
  }
  if ('buildingId' in entity && entity.buildingId) {
    const building = findEntity(project, 'building', entity.buildingId);
    const violations = slotViolations(entity, building);
    if (violations.length) {
      const previous = findEntity(project, 'recipe', entity.id);
      const earlier = previous?.buildingId === entity.buildingId ? slotViolations(previous, building) : [];
      // 기존 파일의 초과분은 다른 슬롯의 위반을 늘리지 않으면서 단계적으로 줄일 수 있다.
      const worsened = violations.find(next => next.excess > (earlier.find(old => old.field === next.field)?.excess ?? 0));
      const improved = earlier.some(old => old.excess > (violations.find(next => next.field === old.field)?.excess ?? 0));
      if (worsened || !improved) throw new Error((worsened ?? violations[0]!).message);
    }
  }
  if ('inputSlots' in entity) {
    if (!buildingSizeSchema.safeParse(entity.sizeX).success || !buildingSizeSchema.safeParse(entity.sizeZ).success) {
      throw new Error(invalidBuildingSize);
    }
    if (!slotCountSchema.safeParse(entity.inputSlots).success || !slotCountSchema.safeParse(entity.outputSlots).success) {
      throw new Error(invalidSlotCount);
    }
    const previous = findEntity(project, 'building', entity.id);
    if (!previous || entity.inputSlots < previous.inputSlots || entity.outputSlots < previous.outputSlots) {
      for (const recipe of project.recipes.filter(recipe => recipe.buildingId === entity.id)) {
        const violation = slotViolations(recipe, entity).find(({ field }) => !previous || entity[field] < previous[field]);
        if (violation) throw new Error(violation.message);
      }
    }
  }
  const next = current.some(row => row.id === entity.id)
    ? current.map(row => row.id === entity.id ? entity : row)
    : [...current, entity];
  const updated = { ...project, [key]: next };
  if (type === 'research' || type === 'mainGoal' || type === 'subGoal') return updated;
  if ('inputSlots' in entity && entity.category !== facilityCategory) {
    return normalizeProject(clearGoalFacilities(updated, new Set([entity.id])));
  }
  return normalizeProject(updated);
}

export function shiftEntityCodes(project: Project, type: keyof CodeTemplates, selected: ReadonlySet<string>,
  delta: -1 | 1, template = defaultCodeTemplates[type]): Project {
  const rows = entities(project, type);
  if (!rows.some(row => selected.has(row.id))) return project;
  // 이동에 참여하는 행의 이전 아이디는 비워지고, 이동 결과끼리도 중복될 수 없다.
  const taken = new Set(rows.filter(row => !selected.has(row.id)).map(row => row.code));
  const updated = rows.map(row => {
    if (!selected.has(row.id)) return row;
    const code = offsetCodeNumber(row.code, delta, template);
    if (taken.has(code)) throw new Error(`이미 사용 중인 아이디입니다 (${code}). 아이디 이동을 취소했습니다.`);
    taken.add(code);
    return { ...row, code };
  });
  return { ...project, [collectionKeys[type]]: updated };
}

export function makeEntity<K extends EntityType>(project: Project, type: K, name: string, templates?: CodeTemplates): Entities[K];
export function makeEntity(project: Project, type: EntityType, name: string, templates?: CodeTemplates): Entities[EntityType] {
  const base = { id: newId(), name, description: '' };
  if (type === 'milestone') return { ...base, tier: 1, requirements: [], prerequisites: [] };
  const code = nextCode(type, new Set(entities(project, type).map(row => row.code)), templates?.[type]);
  if (type === 'mainGoal') return { ...base, code, chapterNumber: project.mainGoals.reduce((n, row) => Math.max(n, row.chapterNumber), 0) + 1,
    tutorial: false, objectives: [] };
  if (type === 'subGoal') return { ...base, code, facilityId: null, rewardId: project.catalog.subGoalRewards[0]!.id, levels: [initialGoalLevel()] };
  const coded = { ...base, code, category: defaultCategory(project, type), unlockTierId: null };
  switch (type) {
    case 'item': return { ...coded, tags: [], raw: true, defaultRecipeId: null };
    case 'recipe': return { ...coded, inputs: [], outputs: [], productionTime: 1, buildingId: null, isDefault: false };
    case 'building': return { ...coded, supportedRecipeIds: [], sizeX: 1, sizeZ: 1, inputSlots: 0, outputSlots: 0, requirements: [] };
    case 'research': return { ...base, code, category: coded.category, researchBuildingId: null, targetBuildingIds: [], levels: [baseLevel()] };
  }
}

export function addEntity(project: Project, type: EntityType, name: string): [Project, Ref] {
  const entity = makeEntity(project, type, name);
  return [saveEntity(project, type, entity), { type, id: entity.id }];
}

export function addNode(project: Project, ref: Ref, position: DiagramNode['position']): [Project, DiagramNode] {
  if (ref.type === 'recipe') throw new Error('제작법을 사용하려면 해당 건물 노드를 배치하세요.');
  if (ref.type === 'mainGoal') throw new Error('메인 목표는 데이터 시트에서 편집하세요.');
  if (ref.type === 'subGoal') throw new Error('서브 목표는 데이터 시트에서 편집하세요.');
  if (ref.type === 'research') throw new Error('연구는 데이터 시트에서 편집하세요.');
  const node: DiagramNode = { id: newId(), referencedEntityId: ref.id, entityType: ref.type, position, displaySettings: {} };
  return [{ ...project, nodes: [...project.nodes, node] }, node];
}

export function editNode(project: Project, id: string, changes: { position?: Partial<DiagramNode['position']>; groupId?: string | null }): Project {
  const node = project.nodes.find(node => node.id === id);
  if (!node) return project;
  const position = { ...node.position, ...changes.position };
  if (!Number.isFinite(position.x) || !Number.isFinite(position.y)) throw new Error('노드 좌표에는 유한한 수를 입력하세요.');
  const groupId = changes.groupId === undefined ? node.displaySettings.groupId : changes.groupId ?? undefined;
  if (changes.groupId && !project.groups.some(group => group.id === groupId)) throw new Error('선택한 그룹을 찾을 수 없습니다.');
  if (node.position.x === position.x && node.position.y === position.y && node.displaySettings.groupId === groupId) return project;
  const displaySettings = { ...node.displaySettings };
  if (groupId) displaySettings.groupId = groupId;
  else delete displaySettings.groupId;
  return { ...project, nodes: project.nodes.map(row => row.id === id ? { ...row, position, displaySettings } : row) };
}

export function renameNodeItem(project: Project, nodeId: string, name: string): Project {
  const node = project.nodes.find(row => row.id === nodeId && row.entityType === 'item');
  const item = node && findEntity(project, 'item', node.referencedEntityId);
  if (!item) return project;
  const trimmed = name.trim();
  if (!trimmed) throw new Error('이름을 입력하세요.');
  return item.name === trimmed ? project : saveEntity(project, 'item', { ...item, name: trimmed });
}

export function removeNodes(project: Project, ids: ReadonlySet<string>): Project {
  const next = {
    ...project,
    nodes: project.nodes.filter(node => !ids.has(node.id)),
    edges: project.edges.filter(edge => !ids.has(edge.sourceNodeId) && !ids.has(edge.targetNodeId)),
  };
  return { ...next, edges: diagramEdges(next) };
}

export function removeEntities(project: Project, type: EntityType, ids: ReadonlySet<string>): Project {
  if (type === 'milestone') {
    const children = project.milestones.filter(row => row.parentId && ids.has(row.parentId));
    ids = new Set([...ids, ...children.map(row => row.id)]);
  }
  const keep = <T extends { id: string }>(row: T) => !ids.has(row.id);
  if (type === 'research') return { ...project, research: project.research.filter(keep) };
  if (type === 'mainGoal') return { ...project, mainGoals: project.mainGoals.filter(keep) };
  if (type === 'subGoal') return { ...project, subGoals: project.subGoals.filter(keep) };
  const keepQuantity = (quantity: Quantity) => !ids.has(quantity.itemId);
  const clear = (ref: string | null) => ref && ids.has(ref) ? null : ref;
  const removed = removeNodes(project, new Set(project.nodes.filter(node => node.entityType === type && ids.has(node.referencedEntityId)).map(node => node.id)));
  return normalizeProject({
    ...removed,
    settings: type === 'item' ? {
      ...project.settings, collapsedAlternativeItemIds: project.settings.collapsedAlternativeItemIds.filter(id => !ids.has(id)),
    } : project.settings,
    items: type === 'item' ? project.items.filter(keep) : project.items.map(item => ({
      ...item,
      unlockTierId: type === 'milestone' ? clear(item.unlockTierId) : item.unlockTierId,
      defaultRecipeId: type === 'recipe' ? clear(item.defaultRecipeId) : item.defaultRecipeId,
    })),
    recipes: type === 'recipe' ? project.recipes.filter(keep) : project.recipes.map(recipe => ({
      ...recipe,
      inputs: type === 'item' ? recipe.inputs.filter(keepQuantity) : recipe.inputs,
      outputs: type === 'item' ? recipe.outputs.filter(keepQuantity) : recipe.outputs,
      buildingId: type === 'building' ? clear(recipe.buildingId) : recipe.buildingId,
      unlockTierId: type === 'milestone' ? clear(recipe.unlockTierId) : recipe.unlockTierId,
    })),
    buildings: type === 'building' ? project.buildings.filter(keep) : project.buildings.map(building => ({
      ...building, unlockTierId: type === 'milestone' ? clear(building.unlockTierId) : building.unlockTierId,
      requirements: type === 'item' ? building.requirements.filter(keepQuantity) : building.requirements,
    })),
    subGoals: project.subGoals.map(row => ({
      ...row, facilityId: type === 'building' ? clear(row.facilityId) : row.facilityId,
      levels: row.levels.map(level => ({
        ...level, unlockTierId: type === 'milestone' ? clear(level.unlockTierId) : level.unlockTierId,
        requirements: type === 'item' ? level.requirements.filter(keepQuantity) : level.requirements,
      })),
    })),
    research: project.research.map(row => ({
      ...row, researchBuildingId: type === 'building' ? clear(row.researchBuildingId) : row.researchBuildingId,
      targetBuildingIds: type === 'building' ? row.targetBuildingIds.filter(id => !ids.has(id)) : row.targetBuildingIds,
      levels: row.levels.map(level => ({
        ...level, unlockTierId: type === 'milestone' ? clear(level.unlockTierId) : level.unlockTierId,
        requirements: type === 'item' ? level.requirements.filter(keepQuantity) : level.requirements,
      })),
    })),
    milestones: (type === 'milestone' ? project.milestones.filter(keep) : project.milestones).map(milestone => ({
      ...milestone,
      requirements: type === 'item' ? milestone.requirements.filter(keepQuantity) : milestone.requirements,
      prerequisites: type === 'milestone' ? milestone.prerequisites.filter(id => !ids.has(id)) : milestone.prerequisites,
    })),
  });
}

export function normalizeProject(project: Project): Project {
  const recipes = new Map(project.recipes.map(recipe => [recipe.id, recipe]));
  const excluded = new Set(project.catalog.excludedDefaultRecipeIds.filter(id => recipes.has(id)));
  const supported = new Map<string, string[]>();
  for (const recipe of project.recipes) {
    if (!recipe.buildingId) continue;
    const ids = supported.get(recipe.buildingId) ?? [];
    ids.push(recipe.id);
    supported.set(recipe.buildingId, ids);
  }
  return {
    ...project,
    buildings: project.buildings.map(building => ({ ...building, supportedRecipeIds: supported.get(building.id) ?? [] })),
    catalog: { ...project.catalog, excludedDefaultRecipeIds: [...excluded] },
    items: project.items.map(item => item.defaultRecipeId && (excluded.has(item.defaultRecipeId) || !recipes.get(item.defaultRecipeId)?.outputs.some(output => output.itemId === item.id))
      ? { ...item, defaultRecipeId: null } : item),
    edges: diagramEdges(project),
  };
}

export function connectNodes(project: Project, connection: SlotConnection): Project {
  const graph = inspectBuildingGraph(project);
  if (graph.edges.some(edge => edge.edgeType !== 'reference' && edge.sourceNodeId === connection.sourceNodeId &&
    edge.targetNodeId === connection.targetNodeId && edge.sourceSlot === connection.sourceSlot && edge.targetSlot === connection.targetSlot)) return project;
  const error = connectionError(graph, connection);
  if (error) throw new Error(error);
  const edgeType = graph.nodes.get(connection.sourceNodeId)?.entityType === 'building' ? 'output' : 'input';
  const edge: DiagramEdge = { ...connection, id: newId(), edgeType, routingSettings: {} };
  const next = { ...project, edges: [...graph.edges, edge] };
  return { ...next, edges: diagramEdges(next) };
}

export function addConnectedNode(project: Project, ref: Ref, position: DiagramNode['position'], sourceNodeId: string, sourceSlot?: number): [Project, DiagramNode] {
  const [next, node] = addNode(project, ref, position);
  const connection = ref.type === 'building' ? { sourceNodeId, targetNodeId: node.id, targetSlot: 0 }
    : { sourceNodeId, targetNodeId: node.id, sourceSlot };
  return [connectNodes(next, connection), node];
}

export function disconnectEdges(project: Project, edges: DiagramEdge[]): Project {
  const ids = new Set(edges.map(edge => edge.id));
  const next = { ...project, edges: project.edges.filter(edge => !ids.has(edge.id)) };
  return { ...next, edges: diagramEdges(next) };
}

export function editEdgeRouting(project: Project, id: string, { style }: DiagramEdge['routingSettings']): Project {
  const edge = project.edges.find(row => row.id === id);
  if (!edge || style === edge.routingSettings.style) return project;
  const routingSettings = style ? { style } : {};
  return { ...project, edges: project.edges.map(row => row.id === id ? { ...row, routingSettings } : row) };
}

export function diagramEdges(project: Project): DiagramEdge[] {
  return inspectBuildingGraph(project).edges;
}

export function relinkNode(project: Project, nodeId: string, itemId: string): Project {
  const node = project.nodes.find(row => row.id === nodeId && row.entityType === 'item');
  if (!node || node.referencedEntityId === itemId) return project;
  return normalizeProject({
    ...project,
    nodes: project.nodes.map(node => node.id === nodeId && node.entityType === 'item' ? { ...node, referencedEntityId: itemId } : node),
    edges: project.edges.filter(edge => edge.sourceNodeId !== nodeId && edge.targetNodeId !== nodeId),
  });
}

export function defaultRecipe(item: Item, candidates: Entities['recipe'][]): Entities['recipe'] | undefined {
  return candidates.find(recipe => recipe.id === item.defaultRecipeId) ?? candidates.find(recipe => recipe.isDefault) ?? candidates[0];
}

interface EditorState {
  project: Project;
  past: Project[];
  future: Project[];
  saved: Project;
  update: (change: (project: Project) => Project) => void;
  replace: (project: Project, dirty?: boolean) => void;
  markSaved: (project: Project) => void;
  undo: () => void;
  redo: () => void;
}

export function createEditor(initial = emptyProject()) {
  return create<EditorState>()(set => ({
    project: initial, saved: initial, past: [], future: [],
    update: change => set(state => {
      const project = change(state.project);
      return project === state.project ? state : { project, past: [...state.past.slice(-79), state.project], future: [] };
    }),
    replace: (project, dirty = false) => set({ project, saved: dirty ? emptyProject() : project, past: [], future: [] }),
    markSaved: saved => set({ saved }),
    undo: () => set(state => {
      const previous = state.past.at(-1);
      return previous ? { project: previous, past: state.past.slice(0, -1), future: [state.project, ...state.future] } : state;
    }),
    redo: () => set(state => {
      const next = state.future[0];
      return next ? { project: next, past: [...state.past, state.project], future: state.future.slice(1) } : state;
    }),
  }));
}
