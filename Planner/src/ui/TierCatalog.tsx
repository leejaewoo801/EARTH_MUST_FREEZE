import { Fragment, useCallback, useEffect, useState } from 'react';
import { ChevronDown, ChevronRight, Pencil, Plus, Trash2 } from 'lucide-react';
import { removeEntities } from '../model/editor';
import { compareNames } from '../model/entityOptions';
import { nextSubTier, tierCode } from '../model/milestones';
import type { Milestone, Project } from '../model/schema';
import { IconButton } from './common';
import { UnlockTierForm } from './UnlockTierForm';
import type { UnlockTier } from './UnlockTierForm';

export function TierCatalog({ project, remove, selectedTier, selectTier }: {
  project: Project; remove: (change: (current: Project) => Project, question: string) => Promise<void>;
  selectedTier?: Milestone; selectTier: (id: string) => void;
}) {
  const [expanded, setExpanded] = useState(new Set<string | null>());
  const selectedRow = useCallback((row: HTMLTableRowElement | null) => row?.scrollIntoView({ block: 'nearest' }), []);
  // 분석 결과 또는 선행 마일스톤에서 이동한 하위 티어도 바로 찾을 수 있도록 펼친다.
  useEffect(() => {
    if (!selectedTier?.subTier) return;
    const parent = selectedTier.parentId ?? null;
    setExpanded(current => current.has(parent) ? current : new Set(current).add(parent));
  }, [selectedTier?.id, selectedTier?.parentId, selectedTier?.subTier]);
  const [editing, setEditing] = useState<UnlockTier>();
  const [addingUnder, setAddingUnder] = useState<UnlockTier>();
  const tiers: UnlockTier[] = [{ id: null, tier: 0, name: project.catalog.initialTierName, requirements: [] }];
  const children = new Map<string | null, Milestone[]>();
  for (const row of project.milestones) {
    if (!row.subTier) { tiers.push(row); continue; }
    const key = row.parentId ?? null;
    const group = children.get(key) ?? [];
    group.push(row);
    children.set(key, group);
  }
  tiers.sort((a, b) => a.tier - b.tier || compareNames(a.name, b.name));
  for (const group of children.values()) group.sort((a, b) => a.subTier! - b.subTier!);
  const itemNames = new Map(project.items.map(item => [item.id, item.name]));
  const toggle = (id: string | null) => {
    if (id !== null) selectTier(id);
    const next = new Set(expanded);
    if (next.has(id)) next.delete(id);
    else next.add(id);
    setExpanded(next);
  };
  const renderRow = (row: UnlockTier) => {
    const { id, name, requirements, subTier } = row;
    const code = tierCode(row);
    const count = children.get(id)?.length ?? 0;
    const message = count ? `하위 마일스톤 ${count}개도 함께 삭제합니다. ` : '';
    const active = selectedTier?.id === id;
    return <tr key={id ?? ''} ref={active ? selectedRow : undefined} aria-current={active}
      className={subTier ? 'minor-tier' : expanded.has(id) ? 'expanded-tier' : ''}>
      <td className="metric">{code}</td>
      <td>{subTier && id ? <button className="tier-toggle" onClick={() => selectTier(id)}>{name}</button>
        : <button className="tier-toggle" aria-expanded={expanded.has(id)} aria-label={name} onClick={() => toggle(id)}>
        {expanded.has(id) ? <ChevronDown size={15} /> : <ChevronRight size={15} />}
        <span>{name}</span>{count > 0 && <small className="label-tag">{count}</small>}
      </button>}</td>
      <td>{requirements.length ? <div className="tier-requirements">
        {requirements.map(({ itemId, amount }, index) => <span key={index}>
          {itemNames.get(itemId) ?? `누락 · ${itemId}`} <strong>× {amount}</strong>
        </span>)}
      </div> : <span className="muted">{id === null ? '시작 시 자동 해금' : subTier ? '티어 진입 시 자동 해금' : '없음'}</span>}</td>
      <td>
        <IconButton label={`${code} · ${name} 편집`} onClick={() => setEditing(row)}><Pencil size={15} /></IconButton>
        {id !== null && <IconButton label={`${name} ${subTier ? '소규모 마일스톤' : '해금 티어'} 삭제`}
          onClick={() => void remove(current => removeEntities(current, 'milestone', new Set([id])),
            `“${name}”을(를) 삭제할까요? ${message}연결된 해금과 연구 가능 티어는 T0으로 바뀌며 선행 조건에서도 제거됩니다.`)}>
          <Trash2 size={15} /></IconButton>}
      </td>
    </tr>;
  };
  return <section className="analysis-card">
    <h2>해금 티어</h2>
    <p className="muted">상위 티어 이름을 눌러 소규모 마일스톤을 펼치거나 추가하세요. 티어 이름을 선택하면 우측 속성에서 설명과 선행 조건을 편집할 수 있습니다.</p>
    <UnlockTierForm project={project} nextTier={tiers.at(-1)!.tier + 1} />
    <div className="analysis-table-wrap">
      <table className="results-table tier-table" aria-label="해금 티어 목록">
        <thead><tr><th>티어</th><th>이름</th><th>해금에 필요한 아이템</th><th>편집</th></tr></thead>
        <tbody>{tiers.map(tier => <Fragment key={tier.id ?? ''}>
          {renderRow(tier)}
          {expanded.has(tier.id) && <>
            {children.get(tier.id)?.map(renderRow)}
            <tr className="minor-tier minor-add"><td className="metric">{tierCode(tier)}-{nextSubTier(project.milestones, tier.tier)}</td>
              <td colSpan={3}><button onClick={() => setAddingUnder(tier)}><Plus size={14} />소규모 마일스톤 추가</button></td>
            </tr>
          </>}
        </Fragment>)}</tbody>
      </table>
    </div>
    {editing && <UnlockTierForm project={project} editing={editing} close={() => setEditing(undefined)} />}
    {addingUnder && <UnlockTierForm project={project} parent={addingUnder} close={() => setAddingUnder(undefined)} />}
  </section>;
}
