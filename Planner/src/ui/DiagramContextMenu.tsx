import { useEffect, useLayoutEffect, useRef } from 'react';
import type { ReactNode } from 'react';
import { createPortal } from 'react-dom';
import { Box, ClipboardPaste, Copy, Factory, Plus, Scissors } from 'lucide-react';

interface Props {
  x: number;
  y: number;
  hasSelection: boolean;
  canPaste: boolean;
  close: () => void;
  copy: () => void;
  cut: () => void;
  paste: () => void;
  addItem: () => void;
  addBuilding: () => void;
  addExisting?: (type: 'item' | 'building') => void;
}

export function ContextMenu({ x, y, label, close, children }: Pick<Props, 'x' | 'y' | 'close'> & { label: string; children: ReactNode }) {
  const menu = useRef<HTMLDivElement>(null);
  useLayoutEffect(() => {
    const panel = menu.current;
    if (!panel) return;
    panel.style.left = `${Math.max(4, Math.min(x, window.innerWidth - panel.offsetWidth - 4))}px`;
    panel.style.top = `${Math.max(4, Math.min(y, window.innerHeight - panel.offsetHeight - 4))}px`;
    panel.querySelector<HTMLButtonElement>('button:not(:disabled)')?.focus();
  }, [x, y]);
  useEffect(() => {
    const outside = (event: PointerEvent) => {
      if (event.target instanceof Node && !menu.current?.contains(event.target)) close();
    };
    window.addEventListener('pointerdown', outside, true);
    window.addEventListener('resize', close);
    return () => { window.removeEventListener('pointerdown', outside, true); window.removeEventListener('resize', close); };
  }, [close]);

  return createPortal(<div ref={menu} className="popover diagram-context-menu" role="menu" aria-label={label}
    onContextMenu={event => { event.preventDefault(); event.stopPropagation(); }}
    onKeyDown={event => {
      if (event.key === 'Escape' || event.key === 'Tab') { event.preventDefault(); close(); return; }
      if (event.key !== 'ArrowUp' && event.key !== 'ArrowDown') return;
      event.preventDefault();
      const buttons = Array.from(menu.current?.querySelectorAll<HTMLButtonElement>('button:not(:disabled)') ?? []);
      const index = buttons.findIndex(button => button === document.activeElement);
      buttons[(index + buttons.length + (event.key === 'ArrowUp' ? -1 : 1)) % buttons.length]?.focus();
    }}>{children}</div>, document.body);
}

export function DiagramContextMenu({ x, y, hasSelection, canPaste, close, copy, cut, paste, addItem, addBuilding, addExisting }: Props) {
  return <ContextMenu x={x} y={y} label="다이어그램 편집 메뉴" close={close}>
    <button type="button" role="menuitem" disabled={!hasSelection} onClick={copy}><Copy size={15} /> 복사 <kbd>Ctrl+C</kbd></button>
    <button type="button" role="menuitem" disabled={!hasSelection} onClick={cut}><Scissors size={15} /> 잘라내기 <kbd>Ctrl+X</kbd></button>
    <button type="button" role="menuitem" disabled={!canPaste} onClick={paste}><ClipboardPaste size={15} /> 붙여넣기 <kbd>Ctrl+V</kbd></button>
    <hr />
    <button type="button" role="menuitem" onClick={addItem}><Plus size={15} /> 아이템 노드 생성</button>
    <button type="button" role="menuitem" onClick={addBuilding}><Factory size={15} /> 건물 노드 생성</button>
    {addExisting && <><hr />
      <button type="button" role="menuitem" onClick={() => addExisting('item')}><Box size={15} /> 기존 아이템 노드 추가</button>
      <button type="button" role="menuitem" onClick={() => addExisting('building')}><Factory size={15} /> 기존 건물 노드 추가</button>
    </>}
  </ContextMenu>;
}
