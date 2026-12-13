import { findEntity, newId, normalizeProject, removeNodes } from './editor';
import { snapNodePosition } from './diagramGrid';
import { affectedBuildingIds } from './buildingGraph';
import type { DiagramEdge, DiagramNode, Project } from './schema';

export type DiagramClipboard = {
  action: 'copy' | 'cut';
  nodes: DiagramNode[];
  edges: DiagramEdge[];
  groups: Project['groups'];
};

export function captureDiagram(project: Project, nodeIds: ReadonlySet<string>, groupIds: ReadonlySet<string>, action: DiagramClipboard['action']): DiagramClipboard {
  const nodes = project.nodes.filter(node => nodeIds.has(node.id) || (node.displaySettings.groupId != null && groupIds.has(node.displaySettings.groupId)));
  const ids = new Set(nodes.map(node => node.id));
  const affected = action === 'cut' ? affectedBuildingIds(project.edges, ids) : new Set<string>();
  const edges = project.edges.filter(edge => action === 'cut'
    ? ids.has(edge.sourceNodeId) || ids.has(edge.targetNodeId) || (edge.edgeType === 'output' && affected.has(edge.sourceNodeId))
    : ids.has(edge.sourceNodeId) && ids.has(edge.targetNodeId));
  return { nodes, edges, groups: project.groups.filter(group => groupIds.has(group.id)), action };
}

export function removeCapturedDiagram(project: Project, copied: DiagramClipboard): Project {
  const nodes = new Set(copied.nodes.map(node => node.id));
  const groups = new Set(copied.groups.map(group => group.id));
  const result = removeNodes(project, nodes);
  return groups.size ? { ...result, groups: result.groups.filter(group => !groups.has(group.id)) } : result;
}

export function pasteDiagram(project: Project, copied: DiagramClipboard, at?: DiagramNode['position'], snap = false) {
  const available = copied.nodes.filter(node => findEntity(project, node.entityType, node.referencedEntityId));
  if (!available.length) return { project, nodes: [], groups: [] };
  const existingNodeIds = new Set(project.nodes.map(node => node.id));
  const existingGroupIds = new Set(project.groups.map(group => group.id));
  // 잘라내기를 실행 취소한 뒤에는 이미 복구된 ID와 연결선을 덮어쓰지 않는다.
  const move = copied.action === 'cut' && !available.some(node => existingNodeIds.has(node.id)) &&
    !copied.groups.some(group => existingGroupIds.has(group.id));
  const groups = copied.groups.filter(group => available.some(node => node.displaySettings.groupId === group.id));
  const groupIds = new Map(groups.map(group => [group.id, move ? group.id : newId()]));
  const pastedGroups = groups.map(group => ({ ...group, id: groupIds.get(group.id)! }));
  const x = at ? at.x - Math.min(...available.map(node => node.position.x)) : 25;
  const y = at ? at.y - Math.min(...available.map(node => node.position.y)) : 25;
  const ids = new Map(available.map(node => [node.id, move ? node.id : newId()]));
  const nodes = available.map(node => {
    const originalGroup = node.displaySettings.groupId;
    const groupId = originalGroup && (groupIds.get(originalGroup) ?? (move && existingGroupIds.has(originalGroup) ? originalGroup : undefined));
    const displaySettings = { ...node.displaySettings };
    if (groupId) displaySettings.groupId = groupId;
    else delete displaySettings.groupId;
    const position = { x: node.position.x + x, y: node.position.y + y };
    return { ...node, id: ids.get(node.id)!, position: snap ? snapNodePosition(position) : position, displaySettings };
  });
  const existingEdgeIds = new Set(project.edges.map(edge => edge.id));
  const edges = copied.edges.flatMap(edge => {
    const sourceNodeId = ids.get(edge.sourceNodeId) ?? (move && existingNodeIds.has(edge.sourceNodeId) ? edge.sourceNodeId : undefined);
    const targetNodeId = ids.get(edge.targetNodeId) ?? (move && existingNodeIds.has(edge.targetNodeId) ? edge.targetNodeId : undefined);
    if (!sourceNodeId || !targetNodeId) return [];
    if (move && existingEdgeIds.has(edge.id)) return [];
    return [{ ...edge, id: move ? edge.id : newId(), sourceNodeId, targetNodeId }];
  });
  return {
    nodes, groups: pastedGroups,
    project: normalizeProject({ ...project, nodes: [...project.nodes, ...nodes], groups: [...project.groups, ...pastedGroups], edges: [...project.edges, ...edges] }),
  };
}
