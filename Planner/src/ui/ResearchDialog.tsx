import { useEffect, useMemo, useRef, useState } from 'react';
import { Plus, Trash2, X } from 'lucide-react';
import { categoryOptions } from '../model/catalog';
import { makeEntity } from '../model/editor';
import { byName, compareNames } from '../model/entityOptions';
import { tierCode } from '../model/milestones';
import { findEffect } from '../model/research';
import { appendLevel, draftEffectText, draftLevel, readLevel, removeLastLevel } from '../model/researchDraft';
import type { LevelDraft } from '../model/researchDraft';
import type { CodeTemplates } from '../model/preferences';
import type { Building, Project, Research, ResearchEffect } from '../model/schema';
import { CategorySelect, UnlockSelect } from './CatalogSelects';
import { errorText, Field, IconButton, Modal, safeName } from './common';
import { QuantityFields } from './QuantityFields';

export function ResearchBuildingSelect({ buildings, value, change }: {
  buildings: Building[]; value: string | null; change: (id: string | null) => void;
}) {
  return <select aria-label="담당 연구 건물" value={value ?? ''} onChange={event => change(event.target.value || null)}>
    <option value="">미지정</option>
    {value && !buildings.some(row => row.id === value) && <option value={value}>누락 · {value}</option>}
    {buildings.map(row => <option key={row.id} value={row.id}>{row.name}</option>)}
  </select>;
}

function EffectFields({ row, definitions, change }: {
  row: LevelDraft; definitions: ResearchEffect[]; change: (effects: LevelDraft['effects']) => void;
}) {
  const available = definitions.filter(def => !row.effects.some(effect => effect.type === def.id))
    .sort((a, b) => compareNames(a.label, b.label));
  return <fieldset className="effect-fields">
    <legend>연구 효과</legend>
    {row.effects.map(({ type, value }) => {
      const { label, unit } = findEffect(definitions, type);
      return <div key={type} className="effect-row">
        <label>{label}<input aria-label={label} inputMode={unit === '개/min' ? 'numeric' : 'decimal'} value={value} placeholder="값 입력"
          onChange={event => change(row.effects.map(effect => effect.type === type ? { ...effect, value: event.target.value } : effect))} /></label>
        <span>{unit}</span>
        <IconButton label={`${label} 삭제`} onClick={() => change(row.effects.filter(effect => effect.type !== type))}><X size={14} /></IconButton>
      </div>;
    })}
    <select aria-label="연구 효과 추가" value="" disabled={!available.length}
      onChange={event => change([...row.effects, { type: event.target.value, value: '' }])}>
      <option value="">{available.length ? '+ 연구 효과 추가' : definitions.length ? '모든 효과 추가됨' : '등록된 효과 없음'}</option>
      {available.map(effect => <option key={effect.id} value={effect.id}>{effect.label}</option>)}
    </select>
    <small className="muted">{definitions.length ? '백분율은 기본 성능 대비 최종 비율입니다. 150%는 기본 성능의 1.5배입니다.' : '선택 목록 → 연구 효과에서 효과를 먼저 추가하세요.'}</small>
  </fieldset>;
}

// 사용 중인 효과만 열로 만들고, 선택한 단계의 상세 입력란은 표 아래에 한 번만 표시한다.
function LevelTable({ project, levels, selected, choose }: {
  project: Project; levels: LevelDraft[]; selected: number; choose: (level: number) => void;
}) {
  const active = useRef<HTMLTableRowElement>(null);
  const tiers = useMemo(() => new Map(project.milestones.map(row => [row.id, tierCode(row)])), [project.milestones]);
  const items = useMemo(() => new Map(project.items.map(row => [row.id, row.name])), [project.items]);
  const used = new Set(levels.flatMap(row => row.effects.map(effect => effect.type)));
  const columns = project.catalog.researchEffects.filter(def => used.has(def.id));
  useEffect(() => { active.current?.scrollIntoView({ block: 'nearest' }); }, [selected]);
  return <div className="level-scroll">
    <table className="level-table" aria-label="연구 레벨 목록">
      <thead><tr><th>레벨</th><th>해금 조건</th><th>요구 아이템</th>
        {columns.map(def => <th key={def.id}>{def.label}</th>)}</tr></thead>
      <tbody>{levels.map(row => {
        const summary = row.requirements.map(item => `${items.get(item.itemId) ?? '누락'} × ${item.amount || '?'}`).join(', ');
        return <tr key={row.level} ref={selected === row.level ? active : undefined} aria-current={selected === row.level}
          onClick={() => choose(row.level)}>
          <td><button type="button" aria-pressed={selected === row.level}>Lv.{row.level}</button></td>
          <td>{row.level === 0 ? '기본' : row.unlockTierId ? tiers.get(row.unlockTierId) ?? '누락' : '미지정'}</td>
          <td><span title={summary}>{summary || '없음'}</span></td>
          {columns.map(def => <td key={def.id}>{draftEffectText(row, def)}</td>)}
        </tr>;
      })}</tbody>
    </table>
  </div>;
}

export function ResearchDialog({ project, editing, templates, save, close }: {
  project: Project; editing?: Research; templates?: CodeTemplates; save: (row: Research) => void; close: () => void;
}) {
  // 모든 변경은 임시 상태로 모아 저장 한 번으로 적용한다. 취소 시 원본과 실행 취소 기록은 그대로 남는다.
  const [row, setRow] = useState(() => editing ?? makeEntity(project, 'research', '', templates));
  const definitions = project.catalog.researchEffects;
  const [levels, setLevels] = useState(() => row.levels.map(level => draftLevel(level, definitions)));
  const [selected, setSelected] = useState(row.levels.length > 1 ? 1 : 0);
  const [error, setError] = useState('');
  const buildings = useMemo(() => byName(project.buildings), [project.buildings]);
  const targets = buildings.filter(building => !row.targetBuildingIds.includes(building.id));
  const level = levels[selected]!;
  const max = levels.length - 1;
  const change = (patch: Partial<Omit<LevelDraft, 'level'>>) => {
    setError('');
    setLevels(levels.map(entry => entry.level === selected ? { ...entry, ...patch } : entry));
  };
  function submit() {
    try {
      save({ ...row, name: safeName(row.name), levels: levels.map(level => readLevel(level, definitions)) });
      close();
    } catch (cause) {
      const message = errorText(cause);
      const match = /^Lv\.(\d+)/.exec(message);
      if (match && levels[Number(match[1])]) setSelected(Number(match[1]));
      setError(message);
    }
  }
  return <Modal title={editing ? '연구 상세 설정' : '새 연구'} close={close}>
    <form className="research-form" onSubmit={event => { event.preventDefault(); submit(); }} onChange={() => setError('')}>
      <div className="modal-content">
        <div className="research-common">
          <Field label={editing ? '연구 이름' : '새 연구 이름'}><input data-initial-focus value={row.name} onChange={event => setRow({ ...row, name: event.target.value })} /></Field>
          <Field label={editing ? '연구 아이디' : '새 연구 아이디'}><input value={row.code} onChange={event => setRow({ ...row, code: event.target.value })} /></Field>
          <Field label="분류"><CategorySelect type="research" options={categoryOptions(project, 'research')} value={row.category} change={category => setRow({ ...row, category })} /></Field>
          <Field label="담당 연구 건물"><ResearchBuildingSelect buildings={buildings} value={row.researchBuildingId} change={researchBuildingId => setRow({ ...row, researchBuildingId })} /></Field>
          <div className="research-pair"><Field label="설명"><textarea rows={2} value={row.description} onChange={event => setRow({ ...row, description: event.target.value })} /></Field></div>
          <div className="research-pair">
            <Field label="연구 효과 적용 대상 건물"><select aria-label="적용 대상 건물 추가" value="" disabled={!targets.length}
              onChange={event => setRow({ ...row, targetBuildingIds: [...row.targetBuildingIds, event.target.value] })}>
              <option value="">{targets.length ? '+ 적용 대상 건물 추가' : '추가할 건물 없음'}</option>
              {targets.map(building => <option key={building.id} value={building.id}>{building.name}</option>)}
            </select></Field>
            <div className="research-targets">{row.targetBuildingIds.map(id => {
              const name = buildings.find(entry => entry.id === id)?.name ?? `누락 · ${id}`;
              return <button type="button" key={id} aria-label={`${name} 적용 대상 삭제`}
                onClick={() => setRow({ ...row, targetBuildingIds: row.targetBuildingIds.filter(target => target !== id) })}>{name}<X size={13} /></button>;
            })}</div>
          </div>
        </div>
        <section className="research-levels">
          <div className="level-actions">
            <h3>레벨별 설정</h3><span className="label-tag">최대 Lv.{max}</span>
            <button className="secondary" type="button" onClick={() => { setError(''); setLevels(appendLevel(levels)); setSelected(max + 1); }}>
              <Plus size={14} />레벨 추가</button>
            <button className="secondary danger" type="button" disabled={max === 0} title={`Lv.${max} 삭제`}
              onClick={() => { setError(''); setLevels(removeLastLevel(levels)); setSelected(Math.min(max - 1, selected)); }}>
              <Trash2 size={14} />최고 레벨 삭제</button>
          </div>
          <LevelTable project={project} levels={levels} selected={selected} choose={setSelected} />
        </section>
        <section className="level-detail" key={selected}>
          <h3>Lv.{selected} <span>{selected > 1 ? `Lv.${selected - 1} 완료 후 연구 가능` : selected === 1 ? '첫 연구 단계' : '연구 전 기본 상태'}</span></h3>
          <div className="level-columns">
            <div className="level-cost">
              {selected === 0 ? <p className="muted">기본 효과를 설정하세요. Lv.0에는 해금 조건과 요구 아이템이 없습니다.</p> : <>
                <div className="level-unlock"><Field label="연구 가능 티어">
                  <UnlockSelect project={project} label="연구 가능 티어" value={level.unlockTierId} creating
                    change={unlockTierId => change({ unlockTierId })} />
                </Field>
                <button className="secondary" type="button" disabled={!level.unlockTierId} onClick={() => change({ unlockTierId: null })}>조건 해제</button></div>
                <QuantityFields project={project} searchable addFirst label="요구 아이템" rows={level.requirements} change={requirements => change({ requirements })} />
              </>}
            </div>
            <EffectFields row={level} definitions={definitions} change={effects => change({ effects })} />
          </div>
        </section>
      </div>
      <footer className="modal-actions">
        {error && <p role="alert" className="modal-error">{error}</p>}
        <button className="secondary" type="button" onClick={close}>취소</button>
        <button className="primary" type="submit" disabled={!row.name.trim() || !row.code.trim()}>{editing ? '연구 저장' : '연구 만들기'}</button>
      </footer>
    </form>
  </Modal>;
}
