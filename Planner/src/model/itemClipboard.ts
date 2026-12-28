import { newId, normalizeProject } from './editor';
import { nextCode, slotViolation } from './entityOptions';
import { affectedBuildingIds } from './buildingGraph';
import type { Item, Project, Quantity } from './schema';

export type ItemClipboard = { items: Item[]; source?: Project };

export function pasteItems(project: Project, { items: captured, source }: ItemClipboard): { project: Project; itemIds: string[] } {
  const existingIds = new Set(project.items.map(item => item.id));
  const names = new Set(project.items.map(item => item.name));
  const codes = new Set(project.items.map(item => item.code));
  const tiers = new Set(project.milestones.map(row => row.id));
  const restoredItems = new Map<string, Item>();
  const copies: Item[] = [];
  const itemIds = captured.map(item => {
    const unlockTierId = item.unlockTierId && tiers.has(item.unlockTierId) ? item.unlockTierId : null;
    if (source && !existingIds.has(item.id)) {
      const code = codes.has(item.code) ? nextCode('item', codes) : item.code;
      codes.add(code);
      restoredItems.set(item.id, { ...item, code, unlockTierId });
      return item.id;
    }
    const baseName = `${item.name} 복사본`;
    let name = baseName;
    for (let suffix = 2; names.has(name); suffix++) name = `${baseName} ${suffix}`;
    names.add(name);
    const id = newId();
    copies.push({ ...item, id, code: nextCode('item', codes), name, unlockTierId, defaultRecipeId: null });
    return id;
  });
  if (!source || !restoredItems.size) return { project: { ...project, items: [...project.items, ...copies] }, itemIds };

  // 잘라낸 아이템의 참조만 복원한다. 잘라내기 이후 편집한 다른 행과 수량도 유지한다.
  const restoreQuantity = (current: Quantity[], previous: Quantity[]) => {
    if (!previous.some(row => restoredItems.has(row.itemId))) return current;
    const liveIds = new Set(current.map(row => row.itemId));
    const restored = [...current];
    previous.forEach((row, index) => { if (restoredItems.has(row.itemId) && !liveIds.has(row.itemId)) restored.splice(index, 0, row); });
    return restored;
  };
  const previousRecipes = new Map(source.recipes.map(recipe => [recipe.id, recipe]));
  const previousResearch = new Map(source.research.map(row => [row.id, row]));
  const previousGoals = new Map(source.subGoals.map(row => [row.id, row]));
  const restoreRequirements = <T extends { id: string; requirements: Quantity[] }>(rows: T[], originals: T[]) => {
    const previous = new Map(originals.map(row => [row.id, row.requirements]));
    return rows.map(row => {
      const before = previous.get(row.id);
      const requirements = before ? restoreQuantity(row.requirements, before) : row.requirements;
      return requirements === row.requirements ? row : { ...row, requirements };
    });
  };
  const liveGroups = new Set(project.groups.map(group => group.id));
  const existingNodes = new Set(project.nodes.map(node => node.id));
  const restoredNodes = source.nodes.filter(node => node.entityType === 'item' && restoredItems.has(node.referencedEntityId) && !existingNodes.has(node.id))
    .map(node => node.displaySettings.groupId && !liveGroups.has(node.displaySettings.groupId) ? { ...node, displaySettings: {} } : node);
  const restoredIds = new Set(restoredNodes.map(node => node.id));
  const affected = affectedBuildingIds(source.edges, restoredIds);
  const liveNodes = new Set([...existingNodes, ...restoredIds]);
  const liveEdges = new Set(project.edges.map(edge => edge.id));
  const restoredEdges = source.edges.filter(edge => !liveEdges.has(edge.id) &&
    (restoredIds.has(edge.sourceNodeId) || restoredIds.has(edge.targetNodeId) || (edge.edgeType === 'output' && affected.has(edge.sourceNodeId))) &&
    liveNodes.has(edge.sourceNodeId) && liveNodes.has(edge.targetNodeId));
  const restoredAlternatives = source.settings.collapsedAlternativeItemIds.filter(id => restoredItems.has(id));
  const settings = restoredAlternatives.length
    ? { ...project.settings, collapsedAlternativeItemIds: [...new Set([...project.settings.collapsedAlternativeItemIds, ...restoredAlternatives])] }
    : project.settings;
  const items = [...project.items];
  source.items.forEach(({ id }, index) => {
    const item = restoredItems.get(id);
    if (item) items.splice(index, 0, item);
  });
  return { itemIds, project: normalizeProject({
    ...project, settings, items: [...items, ...copies], nodes: [...project.nodes, ...restoredNodes], edges: [...project.edges, ...restoredEdges],
    recipes: project.recipes.map(recipe => {
      const previous = previousRecipes.get(recipe.id);
      if (!previous) return recipe;
      const inputs = restoreQuantity(recipe.inputs, previous.inputs);
      const outputs = restoreQuantity(recipe.outputs, previous.outputs);
      if (inputs === recipe.inputs && outputs === recipe.outputs) return recipe;
      const updated = { ...recipe, inputs, outputs };
      if (recipe.buildingId) {
        const violation = slotViolation(updated, project.buildings.find(building => building.id === recipe.buildingId));
        if (violation) throw new Error(violation);
      }
      return updated;
    }),
    buildings: restoreRequirements(project.buildings, source.buildings),
    milestones: restoreRequirements(project.milestones, source.milestones),
    subGoals: project.subGoals.map(row => {
      const before = previousGoals.get(row.id);
      if (!before) return row;
      return { ...row, levels: row.levels.map(level => {
        const previous = before.levels[level.level];
        return previous ? { ...level, requirements: restoreQuantity(level.requirements, previous.requirements) } : level;
      }) };
    }),
    research: project.research.map(row => {
      const before = previousResearch.get(row.id);
      if (!before) return row;
      return { ...row, levels: row.levels.map(level => {
        const previous = before.levels[level.level];
        return previous ? { ...level, requirements: restoreQuantity(level.requirements, previous.requirements) } : level;
      }) };
    }),
  }) };
}
