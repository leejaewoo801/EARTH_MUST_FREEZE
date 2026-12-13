import { useState } from 'react';
import { Check, Plus } from 'lucide-react';
import { addSubTier, addUnlockTier, editUnlockTier } from '../model/catalog';
import { nextSubTier, tierCode } from '../model/milestones';
import type { Milestone, Project } from '../model/schema';
import { errorText, Field, Modal, safeNumber, useEditor } from './common';
import { quantities, QuantityFields } from './QuantityFields';
import type { DraftQuantity } from './QuantityFields';

export type UnlockTier = Pick<Milestone, 'tier' | 'name' | 'requirements' | 'subTier'> & { id: string | null };
type FormProps = { project: Project } & (
  { nextTier: number; editing?: undefined; parent?: undefined } |
  { editing: UnlockTier; close: () => void; parent?: undefined } |
  { parent: UnlockTier; close: () => void; editing?: undefined }
);

export function UnlockTierForm(props: FormProps) {
  const { project, editing, parent } = props;
  const minor = Boolean(parent || editing?.subTier);
  const title = parent ? `T${parent.tier}-${nextSubTier(project.milestones, parent.tier)} 소규모 마일스톤 추가`
    : editing ? `${tierCode(editing)} ${minor ? '소규모 마일스톤' : '해금 티어'} 편집` : '';
  const update = useEditor(state => state.update);
  const [name, setName] = useState(editing?.name ?? '');
  const [number, setNumber] = useState('');
  const [rows, setRows] = useState<DraftQuantity[]>(() =>
    editing?.requirements.map(row => ({ itemId: row.itemId, amount: String(row.amount) })) ?? []);
  const [error, setError] = useState('');

  function submit() {
    try {
      const requirements = quantities(rows);
      if (props.parent) {
        update(current => addSubTier(current, props.parent.id, name, requirements));
        props.close();
      } else if (props.editing) {
        update(current => editUnlockTier(current, props.editing.id, name, requirements));
        props.close();
      } else {
        const tier = number.trim() ? safeNumber(number, true) : props.nextTier;
        update(current => addUnlockTier(current, name, tier, requirements));
        setName('');
        setNumber('');
        setRows([]);
        setError('');
      }
    } catch (cause) { setError(errorText(cause)); }
  }

  const form = <form className="tier-form" onSubmit={event => { event.preventDefault(); submit(); }}
    onChange={() => setError('')}>
    <div className={title ? 'modal-content' : 'tier-fields'}>
      {parent && <p className="muted">상위 티어　{tierCode(parent)} · {parent.name}</p>}
      <Field label={minor ? '소규모 마일스톤 이름' : editing ? '해금 티어 이름' : '새 해금 티어 이름'}>
        <input data-initial-focus value={name} onChange={event => setName(event.target.value)} />
      </Field>
      {'nextTier' in props && <Field label="티어 번호"><input inputMode="numeric" aria-label="새 해금 티어 번호"
        placeholder={String(props.nextTier)} value={number} onChange={event => setNumber(event.target.value)} /></Field>}
      {editing?.id === null ? <p className="muted">T0은 시작할 때 자동으로 해금됩니다.</p>
        : <QuantityFields project={project} label="필요 아이템" rows={rows} change={next => { setRows(next); setError(''); }} />}
    </div>
    <footer className={title ? 'modal-actions' : 'tier-actions'}>
      {error && <p role="alert" className="modal-error">{error}</p>}
      {'close' in props && <button type="button" className="secondary" onClick={props.close}>취소</button>}
      <button type="submit" className="primary" disabled={!name.trim()}>
        {editing ? <><Check size={15} /> {minor ? '마일스톤 저장' : '해금 티어 저장'}</>
          : <><Plus size={15} /> {minor ? '마일스톤 추가' : '티어 추가'}</>}
      </button>
    </footer>
  </form>;
  return 'close' in props ? <Modal title={title} close={props.close}>{form}</Modal> : form;
}
