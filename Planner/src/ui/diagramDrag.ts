export const diagramNodeDragType = 'application/x-craftplan-node';

export function dragDiagramNode(event: React.DragEvent, type: 'item' | 'building', id: string) {
  event.dataTransfer.effectAllowed = 'copy';
  event.dataTransfer.setData(diagramNodeDragType, `${type}:${id}`);
}
