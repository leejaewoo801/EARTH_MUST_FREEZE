import { useState } from 'react';
import { categoryOptions } from '../model/catalog';
import { findEntity, makeEntity, newRecipeName } from '../model/editor';
import { buildingArea, byName, invalidBuildingSize, parseSlots, readBuildingSize } from '../model/entityOptions';
import type { CodeTemplates } from '../model/preferences';
import { labels } from '../model/schema';
import type { Entities, Project, SheetType } from '../model/schema';
import { CategorySelect, UnlockSelect } from './CatalogSelects';
import { errorText, Field, Modal, safeName, safeNumber } from './common';
import { quantities, QuantityFields } from './QuantityFields';
import type { DraftQuantity } from './QuantityFields';

type SimpleType = Exclude<SheetType, 'research' | 'mainGoal' | 'subGoal'>;
type Row = Entities[SimpleType];

export function EntityCreateDialog({ project, type, templates, insert, close, initialName = '' }: {
  project: Project; type: SimpleType; templates: CodeTemplates; insert: (row: Row) => void; close: () => void; initialName?: string;
}) {
  const [row, setRow] = useState<Row>(() => makeEntity(project, type, initialName, templates));
  const [inputSlots, setInputSlots] = useState('');
  const [outputSlots, setOutputSlots] = useState('');
  const [x, setX] = useState('sizeX' in row ? String(row.sizeX) : '');
  const [z, setZ] = useState('sizeZ' in row ? String(row.sizeZ) : '');
  const sizeX = readBuildingSize(x);
  const sizeZ = readBuildingSize(z);
  const [numericValue, setNumericValue] = useState('1');
  const [inputs, setInputs] = useState<DraftQuantity[]>([]);
  const [outputs, setOutputs] = useState<DraftQuantity[]>([]);
  const [requirements, setRequirements] = useState<DraftQuantity[]>([]);
  const [error, setError] = useState('');
  const label = labels[type];
  const firstOutput = outputs[0] && findEntity(project, 'item', outputs[0].itemId);
  const building = 'buildingId' in row && row.buildingId ? findEntity(project, 'building', row.buildingId) : undefined;
  const canSubmit = (type === 'recipe' || Boolean(row.name.trim())) &&
    Boolean(row.code.trim()) && (type !== 'building' || Boolean(inputSlots.trim() && outputSlots.trim()));

  function submit() {
    if (!canSubmit) return;
    try {
      let next: Row = row;
      if ('productionTime' in row) {
        const recipeOutputs = quantities(outputs);
        next = { ...row, name: newRecipeName(project, row.name, recipeOutputs), productionTime: safeNumber(numericValue), inputs: quantities(inputs), outputs: recipeOutputs };
      } else {
        next = { ...row, name: safeName(row.name) };
      }
      if ('inputSlots' in next) {
        if (!sizeX || !sizeZ) throw new Error(invalidBuildingSize);
        next = { ...next, sizeX, sizeZ, inputSlots: parseSlots(inputSlots), outputSlots: parseSlots(outputSlots) };
      }
      if ('requirements' in next) next = { ...next, requirements: quantities(requirements) };
      insert(next);
      close();
    } catch (error) { setError(errorText(error)); }
  }

  return <Modal title={`새 ${label}`} close={close}>
    <form onSubmit={event => { event.preventDefault(); submit(); }}>
      <div className="modal-content modal-grid">
        <Field label={`새 ${label} 이름`}><input data-initial-focus value={row.name} onChange={event => setRow({ ...row, name: event.target.value })}
          placeholder={type === 'recipe' ? firstOutput?.name ?? '첫 번째 출력 아이템 이름 사용' : undefined} /></Field>
        <Field label={`새 ${label} 아이디`}><input value={row.code} onChange={event => setRow({ ...row, code: event.target.value })} /></Field>
        <Field label="분류">
          <CategorySelect type={type} options={categoryOptions(project, type)} value={row.category} change={category => setRow({ ...row, category })} />
        </Field>
        <Field label="해금 티어"><UnlockSelect creating project={project} value={row.unlockTierId} change={unlockTierId => setRow({ ...row, unlockTierId })} /></Field>
        {'tags' in row && <>
          <Field label="아이콘"><input value={row.icon ?? ''} onChange={event => setRow({ ...row, icon: event.target.value || undefined })} /></Field>
          <Field label="태그"><input placeholder="쉼표로 구분" onChange={event => setRow({ ...row, tags: event.target.value.split(',').map(tag => tag.trim()).filter(Boolean) })} /></Field>
          <label className="check-field"><input type="checkbox" checked={row.raw} onChange={event => setRow({ ...row, raw: event.target.checked })} /> 직접 획득 가능</label>
        </>}
        {'inputSlots' in row && <>
          <div className="modal-wide modal-grid three-columns">
            <Field label="크기 X"><input aria-label="새 건물 크기 X" inputMode="numeric" value={x} onChange={event => setX(event.target.value)} /></Field>
            <Field label="크기 Z"><input aria-label="새 건물 크기 Z" inputMode="numeric" value={z} onChange={event => setZ(event.target.value)} /></Field>
            <Field label="점유 면적"><output className="building-area">{sizeX && sizeZ ? `${buildingArea(sizeX, sizeZ)}칸` : '—'}</output></Field>
          </div>
          <Field label="입력 슬롯"><input aria-label="새 건물 입력 슬롯" inputMode="numeric" value={inputSlots} onChange={event => setInputSlots(event.target.value)} /></Field>
          <Field label="출력 슬롯"><input aria-label="새 건물 출력 슬롯" inputMode="numeric" value={outputSlots} onChange={event => setOutputSlots(event.target.value)} /></Field>
        </>}
        {'productionTime' in row && <>
          <Field label="제작 시간 (초)"><input inputMode="decimal" value={numericValue} onChange={event => setNumericValue(event.target.value)} /></Field>
          <Field label="제작 건물"><select value={row.buildingId ?? ''} onChange={event => setRow({ ...row, buildingId: event.target.value || null })}>
            <option value="">건물 없이 제작</option>
            {byName(project.buildings).map(building => <option key={building.id} value={building.id}>{building.name}</option>)}
          </select></Field>
          <label className="check-field"><input type="checkbox" checked={row.isDefault} onChange={event => setRow({ ...row, isDefault: event.target.checked })} /> 기본 제작법 후보</label>
        </>}
        {'requirements' in row && <div className="modal-wide required-items">
          <QuantityFields project={project} label="건설 재료" rows={requirements} change={setRequirements} />
        </div>}
        {'productionTime' in row && <div className="modal-wide modal-grid recipe-quantities">
          <QuantityFields addFirst project={project} label="입력 재료" rows={inputs} change={setInputs} limit={building?.inputSlots} />
          <QuantityFields addFirst project={project} label="출력 결과물" rows={outputs} change={setOutputs} limit={building?.outputSlots} />
        </div>}
        <div className="modal-wide"><Field label="설명"><textarea rows={2} value={row.description} onChange={event => setRow({ ...row, description: event.target.value })} /></Field></div>
      </div>
      <footer className="modal-actions">
        {error && <p role="alert" className="modal-error">{error}</p>}
        <button className="secondary" type="button" onClick={close}>취소</button>
        <button className="primary" type="submit" disabled={!canSubmit}>{label} 만들기</button>
      </footer>
    </form>
  </Modal>;
}
