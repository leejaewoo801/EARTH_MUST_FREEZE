import { useLayoutEffect, useRef, useState } from 'react';
import { createPortal } from 'react-dom';
import { Pencil, Plus } from 'lucide-react';
import { matchingEntities } from '../model/filters';
import { labels } from '../model/schema';
import type { Building, Item } from '../model/schema';
import { KindIcon } from './common';

export function Autocomplete({ candidates, type, initial = '', label, pick, create, rename, cancel, limit }: {
  candidates: readonly (Item | Building)[]; type: 'item' | 'building'; initial?: string; label: string; pick: (entry: Item | Building) => void; cancel: () => void;
  create?: (name: string) => void; rename?: (name: string) => void; limit?: number;
}) {
  const [query, setQuery] = useState(initial);
  const [index, setIndex] = useState<number>();
  const [anchor, setAnchor] = useState<{ x: number; y: number }>();
  const inputRef = useRef<HTMLInputElement>(null);
  const popup = useRef<HTMLDivElement>(null);
  const composition = useRef(false);
  const entityLabel = labels[type];
  const list = matchingEntities(candidates, query, limit);
  const name = query.trim();
  const options = list.map(entry => ({
    key: `${type}:${entry.id}`, label: entry.name, icon: <KindIcon type={type} category={'category' in entry ? entry.category : undefined} />, choose: () => pick(entry),
  }));
  if (rename && name && name !== initial) {
    options.push({ key: 'rename', label: `이름을 “${name}”으로 변경`, icon: <Pencil size={16} />, choose: () => rename(name) });
  }
  if (create && name && !list.some(entry => entry.name.toLocaleLowerCase() === name.toLocaleLowerCase())) {
    options.push({ key: 'create', label: `“${name}” ${entityLabel} 만들기`, icon: <Plus size={16} />, choose: () => create(name) });
  }
  const total = options.length;
  const exact = list.findIndex(item => item.name.toLocaleLowerCase() === name.toLocaleLowerCase());
  const active = Math.min(index ?? Math.max(0, exact), total - 1);

  function movePopup() {
    const input = inputRef.current;
    if (!input) return;
    const rect = input.getBoundingClientRect();
    const style = getComputedStyle(input);
    const context = document.createElement('canvas').getContext('2d');
    if (context) context.font = `${style.fontWeight} ${style.fontSize} ${style.fontFamily}`;
    const width = context?.measureText(input.value.slice(0, input.selectionStart ?? input.value.length)).width ?? 0;
    const scale = rect.width / (input.offsetWidth || 1);
    const caret = rect.left + Math.max(0, width + parseFloat(style.paddingLeft) - input.scrollLeft) * scale;
    const menuHeight = Math.min(294, total * 36 + 8);
    setAnchor({
      x: Math.min(caret, Math.max(0, window.innerWidth - 260)),
      y: rect.bottom + menuHeight < window.innerHeight ? rect.bottom + 3 : Math.max(4, rect.top - menuHeight - 3),
    });
  }

  useLayoutEffect(() => {
    inputRef.current?.focus();
    inputRef.current?.setSelectionRange(initial.length, initial.length);
  }, [initial]);
  useLayoutEffect(movePopup, [query, total]);
  useLayoutEffect(() => {
    window.addEventListener('resize', movePopup);
    window.addEventListener('scroll', movePopup, true);
    return () => { window.removeEventListener('resize', movePopup); window.removeEventListener('scroll', movePopup, true); };
  });

  return <>
    <input ref={inputRef} className="nodrag nopan node-search" aria-label={label} role="combobox" aria-expanded={total > 0}
      placeholder={create ? `${entityLabel} 검색 또는 이름 입력` : `${entityLabel} 검색`} value={query}
      onSelect={movePopup} onChange={event => { setQuery(event.target.value); setIndex(undefined); }}
      onCompositionStart={() => { composition.current = true; }}
      onCompositionEnd={() => { composition.current = false; movePopup(); }}
      onBlur={cancel}
      onKeyDown={event => {
        event.stopPropagation();
        if (composition.current || event.nativeEvent.isComposing || event.keyCode === 229) return;
        if (event.key === 'Escape') { event.preventDefault(); cancel(); }
        if (!total) return;
        if (event.key === 'ArrowUp' || event.key === 'ArrowDown') {
          event.preventDefault();
          const next = (active + total + (event.key === 'ArrowUp' ? -1 : 1)) % total;
          setIndex(next);
          popup.current?.children[next]?.scrollIntoView({ block: 'nearest' });
        }
        if (event.key === 'Enter' || event.key === 'Tab') { event.preventDefault(); options[active]?.choose(); }
      }} />
    {anchor && total > 0 && createPortal(<div ref={popup} className="autocomplete" role="listbox" aria-label={`${entityLabel} 후보`} style={{ left: anchor.x, top: anchor.y }}>
      {options.map((option, i) => <button key={option.key} role="option" aria-selected={i === active} className={i === active ? 'active' : ''}
        onMouseDown={event => event.preventDefault()} onMouseEnter={() => setIndex(i)} onClick={option.choose}>
        {option.icon}<span>{option.label}</span>
      </button>)}
    </div>, document.body)}
  </>;
}
