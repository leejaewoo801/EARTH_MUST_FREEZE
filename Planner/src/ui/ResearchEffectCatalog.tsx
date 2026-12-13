import { useState } from 'react';
import { Check, Pencil, Plus, Trash2, X } from 'lucide-react';
import { removeResearchEffect, saveResearchEffect } from '../model/catalog';
import type { Project, ResearchEffect } from '../model/schema';
import { confirmAction } from '../platform';
import { errorText, Field, IconButton, useEditor } from './common';
import type { Report } from './common';

export function ResearchEffectCatalog({ project, report }: { project: Project; report: Report }) {
  const update = useEditor(state => state.update);
  const [name, setName] = useState('');
  const [unit, setUnit] = useState('%');
  const [editing, setEditing] = useState<ResearchEffect | null>(null);
  const effects = project.catalog.researchEffects;
  const counts = new Map<string, number>();
  // 여러 단계에서 한 효과를 쓰더라도 연결된 연구는 한 번만 센다.
  for (const row of project.research) {
    const used = new Set(row.levels.flatMap(level => level.effects.map(effect => effect.type)));
    for (const id of used) counts.set(id, (counts.get(id) ?? 0) + 1);
  }

  async function save(draft?: ResearchEffect) {
    try {
      if (draft) {
        const previous = effects.find(effect => effect.id === draft.id);
        const count = counts.get(draft.id) ?? 0;
        if (previous && count && previous.unit !== draft.unit.trim() &&
          !await confirmAction(`“${previous.label}”의 단위를 변경할까요? 연구 ${count}개의 화면에 표시된 숫자는 그대로 유지됩니다.`)) return;
        update(current => saveResearchEffect(current, draft.label, draft.unit, draft.id));
        setEditing(null);
      } else {
        update(current => saveResearchEffect(current, name, unit));
        setName('');
        setUnit('%');
      }
    } catch (error) { report(errorText(error), true); }
  }

  async function remove(effect: ResearchEffect, count: number) {
    try {
      if (count && !await confirmAction(`“${effect.label}” 효과를 삭제할까요? 연결된 연구 ${count}개의 모든 레벨에서 이 효과와 설정값이 삭제됩니다.`)) return;
      update(current => removeResearchEffect(current, effect.id));
    } catch (error) { report(errorText(error), true); }
  }

  return <section className="analysis-card">
    <h2>연구 효과</h2>
    <form className="analysis-form" onSubmit={event => { event.preventDefault(); void save(); }}>
      <Field label="새 효과 이름"><input value={name} onChange={event => setName(event.target.value)} placeholder="예) 전력 효율" /></Field>
      <Field label="단위"><input list="effect-units" value={unit} onFocus={event => event.target.select()}
        placeholder="단위 없음" onChange={event => setUnit(event.target.value)} /></Field>
      <datalist id="effect-units">{['%', '개/min', '개', '칸', '초', 'kW'].map(value => <option key={value} value={value} />)}</datalist>
      <button className="primary" type="submit" disabled={!name.trim()}><Plus size={15} />효과 추가</button>
    </form>
    <p className="muted">단위를 선택하거나 직접 입력하세요. %는 0보다 큰 비율, 개/min은 양의 정수로 입력합니다. 다른 단위는 소수도 허용하며 Lv.0에서는 0을 입력할 수 있습니다.</p>
    <div className="catalog-table-scroll">
      <table className="results-table effect-catalog" aria-label="연구 효과 목록">
        <thead><tr><th>효과 이름</th><th>단위</th><th>사용 연구 수</th><th>편집</th></tr></thead>
        <tbody>{effects.map(effect => {
          const draft = editing?.id === effect.id ? editing : null;
          const count = counts.get(effect.id) ?? 0;
          return <tr key={effect.id} onKeyDown={event => {
            if (!draft || event.nativeEvent.isComposing || event.keyCode === 229 || !(event.target instanceof HTMLInputElement)) return;
            if (event.key === 'Enter') { event.preventDefault(); void save(draft); }
            if (event.key === 'Escape') { event.stopPropagation(); setEditing(null); }
          }}>
            <td>{draft ? <input autoFocus aria-label="효과 이름 수정" value={draft.label} onFocus={event => event.target.select()}
              onChange={event => setEditing({ ...draft, label: event.target.value })} /> : effect.label}</td>
            <td>{draft ? <input list="effect-units" aria-label="효과 단위 수정" value={draft.unit} placeholder="단위 없음"
              onChange={event => setEditing({ ...draft, unit: event.target.value })} /> : effect.unit || '—'}</td>
            <td className="metric">{count}</td>
            <td>{draft ? <>
              <IconButton label="연구 효과 저장" onClick={() => void save(draft)}><Check size={16} /></IconButton>
              <IconButton label="연구 효과 수정 취소" onClick={() => setEditing(null)}><X size={16} /></IconButton>
            </> : <>
              <IconButton label={`${effect.label} 효과 수정`} onClick={() => setEditing(effect)}><Pencil size={15} /></IconButton>
              <IconButton label={`${effect.label} 효과 삭제`} onClick={() => void remove(effect, count)}><Trash2 size={15} /></IconButton>
            </>}</td>
          </tr>;
        })}</tbody>
      </table>
    </div>
    {!effects.length && <p className="muted">등록된 연구 효과가 없습니다. 위에서 첫 효과를 추가하세요.</p>}
  </section>;
}
