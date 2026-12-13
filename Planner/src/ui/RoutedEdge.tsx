import { BaseEdge } from '@xyflow/react';
import type { Edge, EdgeProps } from '@xyflow/react';

export type FlowEdge = Edge<{ path?: string }>;

export function RoutedEdge({ id, data, markerEnd, style }: EdgeProps<FlowEdge>) {
  return data?.path ? <BaseEdge id={id} path={data.path} markerEnd={markerEnd} style={style} interactionWidth={18} /> : null;
}
