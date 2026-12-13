import { graphlib, layout } from '@dagrejs/dagre';
import { inspectBuildingGraph } from './buildingGraph';
import type { BuildingPorts } from './buildingGraph';
import { snapNodePosition } from './diagramGrid';
import { SLOT_PAGE_SIZE, slotPageCount } from './diagramSlots';
import type { DiagramEdge, DiagramNode, Project } from './schema';

export const NODE_WIDTH = 177;
export const NODE_HEIGHT = 65;

export function nodeSize(vertical: boolean, ports?: BuildingPorts) {
  if (!ports) return { width: NODE_WIDTH, height: NODE_HEIGHT };
  const { building, inputs, outputTargets } = ports;
  const visible = Math.max(Math.min(building.inputSlots, SLOT_PAGE_SIZE + inputs.size),
    Math.min(building.outputSlots, SLOT_PAGE_SIZE + outputTargets.size));
  const span = visible <= 3 ? 0 : (visible + 1) * 18;
  return {
    width: vertical ? Math.max(NODE_WIDTH, span) : NODE_WIDTH,
    height: (vertical ? NODE_HEIGHT : Math.max(NODE_HEIGHT, span)) + (slotPageCount(building) > 1 ? 26 : 0),
  };
}

export function arrange(project: Project, edges: DiagramEdge[], direction: 'LR' | 'TB', spacing: number, selection?: ReadonlySet<string>, snap = false) {
  const nodes = project.nodes.filter(node => !selection || selection.has(node.id));
  if (!nodes.length) return project;
  const graph = new graphlib.Graph({ directed: true });
  graph.setDefaultEdgeLabel(() => ({}));
  graph.setGraph({ rankdir: direction, nodesep: spacing, ranksep: spacing, edgesep: Math.max(14, spacing / 4), acyclicer: 'greedy' });
  const { ports } = inspectBuildingGraph(project);
  for (const node of nodes) graph.setNode(node.id, nodeSize(direction === 'TB', ports.get(node.id)));
  for (const edge of edges) if (graph.hasNode(edge.sourceNodeId) && graph.hasNode(edge.targetNodeId)) graph.setEdge(edge.sourceNodeId, edge.targetNodeId);
  layout(graph);
  const origin = { x: Math.min(...nodes.map(node => node.position.x)), y: Math.min(...nodes.map(node => node.position.y)) };
  const positions = new Map<string, DiagramNode['position']>();
  for (const node of nodes) {
    const center = graph.node(node.id);
    const position = { x: origin.x + center.x - center.width / 2, y: origin.y + center.y - center.height / 2 };
    positions.set(node.id, snap ? snapNodePosition(position) : position);
  }
  return { ...project, settings: { ...project.settings, direction, spacing }, nodes: project.nodes.map(node => {
    const position = positions.get(node.id);
    return position ? { ...node, position } : node;
  }) };
}
