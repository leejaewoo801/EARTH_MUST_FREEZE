import { inspectBuildingGraph } from './buildingGraph';
import type { DiagramEdge, DiagramNode, Project } from './schema';

export function migrateRecipeNodes(project: Project): Project {
  const buildings = new Map(project.buildings.map(building => [building.id, building]));
  const recipes = new Map(project.recipes.map(recipe => [recipe.id, recipe]));
  const oldNodes = new Map(project.nodes.map(node => [node.id, node]));
  const changed = new Set(project.nodes.filter(node => node.entityType === 'recipe').map(node => node.id));
  if (!changed.size) return project;

  const itemNodes = new Map<string, DiagramNode[]>();
  for (const node of project.nodes) if (node.entityType === 'item') {
    const placements = itemNodes.get(node.referencedEntityId) ?? [];
    placements.push(node);
    itemNodes.set(node.referencedEntityId, placements);
  }
  const edges = project.edges.filter(edge => edge.edgeType === 'reference' || (!changed.has(edge.sourceNodeId) && !changed.has(edge.targetNodeId)));
  const usedIds = new Set(project.edges.map(edge => edge.id));
  const explicitByNode = new Map<string, DiagramEdge[]>();
  for (const edge of project.edges) {
    if (edge.edgeType === 'reference') continue;
    const id = edge.edgeType === 'input' ? edge.targetNodeId : edge.sourceNodeId;
    if (!changed.has(id)) continue;
    const incident = explicitByNode.get(id) ?? [];
    incident.push(edge);
    explicitByNode.set(id, incident);
  }
  const nodes = project.nodes.flatMap((node): DiagramNode[] => {
    if (node.entityType !== 'recipe') return [node];
    const recipe = recipes.get(node.referencedEntityId);
    const building = recipe?.buildingId && buildings.get(recipe.buildingId);
    if (!recipe || !building) return [];

    for (const [field, count] of [['inputs', building.inputSlots], ['outputs', building.outputSlots]] as const) {
      const input = field === 'inputs';
      const direction = input ? 'input' : 'output';
      const itemIds = [...new Set(recipe[field].map(row => row.itemId))].slice(0, count);
      for (const [slot, itemId] of itemIds.entries()) {
        const explicit = explicitByNode.get(node.id)?.find(edge => {
          const other = oldNodes.get(input ? edge.sourceNodeId : edge.targetNodeId);
          return edge.edgeType === direction && other?.entityType === 'item' && other.referencedEntityId === itemId;
        });
        const nearest = explicit ? oldNodes.get(input ? explicit.sourceNodeId : explicit.targetNodeId) :
          itemNodes.get(itemId)?.reduce((best, next) => {
            const distance = (item: DiagramNode) => Math.hypot(item.position.x - node.position.x, item.position.y - node.position.y);
            return distance(next) < distance(best) ? next : best;
          });
        if (!nearest) continue;
        const key = `migrated:${JSON.stringify([node.id, direction, slot])}`;
        let id = key;
        for (let suffix = 1; usedIds.has(id); suffix++) id = `${key}:${suffix}`;
        usedIds.add(id);
        edges.push({
          id: explicit?.id ?? id, sourceNodeId: input ? nearest.id : node.id, targetNodeId: input ? node.id : nearest.id,
          ...(input ? { targetSlot: slot } : { sourceSlot: slot }), edgeType: direction, routingSettings: explicit?.routingSettings ?? {},
        });
      }
    }
    return [{ ...node, entityType: 'building', referencedEntityId: building.id }];
  });
  const migrated = { ...project, nodes, edges };
  return { ...migrated, edges: inspectBuildingGraph(migrated).edges };
}
