import { useCallback, useState } from 'react';
import { ClipboardPaste, Copy, Scissors, Trash2 } from 'lucide-react';
import { removeEntities } from '../model/editor';
import { getTier, tierDisplay } from '../model/filters';
import type { TierMode } from '../model/filters';
import { pasteItems } from '../model/itemClipboard';
import type { ItemClipboard } from '../model/itemClipboard';
import { labels } from '../model/schema';
import type { Building, Item, Project, Recipe, Ref } from '../model/schema';
import { confirmAction } from '../platform';
import { ContextMenu } from './DiagramContextMenu';
import { errorText, KindIcon, TierBadge, useEditor } from './common';
import type { Report } from './common';
import { dragDiagramNode } from './diagramDrag';

type ListSelection = { focus: Ref | null; ids: Set<string>; anchor?: string };

function InventoryRow({ project, row, type, active, mode, tier, canDrag, onClick, onDoubleClick, onContextMenu }: {
  project: Project; row: Item | Recipe | Building; type: 'item' | 'recipe' | 'building'; active: boolean;
  mode: TierMode; tier: number; canDrag: boolean;
  onClick: React.MouseEventHandler<HTMLButtonElement>; onDoubleClick?: React.MouseEventHandler<HTMLButtonElement>;
  onContextMenu?: React.MouseEventHandler<HTMLButtonElement>;
}) {
  return <button type="button" title={row.code}
    className={`inventory-row ${tierDisplay(getTier(project, row), tier, mode)} ${active ? 'active' : ''}`}
    aria-pressed={active} draggable={canDrag && type !== 'recipe'}
    onDragStart={event => { if (canDrag && type !== 'recipe') dragDiagramNode(event, type, row.id); }}
    onClick={onClick} onDoubleClick={onDoubleClick} onContextMenu={onContextMenu}>
    <KindIcon type={type} category={'category' in row ? row.category : undefined} icon={'icon' in row ? row.icon : undefined} />
    <span>{row.name}</span><TierBadge project={project} entity={row} />
  </button>;
}

export function InventoryList({ project, items, selection, select, locate, mode, tier, clipboard, report, canDrag }: {
  project: Project; items: Item[]; selection: Ref | null; select: (ref: Ref | null) => void; locate: (ref: Ref) => void;
  mode: TierMode; tier: number; clipboard: React.RefObject<ItemClipboard | null>; report: Report; canDrag: boolean;
}) {
  const [picked, setPicked] = useState<ListSelection>();
  const [menu, setMenu] = useState<{ x: number; y: number; targets: Set<string> }>();
  const close = useCallback(() => setMenu(undefined), []);
  const update = useEditor(state => state.update);
  const matching = picked?.focus === selection ? picked : undefined;
  const focusedId = selection?.type === 'item' ? selection.id : undefined;
  const anchor = matching ? matching.anchor : focusedId;
  const chosen = matching?.ids ?? new Set(focusedId ? [focusedId] : []);
  const visible = new Set(items.filter(item => chosen.has(item.id)).map(item => item.id));

  const commit = (ids: Set<string>, preferred?: string, anchorId = preferred) => {
    const id = preferred && ids.has(preferred) ? preferred : ids.values().next().value;
    const focus: Ref | null = id ? { type: 'item', id } : null;
    setPicked({ ids, focus, anchor: anchorId });
    select(focus);
  };

  const clickItem = (event: React.MouseEvent, id: string) => {
    const toggle = event.ctrlKey || event.metaKey;
    if (event.shiftKey) {
      const end = items.findIndex(item => item.id === id);
      const start = items.findIndex(item => item.id === anchor);
      const first = start < 0 ? end : start;
      const ids = toggle ? new Set(visible) : new Set<string>();
      for (const item of items.slice(Math.min(first, end), Math.max(first, end) + 1)) ids.add(item.id);
      commit(ids, id, start < 0 ? id : anchor);
    } else if (toggle) {
      const ids = new Set(visible);
      if (!ids.delete(id)) ids.add(id);
      commit(ids, ids.has(id) ? id : focusedId, id);
    } else {
      commit(new Set([id]), id);
    }
  };

  const copy = (ids: ReadonlySet<string>, cut = false) => {
    const source = useEditor.getState().project;
    const captured = source.items.filter(row => ids.has(row.id));
    if (!captured.length) { close(); return; }
    clipboard.current = { items: captured, source: cut ? source : undefined };
    if (cut) {
      update(current => removeEntities(current, 'item', ids));
      commit(new Set());
    }
    close();
  };
  const paste = () => {
    const saved = clipboard.current;
    if (!saved) return;
    close();
    try {
      const result = pasteItems(useEditor.getState().project, saved);
      update(() => result.project);
      const ids = new Set(result.itemIds);
      if (saved.source) clipboard.current = { items: result.project.items.filter(item => ids.has(item.id)) };
      commit(ids, result.itemIds[0]);
    } catch (error) { report(errorText(error), true); }
  };
  const remove = async (ids: ReadonlySet<string>) => {
    close();
    try {
      const targets = useEditor.getState().project.items.filter(item => ids.has(item.id));
      if (!targets.length) return;
      const label = targets.length === 1 ? `“${targets[0]!.name}”을(를)` : `선택한 아이템 ${targets.length}개를`;
      if (await confirmAction(`${label} 삭제할까요? 제작법과 마일스톤에 있는 해당 아이템의 참조도 제거합니다.`)) {
        update(current => current.items.some(row => ids.has(row.id)) ? removeEntities(current, 'item', ids) : current);
        commit(new Set());
      }
    } catch (error) { report(errorText(error), true); }
  };
  const open = (event: React.MouseEvent, item?: Item) => {
    event.preventDefault();
    event.stopPropagation();
    let targets = new Set<string>();
    if (item) {
      const alreadySelected = visible.has(item.id);
      targets = alreadySelected ? visible : new Set([item.id]);
      commit(targets, item.id, alreadySelected ? anchor : item.id);
    }
    setMenu({ x: event.clientX, y: event.clientY, targets });
  };

  return <div className="inventory" tabIndex={0} aria-label="아이템 목록"
    onContextMenu={event => open(event)}
    onKeyDown={event => {
      if (event.nativeEvent.isComposing) return;
      const key = event.key.toLowerCase();
      if (key === 'delete' && visible.size) {
        event.preventDefault();
        event.stopPropagation();
        void remove(visible);
      }
      if (!(event.ctrlKey || event.metaKey) || !['c', 'x', 'v'].includes(key)) return;
      event.preventDefault();
      event.stopPropagation();
      if (key === 'v') paste();
      else if (visible.size) copy(visible, key === 'x');
    }}>
    {items.map(item => <InventoryRow key={item.id} project={project} row={item} type="item" mode={mode} tier={tier} active={visible.has(item.id)} canDrag={canDrag}
      onClick={event => clickItem(event, item.id)} onDoubleClick={event => {
        if (!event.ctrlKey && !event.metaKey && !event.shiftKey) locate({ type: 'item', id: item.id });
      }}
      onContextMenu={event => open(event, item)} />)}
    {!items.length && <div className="sidebar-empty">표시할 아이템이 없습니다.</div>}
    {menu && <ContextMenu x={menu.x} y={menu.y} label="아이템 편집 메뉴" close={close}>
      <button type="button" role="menuitem" disabled={!menu.targets.size} onClick={() => copy(menu.targets)}><Copy size={15} /> 복사 <kbd>Ctrl+C</kbd></button>
      <button type="button" role="menuitem" disabled={!menu.targets.size} onClick={() => copy(menu.targets, true)}><Scissors size={15} /> 잘라내기 <kbd>Ctrl+X</kbd></button>
      <button type="button" role="menuitem" disabled={!clipboard.current} onClick={paste}><ClipboardPaste size={15} /> 붙여넣기 <kbd>Ctrl+V</kbd></button>
      <hr />
      <button type="button" role="menuitem" className="danger" disabled={!menu.targets.size} onClick={() => void remove(menu.targets)}><Trash2 size={15} /> 삭제 <kbd>Del</kbd></button>
    </ContextMenu>}
  </div>;
}

export function InventoryEntityList({ project, rows, type, selection, select, open, mode, tier, canDrag }: {
  project: Project; rows: (Recipe | Building)[]; type: 'recipe' | 'building'; selection: Ref | null;
  select: (ref: Ref) => void; open: (ref: Ref) => void; mode: TierMode; tier: number; canDrag: boolean;
}) {
  return <div className="inventory" tabIndex={0} aria-label={`${labels[type]} 목록`}>
    {rows.map(row => <InventoryRow key={row.id} project={project} row={row} type={type} mode={mode} tier={tier} canDrag={canDrag}
      active={selection?.type === type && selection.id === row.id} onClick={() => select({ type, id: row.id })}
      onDoubleClick={() => open({ type, id: row.id })} />)}
    {!rows.length && <div className="sidebar-empty">{type === 'recipe' ? '표시할 제작법이 없습니다.' : '표시할 건물이 없습니다.'}</div>}
  </div>;
}
