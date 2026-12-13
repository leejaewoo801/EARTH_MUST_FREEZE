import { memo, useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Background, getViewportForBounds, Handle, MarkerType, MiniMap, Position, ReactFlow, useReactFlow, useUpdateNodeInternals } from '@xyflow/react';
import type { Connection, Node, NodeProps, OnConnectEnd, OnNodesChange, XYPosition } from '@xyflow/react';
import { Box, ChevronDown, ChevronLeft, ChevronRight, Crosshair, Expand, Factory, Grid2X2, Group, LayoutGrid, LocateFixed, Minus, Network, Plus, Route, Settings2 } from 'lucide-react';
import { addConnectedNode, addEntity, addNode, connectNodes, disconnectEdges, editEdgeRouting, findEntity, newId, relinkNode, renameNodeItem, saveEntity } from '../model/editor';
import { connectionError, inspectBuildingGraph } from '../model/buildingGraph';
import type { BuildingPorts } from '../model/buildingGraph';
import { captureDiagram, pasteDiagram, removeCapturedDiagram } from '../model/diagramClipboard';
import type { DiagramClipboard } from '../model/diagramClipboard';
import { DIAGRAM_GRID_GAP, snapNodePosition } from '../model/diagramGrid';
import { slotPageCount, visibleSlots } from '../model/diagramSlots';
import { parseSlots } from '../model/entityOptions';
import { dependencyPath, entityTierCode, getTier, tierDisplay } from '../model/filters';
import type { TierMode } from '../model/filters';
import type { DiagramEdge, DiagramNode, Entities, Project, Ref } from '../model/schema';
import { labels } from '../model/schema';
import type { CodeTemplates } from '../model/preferences';
import { arrange, NODE_HEIGHT, NODE_WIDTH, nodeSize } from '../model/layout';
import { boxSelected, segmentCrosses, selectionBox } from '../model/marquee';
import { buildRoutes, edgePaths } from '../model/routes';
import type { Bounds, RouteRequest } from '../model/routes';
import type { RouteObstacle } from '../model/routeObstacles';
import { Autocomplete } from './Autocomplete';
import { DiagramContextMenu } from './DiagramContextMenu';
import { diagramNodeDragType } from './diagramDrag';
import { EntityCreateDialog } from './EntityCreateDialog';
import { RoutedEdge } from './RoutedEdge';
import type { FlowEdge } from './RoutedEdge';
import { editable, errorText, Field, IconButton, KindIcon, safeName, TextEdit, useEditor } from './common';
import type { Report } from './common';
import '@xyflow/react/dist/style.css';

type DisplayedSlots = { page: number; pages: number; input: number[]; output: number[] };
type NodeData = {
  ref: Ref; entity: Entities[Ref['type']] | undefined; tier: string; vertical: boolean;
  ports?: BuildingPorts; slots?: DisplayedSlots; pageTo: (id: string, page: string | number) => void;
  editing: boolean; begin: (id: string) => void; finish: () => void; link: (id: string, itemId: string) => void;
  create: (id: string, name: string) => void; rename: (id: string, name: string) => void;
};
type EntityFlowNode = Node<NodeData, 'entity'>;
type GroupData = { group: Project['groups'][number]; size: number; vertical: boolean; toggle: (id: string) => void };
type GroupFlowNode = Node<GroupData, 'groupBox'>;
type FlowNode = EntityFlowNode | GroupFlowNode;

const EntityNode = memo(function EntityNode({ id, data, selected }: NodeProps<EntityFlowNode>) {
  const project = useEditor(state => data.editing ? state.project : null);
  const updateInternals = useUpdateNodeInternals();
  const { slots } = data;
  useEffect(() => { updateInternals(id); }, [data.vertical, id, slots, updateInternals]);
  const { entity, ref } = data;
  const category = entity && 'category' in entity ? entity.category : undefined;
  const icon = entity && 'icon' in entity ? entity.icon : undefined;
  const recipes = data.ports?.recipes ?? [];
  const noRecipe = data.ports?.building.inputSlots === 0 ? '무재료 제작법 대기' : '입력 조합 대기';
  const detail = ref.type === 'building' ? recipes.length === 1 ? recipes[0]!.name : recipes.length ? `일치하는 제작법 ${recipes.length}개` : noRecipe : category || labels[ref.type];
  const slotStyle = (slot: number, count: number) => ({ [data.vertical ? 'left' : 'top']: `${slotFraction(slot, count) * 100}%` });
  const paged = slots && slots.pages > 1 ? slots : undefined;
  return <div className={`entity-node ${ref.type}${paged ? ' paged-slots' : ''}${selected ? ' selected' : ''}`} onDoubleClick={event => {
    if (ref.type === 'item') { event.stopPropagation(); data.begin(id); }
  }}>
    {ref.type !== 'building' && <Handle type="target" aria-label="입력 연결점" isConnectable={ref.type === 'item'} position={data.vertical ? Position.Top : Position.Left} />}
    {slots?.input.map((slot, index) => <Handle key={`input-${slot}`} id={String(slot)} type="target"
      className="building-slot" aria-label={`입력 슬롯 ${slot + 1}`} title={`입력 슬롯 ${slot + 1}`}
      aria-disabled={data.ports?.inputs.has(slot) ?? false} isConnectable={!data.ports?.inputs.has(slot)}
      position={data.vertical ? Position.Top : Position.Left} style={slotStyle(index, slots.input.length)} />)}
    <KindIcon type={ref.type} category={category} icon={icon} />
    <div className="node-label">
      {data.editing && project ? <Autocomplete candidates={project.items} type="item" limit={10} initial={entity?.name} label="노드 아이템 이름"
        pick={item => data.link(id, item.id)} create={name => data.create(id, name)}
        rename={entity ? name => data.rename(id, name) : undefined} cancel={data.finish} />
        : <strong>{entity?.name ?? '누락된 데이터'}</strong>}
      <small>{detail}</small>
    </div>
    <span className="node-tier">{data.tier}</span>
    {ref.type !== 'building' && <Handle type="source" aria-label="출력 연결점" isConnectable={ref.type === 'item'} position={data.vertical ? Position.Bottom : Position.Right} />}
    {slots?.output.map((slot, index) => {
      const disabled = !data.ports?.allowedOutputs.size;
      return <Handle key={`output-${slot}`} id={String(slot)} type="source" className="building-slot"
        aria-label={`출력 슬롯 ${slot + 1}`} title={`출력 슬롯 ${slot + 1}`} aria-disabled={disabled} isConnectable={!disabled}
        position={data.vertical ? Position.Bottom : Position.Right} style={slotStyle(index, slots.output.length)} />;
    })}
    {paged && <div className="slot-pages nodrag nopan" role="group" aria-label="슬롯 페이지">
      <button type="button" aria-label="이전 슬롯 페이지" disabled={paged.page === 0}
        onClick={() => data.pageTo(id, paged.page)}><ChevronLeft size={14} /></button>
      <TextEdit numeric label="슬롯 페이지 번호" value={paged.page + 1} commit={value => data.pageTo(id, value)} />
      <span title={`전체 ${paged.pages}페이지`}>/ {paged.pages}</span>
      <button type="button" aria-label="다음 슬롯 페이지" disabled={paged.page + 1 === paged.pages}
        onClick={() => data.pageTo(id, paged.page + 2)}><ChevronRight size={14} /></button>
    </div>}
  </div>;
});

const GroupNode = memo(function GroupNode({ id, data, selected }: NodeProps<GroupFlowNode>) {
  const updateInternals = useUpdateNodeInternals();
  const collapsed = data.group.collapsed;
  useEffect(() => { updateInternals(id); }, [data.vertical, collapsed, id, updateInternals]);
  return <div className={`group-node${collapsed ? ' collapsed' : ''}${selected ? ' selected' : ''}`}
    style={{ '--group-color': data.group.color } as React.CSSProperties}>
    {collapsed && <Handle type="target" position={data.vertical ? Position.Top : Position.Left} isConnectable={false} />}
    <div className="group-title"><Group size={14} /><span>{data.group.name}</span><small>{data.size}</small>
      <button className="nodrag" aria-label={collapsed ? '그룹 펼치기' : '그룹 접기'} onClick={event => { event.stopPropagation(); data.toggle(data.group.id); }}>
        {collapsed ? <ChevronRight size={15} /> : <ChevronDown size={15} />}
      </button>
    </div>
    {collapsed && <Handle type="source" position={data.vertical ? Position.Bottom : Position.Right} isConnectable={false} />}
  </div>;
});
const nodeTypes = { entity: EntityNode, groupBox: GroupNode };
const edgeTypes = { routed: RoutedEdge };
const groupNodeId = (id: string) => `group:${id}`;
const slotFraction = (slot: number, count: number) => (slot + 1) / (count + 1);
const slotIndex = (handle?: string | null) => {
  const index = handle && /^\d+$/.test(handle) ? Number(handle) : NaN;
  return Number.isSafeInteger(index) ? index : undefined;
};
const slotOffset = (slots: number[] | undefined, slot?: number) => {
  if (!slots || slot === undefined) return .5;
  const index = slots.indexOf(slot);
  return index < 0 ? .5 : slotFraction(index, slots.length);
};
const slotConnection = (connection: Pick<FlowEdge, 'source' | 'target' | 'sourceHandle' | 'targetHandle'>) => ({
  sourceNodeId: connection.source, targetNodeId: connection.target,
  sourceSlot: slotIndex(connection.sourceHandle), targetSlot: slotIndex(connection.targetHandle),
});
const markerEnd = { type: MarkerType.ArrowClosed, width: 14, height: 14 };
const emptyZoom = { x: 24, y: 36, zoom: 1 };
const wheelButton = [1];
const snapGrid: [number, number] = [DIAGRAM_GRID_GAP, DIAGRAM_GRID_GAP];
const gridDotSize = 1.3;
// Background은 패턴을 반 칸 옮기므로 점의 중심을 다이어그램 좌표의 원점에 맞춘다.
const gridDotOffset = (gridDotSize - DIAGRAM_GRID_GAP) / 2;
const marqueeThreshold = 4;
type MarqueeDrag = { pointerId: number; start: XYPosition; additive: boolean };
type MarqueeOverlay = { bounds: Bounds; crossing: boolean; nodes: Set<string>; edges: Set<string> };
type ContextMenu = { screen: XYPosition; position: XYPosition; background: boolean };
type NodePicker = { type?: 'item' | 'building'; position: XYPosition; screen?: XYPosition; sourceId?: string; sourceSlot?: number; existingOnly?: boolean };
type PathMode = 'off' | 'direct' | 'all';

type MarqueeEdge = { id: string; path: SVGPathElement; bounds: Bounds; points?: DOMPoint[] };

function reuseSelection(previous: Set<string>, next: Set<string>) {
  return previous.size === next.size && [...next].every(id => previous.has(id)) ? previous : next;
}

function edgeSelected(edge: MarqueeEdge, box: Bounds, crossing: boolean, zoom: number) {
  if (!boxSelected(box, edge.bounds, crossing)) return false;
  if (!crossing) return true;
  // 한 번 읽은 연결선의 점을 같은 드래그의 다음 프레임에서도 사용한다.
  if (!edge.points) {
    const length = edge.path.getTotalLength();
    const steps = Math.max(1, Math.min(1024, Math.ceil(length * zoom / 4)));
    edge.points = Array.from({ length: steps + 1 }, (_, i) => edge.path.getPointAtLength(length * i / steps));
  }
  return edge.points.some((point, i, points) => i > 0 && segmentCrosses(box, points[i - 1]!, point));
}

export type DiagramRequest = { action: 'locate' | 'place'; ref: Ref; nodeId?: string; token: number };

export function Diagram({ selection, selectedNodeId, select, request, query, tier, mode, report, rememberViewport, initialViewport, clipboard, snapNodes, onSnapChange, templates }: {
  selection: Ref | null; selectedNodeId?: string; select: (ref: Ref | null, nodeId?: string) => void; request: DiagramRequest | null; query: string;
  tier: number; mode: TierMode; report: Report; rememberViewport: (viewport: { x: number; y: number; zoom: number }) => void;
  initialViewport: Project['settings']['viewport'];
  clipboard: React.RefObject<DiagramClipboard | null>;
  snapNodes: boolean; onSnapChange: (enabled: boolean) => void;
  templates: CodeTemplates;
}) {
  const project = useEditor(state => state.project);
  const update = useEditor(state => state.update);
  const flow = useReactFlow<FlowNode, FlowEdge>();
  const board = useRef<HTMLDivElement>(null);
  const lastRequest = useRef<number>(-1);
  const marqueeDrag = useRef<MarqueeDrag>(null);
  const marqueeFrame = useRef(0);
  const marqueeEdges = useRef<MarqueeEdge[] | null>(null);
  const ignorePaneClick = useRef(false);
  const [selectedIds, setSelectedIds] = useState<Set<string>>(() => new Set(selectedNodeId ? [selectedNodeId] : []));
  const [selectedEdges, setSelectedEdges] = useState<Set<string>>(() => new Set());
  const [slotPages, setSlotPages] = useState(() => new Map<string, number>());
  const [moving, setMoving] = useState<Record<string, XYPosition>>({});
  const [editing, setEditing] = useState<string | null>(null);
  const [adding, setAdding] = useState<NodePicker | null>(null);
  const [creatingBuilding, setCreatingBuilding] = useState<{ name: string; position: XYPosition }>();
  const [marquee, setMarquee] = useState<MarqueeOverlay | null>(null);
  const [contextMenu, setContextMenu] = useState<ContextMenu | null>(null);
  const [options, setOptions] = useState(false);
  const [layoutMenu, setLayoutMenu] = useState(false);
  const [groupMenu, setGroupMenu] = useState(false);
  const [direction, setDirection] = useState(project.settings.direction);
  const [spacing, setSpacing] = useState(project.settings.spacing);
  const [groupName, setGroupName] = useState('새 그룹');
  const [groupColor, setGroupColor] = useState('#6eabdc');
  const [mini, setMini] = useState(true);
  const [highlight, setHighlight] = useState<PathMode>('off');
  const [pathMode, setPathMode] = useState<PathMode>('off');
  const [startingViewport] = useState(initialViewport);
  const [zoom, setZoom] = useState(initialViewport?.zoom ?? 1);
  const vertical = project.settings.direction === 'TB';
  const graph = useMemo(() => inspectBuildingGraph(project), [project]);
  const graphEdges = graph.edges;
  const displayedSlots = useMemo(() => new Map([...graph.ports].map(([id, { building, inputs, outputTargets }]): [string, DisplayedSlots] => {
    const pages = slotPageCount(building);
    const page = Math.min(pages - 1, slotPages.get(id) ?? 0);
    return [id, { page, pages, input: visibleSlots(building.inputSlots, inputs.keys(), page),
      output: visibleSlots(building.outputSlots, outputTargets.keys(), page) }];
  })), [graph.ports, slotPages]);
  const nodeSizes = useMemo(() => new Map([...graph.ports].map(([id, ports]) => [id, nodeSize(vertical, ports)])), [graph.ports, vertical]);
  const pageTo = useCallback((id: string, value: string | number) => {
    const ports = graph.ports.get(id);
    if (!ports) return;
    try {
      const page = parseSlots(String(value));
      const pages = slotPageCount(ports.building);
      if (page < 1 || page > pages) throw new Error(`슬롯 페이지 번호는 1부터 ${pages}까지 입력하세요.`);
      setSlotPages(current => new Map(current).set(id, page - 1));
    } catch (error) { report(errorText(error), true); }
  }, [graph.ports, report]);
  const closeContextMenu = useCallback(() => setContextMenu(null), []);

  const finish = useCallback(() => setEditing(null), []);
  const link = useCallback((id: string, itemId: string) => {
    update(current => relinkNode(current, id, itemId));
    finish();
    select({ type: 'item', id: itemId }, id);
  }, [update, finish, select]);
  const create = useCallback((id: string, name: string) => {
    const current = useEditor.getState().project;
    const [next, ref] = addEntity(current, 'item', name);
    update(() => relinkNode(next, id, ref.id));
    finish();
    select(ref, id);
  }, [update, finish, select]);
  const rename = useCallback((id: string, name: string) => {
    try {
      update(current => renameNodeItem(current, id, name));
      finish();
    } catch (error) { report(errorText(error), true); }
  }, [update, finish, report]);
  const finishPlacement = useCallback((next: Project, nodes: DiagramNode[]) => {
    const [first] = nodes;
    if (!first) return;
    update(() => next);
    setSelectedIds(new Set(nodes.map(node => node.id)));
    setSelectedEdges(new Set());
    select({ type: first.entityType, id: first.referencedEntityId }, first.id);
    setAdding(null);
  }, [select, update]);
  const placeAt = useCallback((current: Project, ref: Ref, position: XYPosition, sourceId?: string, sourceSlot?: number) => {
    const [next, node] = sourceId ? addConnectedNode(current, ref, position, sourceId, sourceSlot) : addNode(current, ref, position);
    finishPlacement(next, [node]);
  }, [finishPlacement]);
  const placement = useCallback((ref: Ref, position: XYPosition, sourceId?: string, sourceSlot?: number) => {
    const current = useEditor.getState().project;
    if (!findEntity(current, ref.type, ref.id)) return;
    try { placeAt(current, ref, position, sourceId, sourceSlot); }
    catch (error) { report(errorText(error), true); }
  }, [placeAt, report]);
  const newAt = useCallback((name: string, point: XYPosition, type: 'item' | 'building') => {
    if (type === 'building') { setCreatingBuilding({ name, position: point }); setAdding(null); return; }
    try {
      const [next, ref] = addEntity(useEditor.getState().project, type, safeName(name));
      placeAt(next, ref, point);
    } catch (error) { report(errorText(error), true); }
  }, [placeAt, report]);
  const centerPoint = useCallback(() => {
    const bounds = board.current?.getBoundingClientRect();
    return flow.screenToFlowPosition(bounds ? { x: bounds.left + bounds.width / 2, y: bounds.top + bounds.height / 2 } : { x: 180, y: 180 }, { snapToGrid: snapNodes });
  }, [flow, snapNodes]);

  const pointAt = (screen: XYPosition, centered = false) => {
    const scale = centered ? flow.getZoom() / 2 : 0;
    return flow.screenToFlowPosition({ x: screen.x - NODE_WIDTH * scale, y: screen.y - NODE_HEIGHT * scale }, { snapToGrid: snapNodes });
  };

  const dropNode = (event: React.DragEvent<HTMLDivElement>) => {
    if (!event.dataTransfer.types.includes(diagramNodeDragType)) return;
    event.preventDefault();
    const value = event.dataTransfer.getData(diagramNodeDragType);
    const separator = value.indexOf(':');
    const type = value.slice(0, separator);
    if (type !== 'item' && type !== 'building') return;
    placement({ type, id: value.slice(separator + 1) }, pointAt({ x: event.clientX, y: event.clientY }, true));
  };

  const finishConnection: OnConnectEnd = (event, connection) => {
    if (connection.isValid || connection.fromHandle?.type !== 'source') return;
    const pointer = 'changedTouches' in event ? event.changedTouches[0] : event;
    if (!pointer) return;
    const screen = { x: pointer.clientX, y: pointer.clientY };
    const target = document.elementFromPoint(screen.x, screen.y);
    if (!target || !board.current?.contains(target) || !target.matches('.react-flow__pane')) return;
    const current = useEditor.getState().project;
    const source = current.nodes.find(node => node.id === connection.fromNode?.id);
    if (!source) return;
    if (source.entityType === 'item' && findEntity(current, 'item', source.referencedEntityId)) {
      setAdding({ type: 'building', position: pointAt(screen), screen, sourceId: source.id, existingOnly: true });
      return;
    }
    if (source.entityType !== 'building') return;
    const sourceSlot = slotIndex(connection.fromHandle.id);
    if (sourceSlot === undefined) return;
    const choices = graph.ports.get(source.id)?.allowedOutputs;
    if (!choices?.size) return;
    const position = pointAt(screen, true);
    const [id] = choices;
    if (choices.size === 1 && id) placement({ type: 'item', id }, position, source.id, sourceSlot);
    else setAdding({ type: 'item', position, screen, sourceId: source.id, sourceSlot, existingOnly: true });
  };

  useEffect(() => {
    if (!request || lastRequest.current === request.token || !flow.viewportInitialized) return;
    lastRequest.current = request.token;
    if (request.action === 'place') { placement(request.ref, centerPoint()); return; }
    const node = project.nodes.find(node => node.entityType === request.ref.type && node.referencedEntityId === request.ref.id &&
      (!request.nodeId || request.nodeId === node.id));
    if (!node) { report('다이어그램에 배치된 노드가 없습니다.'); return; }
    setSelectedIds(new Set([node.id]));
    select(request.ref, node.id);
    const { width, height } = nodeSizes.get(node.id) ?? nodeSize(vertical);
    void flow.setCenter(node.position.x + width / 2, node.position.y + height / 2, { zoom: Math.max(flow.getZoom(), .9), duration: 230 });
  }, [request, flow, project.nodes, placement, centerPoint, report, select, nodeSizes, vertical]);

  const indexed = useMemo(() => ({
    item: new Map(project.items.map(row => [row.id, row])),
    recipe: new Map(project.recipes.map(row => [row.id, row])),
    building: new Map(project.buildings.map(row => [row.id, row])),
    milestone: new Map(project.milestones.map(row => [row.id, row])),
  }), [project.items, project.recipes, project.buildings, project.milestones]);
  const statuses = useMemo(() => new Map(project.nodes.map(node => {
    const entity = indexed[node.entityType].get(node.referencedEntityId);
    return [node.id, entity ? tierDisplay(getTier(project, entity), tier, mode) : 'normal'] as const;
  })), [indexed, project, tier, mode]);
  const editActions = useMemo(() => ({ begin: setEditing, finish, link, create, rename }), [finish, link, create, rename]);
  const activePathMode = pathMode === 'off' ? highlight : pathMode;
  const path = useMemo(() => {
    if (activePathMode === 'off' || !selection) return null;
    const roots = selectedNodeId ? [selectedNodeId] : project.nodes.filter(node => node.entityType === selection.type &&
      node.referencedEntityId === selection.id).map(node => node.id);
    return dependencyPath(graphEdges, roots, activePathMode === 'direct' ? (selection.type === 'item' ? 2 : 1) : Infinity);
  }, [activePathMode, selection, selectedNodeId, project.nodes, graphEdges]);
  const pathFilter = pathMode === 'off' ? null : path;

  const shown = useMemo(() => new Set(project.nodes.filter(node => node.entityType !== 'recipe' && statuses.get(node.id) !== 'hide' &&
    (!pathFilter || pathFilter.nodeIds.has(node.id))).map(node => node.id)), [project.nodes, statuses, pathFilter]);
  const grouped = useMemo(() => {
    const map = new Map<string, DiagramNode[]>();
    for (const node of project.nodes) {
      const id = node.displaySettings.groupId;
      if (!id) continue;
      const members = map.get(id) ?? [];
      members.push(node);
      map.set(id, members);
    }
    return map;
  }, [project.nodes]);
  const groupFrames = useMemo(() => project.groups.flatMap(group => {
    const members = grouped.get(group.id) ?? [];
    const displayedMembers = members.filter(node => shown.has(node.id));
    if (!displayedMembers.length) return [];
    const positionedMembers = pathFilter ? displayedMembers : members;
    const x = Math.min(...positionedMembers.map(node => node.position.x));
    const y = Math.min(...positionedMembers.map(node => node.position.y));
    return [{
      group, members, position: { x: x - 16, y: y - 38 },
      width: group.collapsed ? NODE_WIDTH : Math.max(...positionedMembers.map(node => node.position.x + (nodeSizes.get(node.id)?.width ?? NODE_WIDTH))) - x + 32,
      height: group.collapsed ? NODE_HEIGHT : Math.max(...positionedMembers.map(node => node.position.y + (nodeSizes.get(node.id)?.height ?? NODE_HEIGHT))) - y + 54,
    }];
  }), [grouped, project.groups, shown, pathFilter, nodeSizes]);
  const collapsed = useMemo(() => new Map(groupFrames.flatMap(({ group, members }) => group.collapsed
    ? members.map(node => [node.id, groupNodeId(group.id)] as const) : [])), [groupFrames]);
  const updateGroup = useCallback((id: string, patch: Partial<Project['groups'][number]>) => {
    update(current => ({ ...current, groups: current.groups.map(group => group.id === id ? { ...group, ...patch } : group) }));
  }, [update]);
  const toggleGroup = useCallback((id: string) => {
    const group = useEditor.getState().project.groups.find(group => group.id === id);
    if (group) updateGroup(id, { collapsed: !group.collapsed });
  }, [updateGroup]);
  const queryText = query.toLocaleLowerCase().trim();
  const baseNodes = useMemo(() => project.nodes.filter(node => shown.has(node.id) && !collapsed.has(node.id)).map((node): EntityFlowNode => {
    const entity = indexed[node.entityType].get(node.referencedEntityId);
    const hit = Boolean(queryText && entity?.name.toLocaleLowerCase().includes(queryText));
    return {
      id: node.id, type: 'entity', position: node.position, selected: selectedIds.has(node.id),
      ...(nodeSizes.get(node.id) ?? nodeSize(vertical)), zIndex: 2,
      className: `${statuses.get(node.id) ?? ''}${hit || path?.nodeIds.has(node.id) ? ' hit' : ''}`,
      data: { ...editActions, ref: { type: node.entityType, id: node.referencedEntityId }, entity, tier: entity ? entityTierCode(project, entity) : 'T0',
        ports: graph.ports.get(node.id), slots: displayedSlots.get(node.id), pageTo, editing: editing === node.id, vertical },
    };
  }), [project, shown, collapsed, indexed, queryText, selectedIds, statuses, path, editActions, editing, vertical, graph.ports, displayedSlots, pageTo, nodeSizes]);
  const groupNodes = useMemo(() => groupFrames.map(({ group, position, members, width, height }): GroupFlowNode => ({
    id: groupNodeId(group.id), type: 'groupBox', position, width, height, dragHandle: '.group-title', zIndex: group.collapsed ? 2 : 0,
    selected: selectedIds.has(groupNodeId(group.id)), connectable: false,
    className: group.collapsed ? 'collapsed-group' : 'expanded-group',
    data: { group, size: members.length, vertical, toggle: toggleGroup },
  })), [groupFrames, selectedIds, toggleGroup, vertical]);
  const nodes = useMemo(() => {
    const offsets = new Map<string, XYPosition>();
    for (const { group, position, members } of groupFrames) {
      const move = moving[groupNodeId(group.id)];
      if (move) for (const node of members) offsets.set(node.id, { x: move.x - position.x, y: move.y - position.y });
    }
    return [...groupNodes, ...baseNodes].map(node => {
      const delta = offsets.get(node.id);
      const position = moving[node.id] ?? (delta ? { x: node.position.x + delta.x, y: node.position.y + delta.y } : undefined);
      return position ? { ...node, position: snapNodes && node.type === 'entity' ? snapNodePosition(position) : position } : node;
    });
  }, [groupNodes, baseNodes, moving, groupFrames, snapNodes]);

  const wired = useMemo(() => graphEdges.filter(edge => shown.has(edge.sourceNodeId) && shown.has(edge.targetNodeId) &&
    (!pathFilter || pathFilter.edgeIds.has(edge.id))), [graphEdges, shown, pathFilter]);
  const changeEdgeRoute = useCallback((id: string, changes: DiagramEdge['routingSettings']) => {
    try { update(current => editEdgeRouting(current, id, changes)); }
    catch (error) { report(errorText(error), true); }
  }, [update, report]);
  const edges = useMemo(() => {
    const map = new Map(nodes.map(node => [node.id, node]));
    const bounds: RouteObstacle[] = nodes.filter(node => node.type === 'entity' || node.data.group.collapsed)
      .map(node => ({ id: node.id, ...node.position, width: node.width ?? NODE_WIDTH, height: node.height ?? NODE_HEIGHT }));
    const requests: RouteRequest[] = [];
    const seen = new Set<string>();
    const result = wired.flatMap((edge): FlowEdge[] => {
      const source = collapsed.get(edge.sourceNodeId) ?? edge.sourceNodeId;
      const target = collapsed.get(edge.targetNodeId) ?? edge.targetNodeId;
      const a = map.get(source);
      const b = map.get(target);
      if (!a || !b || source === target) return [];
      const sourceSlot = source === edge.sourceNodeId ? edge.sourceSlot : undefined;
      const targetSlot = target === edge.targetNodeId ? edge.targetSlot : undefined;
      const folded = source !== edge.sourceNodeId || target !== edge.targetNodeId;
      const id = folded ? `folded:${JSON.stringify([source, sourceSlot, target, targetSlot])}` : edge.id;
      if (seen.has(id)) return [];
      seen.add(id);
      const routing = edge.routingSettings.style ?? project.settings.routing;
      const fromFraction = slotOffset(a.type === 'entity' ? a.data.slots?.output : undefined, sourceSlot);
      const toFraction = slotOffset(b.type === 'entity' ? b.data.slots?.input : undefined, targetSlot);
      const from = { x: a.position.x + (a.width ?? NODE_WIDTH) * (vertical ? fromFraction : 1),
        y: a.position.y + (a.height ?? NODE_HEIGHT) * (vertical ? 1 : fromFraction) };
      const to = { x: b.position.x + (vertical ? (b.width ?? NODE_WIDTH) * toFraction : 0),
        y: b.position.y + (vertical ? 0 : (b.height ?? NODE_HEIGHT) * toFraction) };
      requests.push({ id, source, target, from, to, style: routing });
      return [{
        id, source, target, sourceHandle: sourceSlot === undefined ? undefined : String(sourceSlot),
        targetHandle: targetSlot === undefined ? undefined : String(targetSlot), markerEnd, selected: selectedEdges.has(id), type: 'routed',
        selectable: !folded, deletable: !folded,
        className: path?.edgeIds.has(edge.id) ? 'highlighted' : undefined,
      }];
    });
    const paths = edgePaths(buildRoutes(requests, bounds, vertical), bounds, project.settings.bridges);
    return result.map(edge => ({ ...edge, data: { path: paths.get(edge.id) } }));
  }, [wired, collapsed, nodes, selectedEdges, path, project.settings.routing, project.settings.bridges, vertical]);
  const previewNodes = marquee?.nodes;
  const previewEdges = marquee?.edges;
  const displayedNodes = useMemo(() => previewNodes ? nodes.map(node => {
    const preview = previewNodes.has(node.id) ? ' marquee-hit' : node.selected ? ' marquee-miss' : '';
    return preview ? { ...node, className: `${node.className ?? ''}${preview}` } : node;
  }) : nodes, [nodes, previewNodes]);
  const displayedEdges = useMemo(() => previewEdges ? edges.map(edge => {
    const preview = previewEdges.has(edge.id) ? ' marquee-hit' : edge.selected ? ' marquee-miss' : '';
    return preview ? { ...edge, className: `${edge.className ?? ''}${preview}` } : edge;
  }) : edges, [edges, previewEdges]);

  const changes = useCallback<OnNodesChange<FlowNode>>(items => {
    const movements = items.getByType('position').filter(change => change.position);
    const selections = items.getByType('select');
    if (selections.length) setSelectedIds(current => {
      const next = new Set(current);
      for (const change of selections) { if (change.selected) next.add(change.id); else next.delete(change.id); }
      return next;
    });
    if (movements.length) setMoving(current => Object.assign({}, current, Object.fromEntries(movements.map(change => [change.id, change.position]))));
  }, []);

  const connect = useCallback((connection: Connection) => {
    try { update(current => connectNodes(current, slotConnection(connection))); }
    catch (error) { report(errorText(error), true); }
  }, [report, update]);

  const visibleSelectedIds = useMemo(() => new Set(baseNodes.filter(node => node.selected).map(node => node.id)), [baseNodes]);
  const visibleSelectedGroups = useMemo(() => new Set(groupNodes.filter(node => node.selected).map(node => node.data.group.id)), [groupNodes]);
  const captureSelection = useCallback((action: DiagramClipboard['action']) => {
    const saved = captureDiagram(useEditor.getState().project, visibleSelectedIds, visibleSelectedGroups, action);
    if (!saved.nodes.length) return false;
    clipboard.current = saved;
    if (action === 'cut') {
      update(current => removeCapturedDiagram(current, saved));
      setSelectedIds(new Set());
      setSelectedEdges(new Set());
      select(null);
    }
    closeContextMenu();
    return true;
  }, [clipboard, closeContextMenu, select, update, visibleSelectedGroups, visibleSelectedIds]);
  const pasteNodes = useCallback((at?: XYPosition) => {
    const copied = clipboard.current;
    if (!copied) return;
    const current = useEditor.getState().project;
    const pasted = pasteDiagram(current, copied, at, snapNodes);
    if (!pasted.nodes.length) return;
    const groups = new Set(pasted.groups.map(group => group.id));
    const pastedIds = new Set(pasted.nodes.map(node => node.id));
    update(() => pasted.project);
    setSelectedIds(new Set([...pastedIds, ...[...groups].map(groupNodeId)]));
    setSelectedEdges(new Set());
    if (copied.action === 'cut') clipboard.current = captureDiagram(pasted.project, pastedIds, groups, 'copy');
    const [node] = pasted.nodes;
    select(node ? { type: node.entityType, id: node.referencedEntityId } : null, node?.id);
    closeContextMenu();
  }, [clipboard, closeContextMenu, select, snapNodes, update]);

  const cancelMarquee = useCallback(() => {
    cancelAnimationFrame(marqueeFrame.current);
    marqueeDrag.current = null;
    marqueeEdges.current = null;
    setMarquee(null);
  }, []);
  useEffect(() => () => cancelAnimationFrame(marqueeFrame.current), []);

  const boardPoint = (event: React.PointerEvent<HTMLDivElement>) => {
    const rect = event.currentTarget.getBoundingClientRect();
    return {
      x: Math.max(rect.left, Math.min(rect.right, event.clientX)),
      y: Math.max(rect.top, Math.min(rect.bottom, event.clientY)),
    };
  };

  const startMarquee = (event: React.PointerEvent<HTMLDivElement>) => {
    ignorePaneClick.current = false;
    if (!event.isPrimary || event.button !== 0 || event.pointerType === 'touch' ||
      !(event.target instanceof HTMLElement) || !event.target.matches('.react-flow__pane')) return;
    marqueeDrag.current = { pointerId: event.pointerId, start: boardPoint(event), additive: event.shiftKey || event.ctrlKey || event.metaKey };
    event.target.setPointerCapture(event.pointerId);
  };

  const evaluateMarquee = (drag: MarqueeDrag, end: XYPosition, boardBounds: DOMRect): MarqueeOverlay => {
    const screen = selectionBox(drag.start, end);
    const bounds = selectionBox(flow.screenToFlowPosition(drag.start, { snapToGrid: false }), flow.screenToFlowPosition(end, { snapToGrid: false }));
    const crossing = end.x < drag.start.x;
    const pickedNodes = new Set(drag.additive ? selectedIds : []);
    for (const node of nodes) {
      if (boxSelected(bounds, { ...node.position, width: node.width ?? NODE_WIDTH, height: node.height ?? NODE_HEIGHT }, crossing)) pickedNodes.add(node.id);
    }
    const pickedEdges = new Set(drag.additive ? selectedEdges : []);
    if (!marqueeEdges.current) {
      const selectableEdges = new Set(edges.filter(edge => edge.selectable).map(edge => edge.id));
      marqueeEdges.current = Array.from(board.current?.querySelectorAll<SVGPathElement>('.react-flow__edge-path[id]') ?? [])
        .filter(path => selectableEdges.has(path.id))
        .map(path => ({ id: path.id, path, bounds: path.getBBox() }));
    }
    const currentZoom = flow.getZoom();
    for (const edge of marqueeEdges.current) if (edgeSelected(edge, bounds, crossing, currentZoom)) pickedEdges.add(edge.id);
    return { bounds: { ...screen, x: screen.x - boardBounds.left, y: screen.y - boardBounds.top }, crossing, nodes: pickedNodes, edges: pickedEdges };
  };

  const moveMarquee = (event: React.PointerEvent<HTMLDivElement>) => {
    const drag = marqueeDrag.current;
    if (!drag || event.pointerId !== drag.pointerId) return;
    const end = boardPoint(event);
    if (!marquee && Math.hypot(end.x - drag.start.x, end.y - drag.start.y) < marqueeThreshold) return;
    const rect = event.currentTarget.getBoundingClientRect();
    cancelAnimationFrame(marqueeFrame.current);
    marqueeFrame.current = requestAnimationFrame(() => {
      const next = evaluateMarquee(drag, end, rect);
      setMarquee(current => current ? {
        ...next, nodes: reuseSelection(current.nodes, next.nodes), edges: reuseSelection(current.edges, next.edges),
      } : next);
    });
  };

  const finishMarquee = (event: React.PointerEvent<HTMLDivElement>) => {
    const drag = marqueeDrag.current;
    if (!drag || event.pointerId !== drag.pointerId || event.button !== 0) return;
    const end = boardPoint(event);
    if (!marquee && Math.hypot(end.x - drag.start.x, end.y - drag.start.y) < marqueeThreshold) {
      cancelMarquee();
      return;
    }
    const picked = evaluateMarquee(drag, end, event.currentTarget.getBoundingClientRect());
    cancelMarquee();
    ignorePaneClick.current = true;
    setSelectedIds(picked.nodes);
    setSelectedEdges(picked.edges);
    if (!pathFilter) {
      const single = picked.nodes.size === 1 ? nodes.find(node => picked.nodes.has(node.id)) : undefined;
      if (single?.type === 'entity') select(single.data.ref, single.id);
      else select(null);
    }
  };

  const openContextMenu = (event: MouseEvent | React.MouseEvent, node?: FlowNode) => {
    if (editable(event.target)) return;
    event.preventDefault();
    if (node && !selectedIds.has(node.id)) {
      setSelectedIds(new Set([node.id]));
      setSelectedEdges(new Set());
    }
    if (node?.type === 'entity') select(node.data.ref, node.id);
    setEditing(null);
    const screen = { x: event.clientX, y: event.clientY };
    setContextMenu({ screen, position: pointAt(screen), background: !node });
  };

  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if (editable(event.target) || event.isComposing || document.querySelector('dialog[open]')) return;
      const key = event.key.toLocaleLowerCase();
      if (key === 'escape' && marqueeDrag.current) {
        ignorePaneClick.current = true;
        cancelMarquee();
      }
      if ((event.ctrlKey || event.metaKey) && ['c', 'x', 'v', 'd'].includes(key)) {
        event.preventDefault();
        if (key === 'v') pasteNodes();
        else if (captureSelection(key === 'x' ? 'cut' : 'copy') && key === 'd') pasteNodes();
      }
      if (key === 'delete') {
        const selected = new Set(edges.filter(edge => edge.selected && edge.deletable).map(edge => edge.id));
        const captured = captureDiagram(useEditor.getState().project, visibleSelectedIds, visibleSelectedGroups, 'copy');
        if (!captured.nodes.length && !selected.size) return;
        event.preventDefault();
        const removedNodeIds = new Set(captured.nodes.map(node => node.id));
        const removedEdges = graphEdges.filter(edge => selected.has(edge.id) &&
          !removedNodeIds.has(edge.sourceNodeId) && !removedNodeIds.has(edge.targetNodeId));
        update(current => {
          const next = removedEdges.length ? disconnectEdges(current, removedEdges) : current;
          return captured.nodes.length ? removeCapturedDiagram(next, captured) : next;
        });
        setSelectedIds(new Set());
        setSelectedEdges(new Set());
      }
      if (key === 'n' && !event.ctrlKey && !event.metaKey && !event.altKey) {
        event.preventDefault();
        setAdding({ position: centerPoint() });
      }
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [cancelMarquee, centerPoint, captureSelection, pasteNodes, visibleSelectedGroups, visibleSelectedIds, edges, graphEdges, update]);

  const setSetting = (changes: Partial<Project['settings']>) => update(current => ({ ...current, settings: { ...current.settings, ...changes } }));
  const fit = (instance = flow, current = instance.getNodes(), duration = 220) => {
    if (!board.current || !current.length) return;
    const { width, height } = board.current.getBoundingClientRect();
    if (width < 1 || height < 1) return;
    const viewport = getViewportForBounds(instance.getNodesBounds(current), width, height, .1, 1.15, 26);
    void instance.setViewport(viewport, { duration });
    setZoom(viewport.zoom);
    rememberViewport(viewport);
  };
  const layoutNodes = (onlySelected: boolean) => {
    update(current => arrange(current, graphEdges, direction, spacing, onlySelected ? visibleSelectedIds : undefined, snapNodes));
    if (!onlySelected) requestAnimationFrame(() => requestAnimationFrame(() => fit()));
    setLayoutMenu(false);
  };
  const selectedGroup = project.groups.find(group => selectedIds.has(groupNodeId(group.id)));
  const selectedEdgeId = edges.find(edge => edge.selected)?.id;
  const edgeSelection = selectedEdgeId ? graphEdges.find(edge => edge.id === selectedEdgeId) : undefined;
  const groupMembers = () => {
    try {
      const name = safeName(groupName);
      const id = newId();
      update(current => ({ ...current, groups: [...current.groups, { id, name, color: groupColor, collapsed: false }],
        nodes: current.nodes.map(node => visibleSelectedIds.has(node.id) ? { ...node, displaySettings: { ...node.displaySettings, groupId: id } } : node) }));
      setSelectedIds(new Set([groupNodeId(id)]));
    } catch (error) { report(errorText(error), true); }
  };
  const ungroup = (id: string) => {
    update(current => ({ ...current, groups: current.groups.filter(group => group.id !== id),
      nodes: current.nodes.map(node => node.displaySettings.groupId === id ? { ...node, displaySettings: {} } : node) }));
    setSelectedIds(new Set());
  };
  const sourceNode = adding?.sourceId ? graph.nodes.get(adding.sourceId) : undefined;
  const allowedOutputItems = sourceNode?.entityType === 'building' ? graph.ports.get(sourceNode.id)?.allowedOutputs : undefined;
  const candidates = adding?.type === 'building' ? project.buildings.filter(row => !sourceNode || row.inputSlots > 0) :
    project.items.filter(row => !sourceNode || allowedOutputItems?.has(row.id));
  const pickerBounds = adding?.screen && board.current?.getBoundingClientRect();
  const pickerStyle = pickerBounds && adding?.screen ? {
    left: Math.max(8, Math.min(adding.screen.x - pickerBounds.left, pickerBounds.width - Math.min(260, pickerBounds.width * .75) - 8)),
    top: Math.max(8, Math.min(adding.screen.y - pickerBounds.top, pickerBounds.height - 85)),
    transform: 'none',
  } : undefined;
  return <section className="diagram-view">
    <div className="workspace-heading"><div><h1>제작 다이어그램</h1><span>{pathFilter ? nodes.length : project.nodes.length}개 노드 <span className="middot">·</span> {pathFilter ? edges.length : graphEdges.length}개 연결</span></div>
      <div className="heading-actions">
        <button className="primary" onClick={() => setAdding({ position: centerPoint() })}><Plus size={16} /> 노드 추가 <kbd>N</kbd></button>
      </div>
    </div>
    <div className="diagram-board" ref={board}
      onPointerDownCapture={startMarquee} onPointerMove={moveMarquee} onPointerUp={finishMarquee}
      onLostPointerCapture={event => { if (event.pointerId === marqueeDrag.current?.pointerId) cancelMarquee(); }}
      onPointerCancel={event => { if (event.pointerId === marqueeDrag.current?.pointerId) cancelMarquee(); }}
      onClickCapture={event => {
        if (!ignorePaneClick.current) return;
        ignorePaneClick.current = false;
        event.stopPropagation();
      }} onAuxClickCapture={event => { if (event.button === 1) event.preventDefault(); }}
      onDoubleClick={event => {
      if (event.target instanceof Element && event.target.closest('.react-flow__pane') && !event.target.closest('.react-flow__node')) {
        const screen = { x: event.clientX, y: event.clientY };
        setAdding({ position: pointAt(screen), screen });
      }
    }}>
      <div className="canvas-tools">
        <IconButton label="전체 화면 맞춤" onClick={fit}><Expand size={17} /></IconButton>
        <IconButton label="격자 표시" active={project.settings.grid} onClick={() => setSetting({ grid: !project.settings.grid })}><Grid2X2 size={16} /></IconButton>
        <IconButton label="미니맵 표시" active={mini} onClick={() => setMini(!mini)}><LayoutGrid size={16} /></IconButton>
        <div className="tool-divider" />
        <IconButton label="경로 강조" active={highlight !== 'off' && pathMode === 'off'} disabled={pathMode !== 'off'}
          onClick={() => setHighlight(highlight === 'off' ? 'direct' : highlight === 'direct' ? 'all' : 'off')}><Route size={17} /></IconButton>
        <select className="path-view-select" aria-label="경로 보기" title="경로 보기" value={pathMode}
          onChange={event => setPathMode(event.target.value as PathMode)}>
          <option value="all">모든 의존성 보기</option>
          <option value="off">전체 다이어그램</option>
          <option value="direct">직접 연결만 보기</option>
        </select>
        <IconButton label="자동 레이아웃" active={layoutMenu} onClick={() => { setLayoutMenu(!layoutMenu); setGroupMenu(false); setOptions(false); }}><Network size={16} /></IconButton>
        <IconButton label="노드 그룹" active={groupMenu} onClick={() => { setGroupMenu(!groupMenu); setLayoutMenu(false); setOptions(false); }}><Group size={16} /></IconButton>
        <IconButton label="다이어그램 설정" active={options} onClick={() => { setOptions(!options); setGroupMenu(false); setLayoutMenu(false); }}><Settings2 size={17} /></IconButton>
        {highlight !== 'off' && pathMode === 'off' && <span className="tool-state">{highlight === 'direct' ? '직접 연결' : '전체 경로'}</span>}
      </div>
      {options && <div className="canvas-options popover">
        <label><input type="checkbox" checked={snapNodes} onChange={event => onSnapChange(event.target.checked)} /> 격자에 맞추기</label>
        <label><input type="checkbox" checked={project.settings.bridges} onChange={event => setSetting({ bridges: event.target.checked })} /> 연결선 브리지</label>
        <label>연결선 <select aria-label="연결선 스타일" value={project.settings.routing} onChange={event => setSetting({ routing: event.target.value as Project['settings']['routing'] })}>
          <option value="curve">곡선</option><option value="orthogonal">직각</option><option value="straight">직선</option>
        </select></label>
        {edgeSelection && <label>선택한 연결선 <select aria-label="선택한 연결선 스타일" value={edgeSelection.routingSettings.style ?? ''} onChange={event => {
          const style = (event.target.value || undefined) as Project['settings']['routing'] | undefined;
          changeEdgeRoute(edgeSelection.id, { style });
        }}><option value="">기본값</option><option value="curve">곡선</option><option value="orthogonal">직각</option><option value="straight">직선</option></select></label>}
      </div>}
      {layoutMenu && <div className="canvas-options popover">
        <Field label="정렬 방향"><select aria-label="정렬 방향" value={direction} onChange={event => setDirection(event.target.value as 'LR' | 'TB')}>
          <option value="TB">위 → 아래</option><option value="LR">좌 → 우</option>
        </select></Field>
        <Field label="노드 간격"><input type="range" aria-label="노드 간격" min={20} max={300} step={5} value={spacing} onChange={event => setSpacing(Number(event.target.value))} /> {spacing}px</Field>
        <button className="secondary" disabled={visibleSelectedIds.size < 2} onClick={() => layoutNodes(true)}>선택한 노드 정렬</button>
        <button className="primary" disabled={!project.nodes.length} onClick={() => layoutNodes(false)}>전체 정렬</button>
      </div>}
      {groupMenu && <div className="canvas-options popover">
        {selectedGroup ? <>
          <Field label="그룹 이름"><TextEdit label="그룹 이름" value={selectedGroup.name} commit={value => {
            try { updateGroup(selectedGroup.id, { name: safeName(value) }); } catch (error) { report(errorText(error), true); }
          }} /></Field>
          <Field label="그룹 색상"><input type="color" aria-label="그룹 색상" value={selectedGroup.color} onChange={event => updateGroup(selectedGroup.id, { color: event.target.value })} /></Field>
          <button className="secondary" onClick={() => toggleGroup(selectedGroup.id)}>{selectedGroup.collapsed ? '그룹 펼치기' : '그룹 접기'}</button>
          <button className="secondary" onClick={() => ungroup(selectedGroup.id)}>그룹 해제</button>
        </> : <>
          <span className="small-label">선택한 노드 {visibleSelectedIds.size}개</span>
          <Field label="그룹 이름"><input aria-label="새 그룹 이름" value={groupName} onChange={event => setGroupName(event.target.value)} /></Field>
          <Field label="그룹 색상"><input type="color" aria-label="새 그룹 색상" value={groupColor} onChange={event => setGroupColor(event.target.value)} /></Field>
          <button className="primary" disabled={visibleSelectedIds.size < 2} onClick={groupMembers}>선택한 노드 그룹화</button>
        </>}
      </div>}
      <ReactFlow<FlowNode, FlowEdge> nodes={displayedNodes} edges={displayedEdges} nodeTypes={nodeTypes} edgeTypes={edgeTypes} onNodesChange={changes} deleteKeyCode={null}
        elevateEdgesOnSelect={false}
        minZoom={.1} maxZoom={2.4} defaultViewport={startingViewport ?? emptyZoom} onlyRenderVisibleElements
        onInit={instance => {
          if (!startingViewport) fit(instance, nodes, 0);
        }}
        panOnDrag={wheelButton} panActivationKeyCode={null} selectionKeyCode={null} multiSelectionKeyCode={['Shift', 'Control', 'Meta']}
        snapToGrid={snapNodes} snapGrid={snapGrid} zoomOnDoubleClick={false}
        onConnect={connect} onConnectEnd={finishConnection} isValidConnection={connection => !connectionError(graph, slotConnection(connection))}
        onDragOver={event => {
          if (!event.dataTransfer.types.includes(diagramNodeDragType) || (event.target instanceof Element && event.target.closest('.react-flow__minimap'))) return;
          event.preventDefault();
          event.dataTransfer.dropEffect = 'copy';
        }}
        onDrop={dropNode}
        onNodeClick={(_, node) => { if (node.type === 'entity') select(node.data.ref, node.id); else if (node.type === 'groupBox') setGroupMenu(true); }}
        onNodeContextMenu={openContextMenu} onPaneContextMenu={openContextMenu}
        onPaneClick={() => { select(null); setEditing(null); }}
        onMoveEnd={(_, viewport) => { setZoom(viewport.zoom); rememberViewport(viewport); }}
        onEdgesChange={items => setSelectedEdges(current => {
          const next = new Set(current);
          for (const change of items.getByType('select')) { if (change.selected) next.add(change.id); else next.delete(change.id); }
          return next;
        })}
        onNodeDragStop={(_, _node, dragged) => {
          const positions = new Map(dragged.filter(node => node.type === 'entity').map(node => [node.id, node.position]));
          for (const draggedGroup of dragged.filter(node => node.type === 'groupBox')) {
            const frame = groupFrames.find(({ group }) => groupNodeId(group.id) === draggedGroup.id);
            if (!frame) continue;
            const x = draggedGroup.position.x - frame.position.x;
            const y = draggedGroup.position.y - frame.position.y;
            for (const node of frame.members) if (!positions.has(node.id)) positions.set(node.id, { x: node.position.x + x, y: node.position.y + y });
          }
          update(current => ({ ...current, nodes: current.nodes.map(node => {
            const position = positions.get(node.id);
            return position ? { ...node, position: snapNodes ? snapNodePosition(position) : position } : node;
          }) }));
          setMoving({});
        }}
      >
        {project.settings.grid && <Background gap={DIAGRAM_GRID_GAP} size={gridDotSize} offset={gridDotOffset} color="var(--grid-dot)" />}
        {mini && nodes.length > 0 && <MiniMap<FlowNode> position="bottom-right" pannable zoomable nodeBorderRadius={3}
          nodeColor={node => node.type === 'groupBox' ? node.data.group.color : node.data.ref.type === 'building' ? '#7666a8' : '#4e8c83'} maskColor="rgba(10,15,22,.62)" />}
      </ReactFlow>
      {marquee && <div aria-hidden="true" className={`marquee-box${marquee.crossing ? ' crossing' : ''}`}
        style={{ left: marquee.bounds.x, top: marquee.bounds.y, width: marquee.bounds.width, height: marquee.bounds.height }} />}
      {contextMenu && <DiagramContextMenu {...contextMenu.screen} close={closeContextMenu}
        hasSelection={visibleSelectedIds.size > 0 || visibleSelectedGroups.size > 0} canPaste={Boolean(clipboard.current?.nodes.length)}
        copy={() => captureSelection('copy')} cut={() => captureSelection('cut')} paste={() => pasteNodes(contextMenu.position)}
        addItem={() => { setAdding({ type: 'item', position: contextMenu.position }); closeContextMenu(); }}
        addBuilding={() => { newAt('', contextMenu.position, 'building'); closeContextMenu(); }}
        addExisting={contextMenu.background ? type => {
          setAdding({ type, position: contextMenu.position, screen: contextMenu.screen, existingOnly: true });
          closeContextMenu();
        } : undefined} />}
      {!nodes.length && <div className="canvas-empty"><Crosshair size={32} /><h2>{project.nodes.length ? '표시할 노드가 없습니다' : '다이어그램이 비어 있습니다'}</h2>
        <p>{project.nodes.length ? '선택한 아이템과 보기 설정을 확인하세요.' : '빈 공간을 더블 클릭하거나 노드를 추가하세요.'}</p></div>}
      {adding && <div className="add-node popover" style={pickerStyle} onKeyDown={event => {
        if (event.key === 'Escape' && !event.nativeEvent.isComposing) { event.stopPropagation(); setAdding(null); }
      }}>
        {adding.type ? <>
          <div className="small-label">{sourceNode ? (adding.type === 'item' ? '연결할 출력 아이템' : '입력을 연결할 건물') : `${labels[adding.type]} 노드 추가`}</div>
          <Autocomplete type={adding.type} candidates={candidates} label={`추가할 ${labels[adding.type]}`}
            pick={entry => placement({ type: adding.type!, id: entry.id }, adding.position, adding.sourceId, adding.sourceSlot)}
            create={adding.existingOnly ? undefined : name => newAt(name, adding.position, adding.type!)} cancel={() => setAdding(null)} />
          {!candidates.length && <p className="muted">{adding.existingOnly ? '선택할 항목이 없습니다.' : '이름을 입력해 새 항목을 만드세요.'}</p>}
        </> : <div className="node-picker-types" role="group" aria-label="추가할 노드 종류">
          <button type="button" className="secondary" autoFocus onClick={() => setAdding({ ...adding, type: 'item' })}><Box size={15} /> 아이템</button>
          <button type="button" className="secondary" onClick={() => setAdding({ ...adding, type: 'building' })}><Factory size={15} /> 건물</button>
          <button type="button" className="secondary" onClick={() => setAdding(null)}>취소</button>
        </div>}
      </div>}
      {creatingBuilding && <EntityCreateDialog project={project} type="building" templates={templates} initialName={creatingBuilding.name}
        close={() => setCreatingBuilding(undefined)} insert={row => {
          if (!('inputSlots' in row)) return;
          const next = saveEntity(useEditor.getState().project, 'building', row);
          placeAt(next, { type: 'building', id: row.id }, creatingBuilding.position);
        }} />}
      <div className="canvas-legend"><span><i className="legend-square item" /> 아이템</span><span><i className="legend-square building" /> 건물</span></div>
      <div className="zoom-control">
        <IconButton label="축소" onClick={() => { void flow.zoomOut({ duration: 150 }); }}><Minus size={14} /></IconButton>
        <button title="전체 화면 맞춤" onClick={() => fit()}>{Math.round(zoom * 100)}%</button>
        <IconButton label="확대" onClick={() => { void flow.zoomIn({ duration: 150 }); }}><Plus size={14} /></IconButton>
        <IconButton label="선택한 노드로 이동" disabled={!selection}
          onClick={() => { const node = nodes.find(node => node.type === 'entity' && (selectedNodeId ? node.id === selectedNodeId :
            node.data.ref.id === selection?.id && node.data.ref.type === selection?.type)); if (node) void flow.setCenter(
              node.position.x + (node.width ?? NODE_WIDTH) / 2, node.position.y + (node.height ?? NODE_HEIGHT) / 2, { zoom: 1, duration: 200 }); }}>
          <LocateFixed size={15} />
        </IconButton>
      </div>
    </div>
  </section>;
}
