import { useEffect, useRef, useState } from 'react';
import { ArrowDown, ArrowUp, Plus, Trash2, X } from 'lucide-react';
import { makeEntity } from '../model/editor';
import { byName } from '../model/entityOptions';
import { blockedPrerequisites, conditionLabels, methods, moveRow, newCondition, newObjective, removeObjective } from '../model/mainGoals';
import type { Chapter, Condition, Objective } from '../model/mainGoals';
import { tierCode } from '../model/milestones';
import type { CodeTemplates } from '../model/preferences';
import type { Project } from '../model/schema';
import { errorText, Field, IconButton, Modal } from './common';

type Option = { id: string; name: string; code?: string };
function TargetSelect({ label, rows, value, change, empty = '등록된 항목 없음' }: {
  label: string; rows: Option[]; value: string; change: (value: string) => void; empty?: string;
}) {
  return <Field label={label}><select aria-label={label} value={value} onChange={e => change(e.target.value)}>
    <option value="" disabled>{rows.length ? '선택하세요' : empty}</option>
    {value && !rows.some(row => row.id === value) && <option value={value} disabled>재선택 필요</option>}
    {rows.map(row => <option key={row.id} value={row.id}>{row.name}{row.code && ' · ' + row.code}</option>)}
  </select></Field>;
}

function ConditionFields({ project, value: c, change }: {
  project: Project; value: Condition; change: (next: Condition) => void;
}) {
  const research = c.type === 'research' ? project.research.find(row => row.id === c.researchId) : undefined;
  const buildings = byName(project.buildings);
  return <>
    <Field label="달성 조건"><select aria-label="달성 조건" value={c.type} onChange={e => change(newCondition(e.target.value as Condition['type']))}>
      {Object.entries(conditionLabels).map(([id, label]) => <option key={id} value={id}>{label}</option>)}
    </select></Field>
    {'itemId' in c && <TargetSelect label="아이템" rows={byName(project.items)} value={c.itemId} change={itemId => change({ ...c, itemId })} />}
    {'buildingId' in c && <TargetSelect label="건물" rows={buildings} value={c.buildingId}
      change={buildingId => change(c.type === 'recipe' ? { ...c, buildingId, recipeId: '' } : { ...c, buildingId })} />}
    {'amount' in c && <Field label="요구 수량"><input type="number" min="1" step="1" value={Number.isNaN(c.amount) ? '' : c.amount}
      onChange={e => change({ ...c, amount: e.target.valueAsNumber })} /></Field>}
    {c.type === 'produce' && <Field label="생산 방식"><select aria-label="생산 방식" value={c.method} onChange={e => change({ ...c, method: e.target.value as keyof typeof methods })}>
      {Object.entries(methods).map(([id, label]) => <option key={id} value={id}>{label}</option>)}
    </select></Field>}
    {c.type === 'recipe' && <TargetSelect label="제작법" rows={byName(project.recipes.filter(r => r.buildingId === c.buildingId))}
      empty={c.buildingId ? '해당 건물의 제작법 없음' : '건물을 먼저 선택하세요'} value={c.recipeId} change={recipeId => change({ ...c, recipeId })} />}
    {c.type === 'connect' && <>
      <TargetSelect label="출발 건물" rows={buildings} value={c.fromBuildingId} change={fromBuildingId => change({ ...c, fromBuildingId })} />
      <TargetSelect label="도착 건물" rows={buildings} value={c.toBuildingId} change={toBuildingId => change({ ...c, toBuildingId })} />
    </>}
    {c.type === 'milestone' && <TargetSelect label="마일스톤" value={c.milestoneId} change={milestoneId => change({ ...c, milestoneId })}
      rows={[...project.milestones].sort((a, b) => a.tier - b.tier || (a.subTier ?? 0) - (b.subTier ?? 0))
        .map(row => ({ id: row.id, name: tierCode(row) + ' · ' + row.name }))} />}
    {c.type === 'research' && <>
      <TargetSelect label="연구 분야" rows={byName(project.research)} value={c.researchId} change={researchId => change({ ...c, researchId, level: 1 })} />
      <TargetSelect label="요구 레벨" rows={research?.levels.slice(1).map(l => ({ id: String(l.level), name: 'Lv.' + l.level })) ?? []}
        value={research?.levels.some(l => l.level === c.level) ? String(c.level) : ''}
        empty={research ? '완료 가능한 레벨 없음' : '연구를 먼저 선택하세요'} change={level => change({ ...c, level: Number(level) })} />
    </>}
    {'regionId' in c && <Field label="지역 ID"><input value={c.regionId} onChange={e => change({ ...c, regionId: e.target.value })} /></Field>}
    {c.type === 'event' && <>
      <Field label="사용자 지정 이벤트 ID"><input value={c.eventId} onChange={e => change({ ...c, eventId: e.target.value })} /></Field>
      <Field label="이벤트 설명"><input value={c.description} onChange={e => change({ ...c, description: e.target.value })} /></Field>
    </>}
  </>;
}

function ObjectiveEditor({ project, rows, goal, change }: {
  project: Project; rows: Objective[]; goal: Objective; change: (patch: Partial<Objective>) => void;
}) {
  const blocked = blockedPrerequisites(rows, goal.id);
  const conditions = goal.conditions;
  const lastCondition = useRef<HTMLDivElement>(null);
  const adding = useRef(false);
  useEffect(() => {
    if (adding.current) lastCondition.current?.querySelector('select')?.focus();
    adding.current = false;
  }, [conditions.length]);
  return <section className="level-detail">
    <h3>세부 목표 설정 <span>{goal.code}</span></h3>
    <div className="level-columns">
      <div className="level-cost">
        <div className="modal-grid">
          <Field label="목표 이름"><input value={goal.name} onChange={e => change({ name: e.target.value })} /></Field>
          <Field label="세부 목표 ID"><input value={goal.code} onChange={e => change({ code: e.target.value })} /></Field>
        </div>
        <Field label="목표 설명"><textarea rows={2} value={goal.description} onChange={e => change({ description: e.target.value })} /></Field>
        <Field label="플레이어 안내 문구"><textarea rows={2} value={goal.guidance} onChange={e => change({ guidance: e.target.value })} /></Field>
      </div>
      <div className="level-cost">
        <div className="objective-flags">
          <label className="check-field"><input type="checkbox" checked={goal.required} onChange={e => change({ required: e.target.checked })} />필수 목표</label>
          <label className="check-field"><input type="checkbox" checked={goal.tutorial} onChange={e => change({ tutorial: e.target.checked })} />목표 튜토리얼</label>
          <label className="check-field"><input type="checkbox" checked={goal.retroactive} onChange={e => change({ retroactive: e.target.checked })} />소급 인정</label>
        </div>
        <small className="muted">소급 인정을 켜면 목표 활성화 이전의 달성 기록도 인정합니다.</small>
        <fieldset><legend>선행 목표 · 복수 선택</legend>
          <div className="objective-priors">
            {rows.length === 1 && <small className="muted">세부 목표를 추가하면 선택할 수 있습니다.</small>}
            {rows.filter(row => row !== goal).map(row => <label className="check-field" key={row.id}>
              <input type="checkbox" checked={goal.prerequisites.includes(row.id)} disabled={blocked.has(row.id)}
                onChange={e => change({ prerequisites: e.target.checked ? [...goal.prerequisites, row.id] : goal.prerequisites.filter(id => id !== row.id) })} />
              {row.code} · {row.name || '이름 미입력'}{blocked.has(row.id) && ' (순환)'}
            </label>)}
          </div>
          <small className="muted">선택한 목표를 모두 완료해야 합니다. 비워 두면 독립적으로 시작합니다.</small>
        </fieldset>
      </div>
    </div>
    <section className="research-levels condition-list">
      <div className="level-actions">
        <h3>달성 조건</h3><span className="label-tag">{conditions.length}개</span>
        <select aria-label="조건 충족 방식" value={goal.mode} onChange={e => change({ mode: e.target.value as Objective['mode'] })}>
          <option value="AND">AND · 모두 충족</option><option value="OR">OR · 하나 이상 충족</option>
        </select>
        <button type="button" className="secondary" onClick={() => {
          adding.current = true; change({ conditions: [...conditions, newCondition('produce')] });
        }}><Plus size={14} />조건 추가</button>
      </div>
      {conditions.map((c, i) => <div className={'condition-row condition-' + c.type} key={i} ref={i === conditions.length - 1 ? lastCondition : undefined}>
        <ConditionFields project={project} value={c} change={next => change({ conditions: conditions.map((item, j) => i === j ? next : item) })} />
        <IconButton label={i + 1 + '번째 조건 삭제'} onClick={() => change({ conditions: conditions.filter((_, j) => i !== j) })}><X size={15} /></IconButton>
      </div>)}
      {!conditions.length && <small className="muted">이 목표를 달성하기 위한 조건을 추가하세요.</small>}
      {conditions.some(c => c.type === 'produce') && <small className="muted">아이템 생산은 생산량만 집계하며 아이템을 소비하지 않습니다.</small>}
    </section>
  </section>;
}

export function MainGoalDialog({ project, editing, templates, save, close }: {
  project: Project; editing?: Chapter; templates?: CodeTemplates; save: (row: Chapter) => void; close: () => void;
}) {
  const [chapter, setChapter] = useState(() => editing ?? makeEntity(project, 'mainGoal', '', templates));
  const [selected, select] = useState(0);
  const [error, setError] = useState('');
  const active = useRef<HTMLTableRowElement>(null);
  const rows = chapter.objectives;
  const goal = rows[selected];
  useEffect(() => { active.current?.scrollIntoView({ block: 'nearest' }); }, [selected, goal?.id]);
  function replaceRows(objectives: Objective[], index: number) {
    setChapter({ ...chapter, objectives });
    select(index);
    setError('');
  }
  function submit() {
    try {
      save(chapter);
      close();
    } catch (cause) {
      const message = errorText(cause);
      const match = /^(\d+)번째 세부 목표/.exec(message);
      if (match) select(Number(match[1]) - 1);
      setError(message);
    }
  }
  return <Modal title={editing ? '메인 목표 상세 설정' : '새 메인 목표'} close={close}>
    <form noValidate className="research-form goal-form chapter-form" onSubmit={e => { e.preventDefault(); submit(); }} onChange={() => setError('')}>
      <div className="modal-content">
        <div className="research-common">
          <Field label="챕터 이름"><input data-initial-focus value={chapter.name} onChange={e => setChapter({ ...chapter, name: e.target.value })} /></Field>
          <Field label="메인 목표 ID"><input value={chapter.code} onChange={e => setChapter({ ...chapter, code: e.target.value })} /></Field>
          <Field label="챕터 번호"><input type="number" min="0" value={Number.isNaN(chapter.chapterNumber) ? '' : chapter.chapterNumber}
            onChange={e => setChapter({ ...chapter, chapterNumber: e.target.valueAsNumber })} /></Field>
          <label className="check-field"><input type="checkbox" checked={chapter.tutorial} onChange={e => setChapter({ ...chapter, tutorial: e.target.checked })} />챕터 튜토리얼</label>
          <div className="modal-wide"><Field label="챕터 설명"><textarea rows={2} value={chapter.description} onChange={e => setChapter({ ...chapter, description: e.target.value })} /></Field></div>
        </div>
        <section className="research-levels">
          <div className="level-actions">
            <h3>세부 목표</h3><span className="label-tag">{rows.length}개</span>
            <IconButton label="세부 목표 위로" disabled={!selected} onClick={() => replaceRows(moveRow(rows, selected, -1), selected - 1)}><ArrowUp size={16} /></IconButton>
            <IconButton label="세부 목표 아래로" disabled={selected >= rows.length - 1} onClick={() => replaceRows(moveRow(rows, selected, 1), selected + 1)}><ArrowDown size={16} /></IconButton>
            <button className="secondary" type="button" onClick={() => replaceRows([...rows, newObjective(rows)], rows.length)}><Plus size={14} />세부 목표 추가</button>
            <button className="secondary danger" type="button" disabled={!goal} onClick={() => {
              if (goal) replaceRows(removeObjective(rows, goal.id), Math.max(0, Math.min(selected, rows.length - 2)));
            }}><Trash2 size={14} />세부 목표 삭제</button>
          </div>
          {!goal ? <p className="muted">챕터를 먼저 저장하거나 세부 목표를 추가하세요.</p> :
            <div className="level-scroll"><table className="level-table" aria-label="세부 목표 목록">
              <thead><tr><th>순서</th><th>세부 목표 ID</th><th>목표 이름</th><th>선행 목표</th><th>달성 조건</th><th>구분</th></tr></thead>
              <tbody>{rows.map((row, i) => {
                const priors = rows.filter(r => row.prerequisites.includes(r.id)).map(r => r.name || r.code).join(', ');
                return <tr key={row.id} aria-current={i === selected} ref={i === selected ? active : undefined} onClick={() => select(i)}>
                  <td>{i + 1}</td><td><button type="button" aria-pressed={i === selected}>{row.code || 'ID 입력'}</button></td>
                  <td><span title={row.name}>{row.name || '이름 입력'}</span></td><td><span title={priors}>{priors || '없음'}</span></td>
                  <td>{row.mode} · {row.conditions.length}개</td><td>{row.required ? '필수' : '선택'}</td>
                </tr>;
              })}</tbody>
            </table></div>}
        </section>
        {goal && <ObjectiveEditor key={goal.id} project={project} rows={rows} goal={goal}
          change={patch => replaceRows(rows.map(row => row === goal ? { ...goal, ...patch } : row), selected)} />}
      </div>
      <footer className="modal-actions">
        {error && <p className="modal-error" role="alert">{error}</p>}
        <button className="secondary" type="button" onClick={close}>취소</button>
        <button className="primary" type="submit" disabled={!chapter.name.trim() || !chapter.code.trim()}>{editing ? '챕터 저장' : '챕터 만들기'}</button>
      </footer>
    </form>
  </Modal>;
}
