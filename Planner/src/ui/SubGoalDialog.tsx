import { useEffect, useRef, useState } from 'react';
import { Plus, Trash2 } from 'lucide-react';
import { makeEntity } from '../model/editor';
import { byName } from '../model/entityOptions';
import { tierCode } from '../model/milestones';
import type { CodeTemplates } from '../model/preferences';
import type { Project, SubGoal } from '../model/schema';
import { draftGoalLevel, facilityCategory, readGoalLevel } from '../model/subGoals';
import type { GoalLevelDraft } from '../model/subGoals';
import { UnlockSelect } from './CatalogSelects';
import { errorText, Field, Modal, safeName } from './common';
import { QuantityFields } from './QuantityFields';

export function FacilitySelect({ project, value, change }: {
  project: Project; value: string | null; change: (id: string | null) => void;
}) {
  const options = byName(project.buildings.filter(building => building.category === facilityCategory));
  return <select aria-label="담당 건물" value={value ?? ''} onChange={event => change(event.target.value || null)}>
    <option value="">미지정</option>
    {value && !options.some(row => row.id === value) && <option value={value} disabled>담당 건물 재선택 필요</option>}
    {options.map(row => <option key={row.id} value={row.id}>{row.name}</option>)}
  </select>;
}

export function RewardSelect({ project, value, change }: {
  project: Project; value: string; change: (id: string) => void;
}) {
  const rewards = byName(project.catalog.subGoalRewards);
  return <select aria-label="보상 종류" value={value} onChange={event => change(event.target.value)}>
    {!rewards.some(row => row.id === value) && <option value={value} disabled>보상 재선택 필요</option>}
    {rewards.map(row => <option key={row.id} value={row.id}>{row.name}</option>)}
  </select>;
}

export function SubGoalDialog({ project, editing, templates, save, close }: {
  project: Project; editing?: SubGoal; templates?: CodeTemplates; save: (goal: SubGoal) => void; close: () => void;
}) {
  const [row, setRow] = useState(() => editing ?? makeEntity(project, 'subGoal', '', templates));
  const [levels, setLevels] = useState(() => row.levels.map(draftGoalLevel));
  const [selected, setSelected] = useState(row.levels.length > 1 ? 1 : 0);
  const [error, setError] = useState('');
  const active = useRef<HTMLTableRowElement>(null);
  useEffect(() => { active.current?.scrollIntoView({ block: 'nearest' }); }, [selected]);
  const level = levels[selected]!;
  const max = levels.length - 1;
  const items = new Map(project.items.map(item => [item.id, item.name]));
  const tiers = new Map(project.milestones.map(tier => [tier.id, tierCode(tier)]));
  const change = (patch: Partial<GoalLevelDraft>) => {
    setError('');
    setLevels(levels.map(entry => entry.level === selected ? { ...entry, ...patch } : entry));
  };
  function append() {
    // 누적 수치만 이어받고 새 단계의 조건과 설명은 독립적으로 작성한다.
    setLevels([...levels, { level: max + 1, name: '', description: '', unlockTierId: null,
      requirements: [], rewardPercent: levels[max]!.rewardPercent }]);
    setSelected(max + 1);
    setError('');
  }
  function submit() {
    try {
      save({ ...row, name: safeName(row.name), levels: levels.map(readGoalLevel) });
      close();
    } catch (cause) {
      const message = errorText(cause);
      const match = /^Lv\.(\d+)/.exec(message);
      if (match && levels[Number(match[1])]) setSelected(Number(match[1]));
      setError(message);
    }
  }
  return <Modal title={editing ? '서브 목표 상세 설정' : '새 서브 목표'} close={close}>
    <form className="research-form goal-form" onSubmit={event => { event.preventDefault(); submit(); }} onChange={() => setError('')}>
      <div className="modal-content">
        <div className="research-common">
          <Field label={editing ? '서브 목표 이름' : '새 서브 목표 이름'}><input data-initial-focus value={row.name} onChange={event => setRow({ ...row, name: event.target.value })} /></Field>
          <Field label={editing ? '서브 목표 아이디' : '새 서브 목표 아이디'}><input value={row.code} onChange={event => setRow({ ...row, code: event.target.value })} /></Field>
          <Field label="담당 건물"><FacilitySelect project={project} value={row.facilityId} change={facilityId => setRow({ ...row, facilityId })} /></Field>
          <Field label="보상 종류"><RewardSelect project={project} value={row.rewardId} change={rewardId => setRow({ ...row, rewardId })} /></Field>
          <div className="modal-wide"><Field label="설명"><textarea rows={2} value={row.description} onChange={event => setRow({ ...row, description: event.target.value })} /></Field></div>
          {!project.buildings.some(b => b.category === facilityCategory) && <p className="modal-wide muted">건물 시트에서 ‘문명 재건 시설’로 분류한 건물을 담당 건물로 선택할 수 있습니다.</p>}
        </div>
        <section className="research-levels">
          <div className="level-actions">
            <h3>레벨별 설정</h3><span className="label-tag">최대 Lv.{max}</span>
            <button className="secondary" type="button" onClick={append}><Plus size={14} />레벨 추가</button>
            <button className="secondary danger" type="button" disabled={!max} onClick={() => {
              setLevels(levels.slice(0, -1)); setSelected(Math.min(selected, max - 1)); setError('');
            }}><Trash2 size={14} />최고 레벨 삭제</button>
          </div>
          <div className="level-scroll">
            <table className="level-table" aria-label="서브 목표 레벨 목록">
              <thead><tr><th>레벨</th><th>단계별 목표 이름</th><th>해금 티어</th><th>요구 아이템</th><th>누적 보상</th></tr></thead>
              <tbody>{levels.map(entry => {
                const summary = entry.requirements.map(item => `${items.get(item.itemId) ?? '누락'} × ${item.amount || '?'}`).join(', ');
                return <tr key={entry.level} ref={entry === level ? active : undefined} aria-current={entry === level} onClick={() => setSelected(entry.level)}>
                  <td><button type="button" aria-pressed={entry === level}>Lv.{entry.level}</button></td>
                  <td><span title={entry.name}>{entry.name || '이름 입력'}</span></td>
                  <td>{!entry.level ? '기본' : entry.unlockTierId ? tiers.get(entry.unlockTierId) ?? '누락' : '미지정'}</td>
                  <td><span title={summary}>{summary || '없음'}</span></td>
                  <td>{entry.rewardPercent.trim() ? entry.rewardPercent + '%' : '값 입력'}</td>
                </tr>;
              })}</tbody>
            </table>
          </div>
        </section>
        <section className="level-detail" key={selected}>
          <h3>Lv.{selected} <span>{selected ? '해당 단계까지의 누적 보상을 입력하세요.' : '초기 상태'}</span></h3>
          <div className="level-columns">
            <div className="level-cost">
              <Field label="단계별 목표 이름"><input value={level.name} onChange={event => change({ name: event.target.value })} /></Field>
              <Field label="누적 보상 수치(%)"><input inputMode="decimal" readOnly={!selected} value={level.rewardPercent}
                onChange={event => change({ rewardPercent: event.target.value })} /></Field>
              <Field label="단계별 설명"><textarea rows={3} value={level.description} onChange={event => change({ description: event.target.value })} /></Field>
            </div>
            <div className="level-cost">
              {selected === 0 ? <p className="muted">Lv.0은 해금 조건과 요구 아이템 없이 누적 보상 0%로 시작합니다.</p> : <>
                <div className="level-unlock">
                  <Field label="해금 티어"><UnlockSelect project={project} creating value={level.unlockTierId} change={unlockTierId => change({ unlockTierId })} /></Field>
                  <button className="secondary" type="button" disabled={!level.unlockTierId} onClick={() => change({ unlockTierId: null })}>조건 해제</button>
                </div>
                <QuantityFields project={project} label="요구 아이템" rows={level.requirements} change={requirements => change({ requirements })} addFirst searchable />
              </>}
            </div>
          </div>
        </section>
      </div>
      <footer className="modal-actions">
        {error && <p role="alert" className="modal-error">{error}</p>}
        <button className="secondary" type="button" onClick={close}>취소</button>
        <button className="primary" type="submit" disabled={!row.name.trim() || !row.code.trim()}>{editing ? '서브 목표 저장' : '서브 목표 만들기'}</button>
      </footer>
    </form>
  </Modal>;
}
