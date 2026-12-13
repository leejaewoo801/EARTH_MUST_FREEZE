import { useState } from 'react';
import { X } from 'lucide-react';
import { byName } from '../model/entityOptions';
import type { Project } from '../model/schema';
import { IconButton, safeNumber } from './common';

export type DraftQuantity = { itemId: string; amount: string };
export const quantities = (draft: DraftQuantity[]) => draft.map(row => ({ itemId: row.itemId, amount: safeNumber(row.amount) }));

export function QuantityFields({ project, label, rows, change, limit, addFirst = false, searchable = false }: {
  project: Project; label: string; rows: DraftQuantity[]; change: (rows: DraftQuantity[]) => void; limit?: number; addFirst?: boolean; searchable?: boolean;
}) {
  const [query, setQuery] = useState('');
  const items = byName(project.items);
  const used = new Set(rows.map(row => row.itemId));
  const available = items.filter(item => !used.has(item.id) && `${item.name} ${item.code}`.toLocaleLowerCase().includes(query.trim().toLocaleLowerCase()));
  const atCapacity = limit !== undefined && rows.length >= limit;
  const add = <select aria-label={`${label} 추가`} value="" disabled={atCapacity || !available.length}
    onChange={event => { change([...rows, { itemId: event.target.value, amount: '1' }]); setQuery(''); }}>
    <option value="">{atCapacity ? '슬롯 한도 도달' : available.length ? `+ ${label} 추가` : query ? '검색 결과 없음' : '추가할 아이템 없음'}</option>
    {available.map(item => <option key={item.id} value={item.id}>{item.name}</option>)}
  </select>;
  return <fieldset className="create-quantities">
    <legend>{label}{limit !== undefined && ` (${rows.length} / ${limit})`}</legend>
    {searchable && <input type="search" aria-label={`${label} 검색`} placeholder="아이템 이름 또는 아이디 검색" value={query}
      onChange={event => setQuery(event.target.value)} onKeyDown={event => { if (event.key === 'Enter') event.preventDefault(); }} />}
    {addFirst && add}
    {rows.map((row, index) => <div className="quantity-row" key={index}>
      <select aria-label={label.endsWith('아이템') ? label : `${label} 아이템`} value={row.itemId} onChange={event => change(rows.map((entry, i) => i === index ? { ...entry, itemId: event.target.value } : entry))}>
        {!items.some(item => item.id === row.itemId) && <option value={row.itemId}>누락 · {row.itemId}</option>}
        {items.filter(item => item.id === row.itemId || !used.has(item.id)).map(item => <option key={item.id} value={item.id}>{item.name}</option>)}
      </select>
      <input aria-label={`${label} 수량`} title={`${label} 수량`} placeholder="수량" inputMode="decimal" value={row.amount}
        onChange={event => change(rows.map((entry, i) => i === index ? { ...entry, amount: event.target.value } : entry))} />
      <IconButton label={`${label} 삭제`} onClick={() => change(rows.filter((_, i) => i !== index))}><X size={14} /></IconButton>
    </div>)}
    {!addFirst && add}
  </fieldset>;
}
