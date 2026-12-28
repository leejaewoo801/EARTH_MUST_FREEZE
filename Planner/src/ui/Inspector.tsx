import { ArrowRight, ChevronRight, LocateFixed, Plus, Settings2, X } from 'lucide-react';
import { defaultRecipe, editNode, findEntity, saveEntity } from '../model/editor';
import { categoryOptions } from '../model/catalog';
import { tierCode } from '../model/milestones';
import { effectSummary } from '../model/research';
import { FacilitySelect, RewardSelect } from './SubGoalDialog';
import { ResearchBuildingSelect } from './ResearchDialog';
import { inspectBuildingGraph } from '../model/buildingGraph';
import { snapCoordinate } from '../model/diagramGrid';
import { buildingArea, buildingsUsingItem, byName, parseBuildingSize, parseSlots, quantityKinds, recipesUsingItem } from '../model/entityOptions';
import type { DiagramNode, Entities, EntityType, Project, Quantity, Ref } from '../model/schema';
import { labels } from '../model/schema';
import { CategorySelect, DefaultRecipeSelect, UnlockSelect } from './CatalogSelects';
import { errorText, Field, IconButton, KindIcon, safeName, safeNumber, TextEdit, TierBadge, useEditor } from './common';
import type { Report } from './common';

function isBuilding(entity: Entities[EntityType]): entity is Entities['building'] {
  return 'supportedRecipeIds' in entity;
}

function QuantityEditor({ project, label, rows, change, report, limit }: {
  project: Project; label: string; rows: Quantity[]; change: (rows: Quantity[]) => void; report: Report; limit?: number;
}) {
  const items = byName(project.items);
  const available = items.filter(item => !rows.some(row => row.itemId === item.id));
  const kinds = quantityKinds(rows);
  const atCapacity = limit !== undefined && kinds >= limit;
  return <div className="quantity-section">
    <div className="small-label">{label} <span>{limit === undefined ? rows.length : `${kinds} / ${limit}`}</span></div>
    {rows.map((row, index) => <div className="quantity-row" key={`${row.itemId}:${index}`}>
      <select aria-label={label.endsWith('아이템') ? label : `${label} 아이템`} value={row.itemId} onChange={event => change(rows.map((entry, i) => i === index ? { ...entry, itemId: event.target.value } : entry))}>
        {!project.items.some(item => item.id === row.itemId) && <option value={row.itemId}>누락 · {row.itemId}</option>}
        {items.filter(item => item.id === row.itemId || available.includes(item)).map(item => <option key={item.id} value={item.id}>{item.name}</option>)}
      </select>
      <TextEdit value={row.amount} numeric label={`${label} 수량`} commit={value => {
        try { const amount = safeNumber(value); change(rows.map((entry, i) => i === index ? { ...entry, amount } : entry)); }
        catch (error) { report(errorText(error), true); }
      }} />
      <IconButton label={`${label} 삭제`} onClick={() => change(rows.filter((_, i) => i !== index))}><X size={14} /></IconButton>
    </div>)}
    <select aria-label={`${label} 추가`} value="" disabled={atCapacity || !available.length} onChange={event => change([...rows, { itemId: event.target.value, amount: 1 }])}>
      <option value="">{atCapacity ? '슬롯 한도 도달' : available.length ? `+ ${label} 추가` : '추가할 아이템 없음'}</option>
      {available.map(item => <option key={item.id} value={item.id}>{item.name}</option>)}
    </select>
  </div>;
}

export function Inspector({ selection, node, select, locate, place, report, snapNodes, editLevels }: {
  selection: Ref | null; node?: DiagramNode; select: (ref: Ref) => void; locate: (ref: Ref, nodeId?: string) => void; place: (ref: Ref) => void; report: Report;
  snapNodes: boolean; editLevels: (ref: Ref) => void;
}) {
  const project = useEditor(state => state.project);
  const update = useEditor(state => state.update);
  const entity = selection ? findEntity(project, selection.type, selection.id) : undefined;
  if (!selection) return <section className="inspector">
    <header className="panel-heading"><Settings2 size={15} /> 속성</header>
    <div className="empty-panel"><Settings2 size={24} /><p>아이템이나 노드를 선택하세요.</p></div>
  </section>;

  const { type, id } = selection;
  const patch = (values: { [K in EntityType]: Partial<Omit<Entities[K], 'levels'>> }[EntityType]) => {
    try {
      update(current => {
        const row = findEntity(current, type, id);
        return row ? saveEntity(current, type, { ...row, ...values }) : current;
      });
    } catch (error) { report(errorText(error), true); }
  };
  const validate = (action: () => void) => {
    try { action(); } catch (error) { report(errorText(error), true); }
  };
  const producers = type === 'item' ? project.recipes.filter(recipe => recipe.outputs.some(output => output.itemId === id)) : [];
  const consumers = type === 'item' ? recipesUsingItem(project.recipes, id) : [];
  const construction = type === 'item' ? buildingsUsingItem(project.buildings, id) : [];
  const unlocks = type === 'milestone' ? [
    ...project.items.filter(row => row.unlockTierId === id).map(row => ({ type: 'item' as const, ...row })),
    ...project.recipes.filter(row => row.unlockTierId === id).map(row => ({ type: 'recipe' as const, ...row })),
    ...project.buildings.filter(row => row.unlockTierId === id).map(row => ({ type: 'building' as const, ...row })),
    ...project.research.flatMap(row => {
      const levels = row.levels.filter(level => level.unlockTierId === id).map(level => `Lv.${level.level}`);
      return levels.length ? [{ type: 'research' as const, id: row.id, name: `${row.name} · ${levels.join(', ')}` }] : [];
    }),
  ] : [];
  const hasPlacement = project.nodes.some(node => node.referencedEntityId === id && node.entityType === type);
  const ports = node?.entityType === 'building' ? inspectBuildingGraph(project).ports.get(node.id) : undefined;
  const groupId = node?.displaySettings.groupId;
  const nodeFields = node && <div className="inspector-section" key={node.id}>
    <h3>노드 속성</h3>
    <div className="field-pair">
      {(['x', 'y'] as const).map(axis => {
        const label = axis === 'x' ? '노드 X 좌표' : '노드 Y 좌표';
        return <Field key={axis} label={axis === 'x' ? 'X 좌표' : 'Y 좌표'}><TextEdit label={label} numeric
          value={node.position[axis]} commit={value => validate(() => {
            if (!value.trim()) throw new Error('노드 좌표를 입력하세요.');
            const coordinate = Number(value);
            update(current => editNode(current, node.id, { position: { [axis]: snapNodes ? snapCoordinate(coordinate) : coordinate } }));
          })} /></Field>;
      })}
    </div>
    <Field label="소속 그룹"><select aria-label="노드 소속 그룹" value={groupId ?? ''} onChange={event => {
      const value = event.target.value || null;
      validate(() => update(current => editNode(current, node.id, { groupId: value })));
    }}>
      <option value="">그룹 없음</option>
      {groupId && !project.groups.some(group => group.id === groupId) && <option value={groupId}>누락 · {groupId}</option>}
      {byName(project.groups).map(group => <option key={group.id} value={group.id}>{group.name}</option>)}
    </select></Field>
  </div>;

  if (!entity) return <section className="inspector">
    <header className="panel-heading"><Settings2 size={15} /> 속성</header>
    <div className="inspector-scroll">{nodeFields}<div className="empty-panel"><p>연결된 데이터를 찾을 수 없습니다.</p></div></div>
  </section>;

  const recipeBuilding = 'buildingId' in entity && entity.buildingId ? findEntity(project, 'building', entity.buildingId) : undefined;
  return <section className="inspector" key={`${type}:${id}`}>
    <header className="panel-heading"><Settings2 size={15} /> 속성 <span className="heading-tail">{node ? '노드' : labels[type]}</span></header>
    <div className="inspector-scroll">
      <div className="entity-hero">
        <KindIcon type={type} category={'category' in entity ? entity.category : undefined} icon={'icon' in entity ? entity.icon : undefined} />
        <div><h2>{entity.name}</h2><span>{labels[type]} <span className="middot">·</span> {'levels' in entity
          ? <span className="tier-badge">최대 Lv.{entity.levels.length - 1}</span> : 'objectives' in entity ? <span className="tier-badge">챕터 {entity.chapterNumber}</span> : <TierBadge project={project} entity={entity} />}</span></div>
        {hasPlacement && <IconButton label="노드로 이동" onClick={() => locate(selection, node?.id)}><LocateFixed size={16} /></IconButton>}
      </div>
      {nodeFields}
      <div className="inspector-section">
        <h3>기본 정보</h3>
        {'code' in entity && <Field label="아이디"><TextEdit label={`${labels[type]} 아이디`} value={entity.code}
          commit={value => validate(() => patch({ code: safeName(value) }))} /></Field>}
        <Field label="이름"><TextEdit label="속성 이름" value={entity.name} commit={name => validate(() => patch({ name: safeName(name) }))} /></Field>
        {type !== 'milestone' && type !== 'subGoal' && type !== 'mainGoal' && 'category' in entity && <Field label="분류">
          <CategorySelect type={type} options={categoryOptions(project, type)} value={entity.category} change={category => patch({ category })} />
        </Field>}
        {'tags' in entity && <>
          <div className="field-pair"><Field label="아이콘"><TextEdit label="아이콘" value={entity.icon ?? ''} commit={icon => patch({ icon: icon.trim() || undefined })} /></Field>
            <Field label="태그"><TextEdit label="태그" value={entity.tags.join(', ')} commit={tags => patch({ tags: tags.split(',').map(tag => tag.trim()).filter(Boolean) })} /></Field></div>
          <label className="check-field"><input type="checkbox" checked={entity.raw} onChange={event => patch({ raw: event.target.checked })} /> 직접 획득 가능</label>
        </>}
        {'unlockTierId' in entity && <Field label="해금 티어"><UnlockSelect project={project} value={entity.unlockTierId} change={unlockTierId => patch({ unlockTierId })} /></Field>}
        {'rewardId' in entity && <>
          <Field label="담당 건물"><FacilitySelect project={project} value={entity.facilityId} change={facilityId => patch({ facilityId })} /></Field>
          <Field label="보상 종류"><RewardSelect project={project} value={entity.rewardId} change={rewardId => patch({ rewardId })} /></Field>
        </>}
        {'researchBuildingId' in entity && <Field label="담당 연구 건물"><ResearchBuildingSelect buildings={byName(project.buildings)}
          value={entity.researchBuildingId} change={researchBuildingId => patch({ researchBuildingId })} /></Field>}
        {'tier' in entity && <Field label="티어">{entity.subTier ? <input readOnly value={tierCode(entity)} />
          : <TextEdit numeric label="티어" value={entity.tier} commit={value => validate(() => patch({ tier: safeNumber(value, true) }))} />}</Field>}
        <Field label="설명"><TextEdit label="설명" multiline value={entity.description} commit={description => patch({ description })} /></Field>
      </div>
      {'tags' in entity && <section className="inspector-section" aria-label="생산 제작법">
        <h3>생산 제작법 <span>{producers.length}</span></h3>
        {producers.length ? <>
          <Field label="기본 제작법"><DefaultRecipeSelect project={project} item={entity} change={defaultRecipeId => patch({ defaultRecipeId })} /></Field>
          {producers.map(recipe => <button className="property-link" key={recipe.id} onClick={() => select({ type: 'recipe', id: recipe.id })}>
            <KindIcon type="recipe" /><span>{recipe.name}<small>{recipe.productionTime}초 / 회</small></span>
            {defaultRecipe(entity, producers)?.id === recipe.id ? <span className="label-tag">기본</span> : <ChevronRight size={14} />}
          </button>)}
        </> : <p className="muted">등록된 제작법이 없습니다.</p>}
      </section>}
      {'tags' in entity && <section className="inspector-section" aria-label="재료로 사용하는 제작법">
        <h3>재료로 사용하는 제작법 <span>{consumers.length}</span></h3>
        {consumers.length ? consumers.map(recipe => <button className="property-link" key={recipe.id} onClick={() => select({ type: 'recipe', id: recipe.id })}>
          <KindIcon type="recipe" /><span>{recipe.name}<small>1회당 {recipe.amount}개 필요</small></span>
          <ChevronRight size={14} />
        </button>) : <p className="muted">이 아이템을 재료로 사용하는 제작법이 없습니다.</p>}
      </section>}
      {'tags' in entity && <section className="inspector-section" aria-label="건설 재료로 사용하는 건물">
        <h3>건설 재료로 사용하는 건물 <span>{construction.length}</span></h3>
        {construction.length ? construction.map(building => <button className="property-link" key={building.id}
          onClick={() => select({ type: 'building', id: building.id })}>
          <KindIcon type="building" /><span>{building.name}<small>건물 1개당 {building.amount}개 필요</small></span>
          <ChevronRight size={14} />
        </button>) : <p className="muted">이 아이템을 건설 재료로 사용하는 건물이 없습니다.</p>}
      </section>}
      {'productionTime' in entity && <div className="inspector-section">
        <h3>제작 설정</h3>
        <Field label="제작 시간 (초)"><TextEdit numeric label="제작 시간" value={entity.productionTime} commit={value => validate(() => patch({ productionTime: safeNumber(value) }))} /></Field>
        <Field label="제작 건물"><select aria-label="제작 건물" value={entity.buildingId ?? ''} onChange={event => patch({ buildingId: event.target.value || null })}>
          <option value="">건물 없이 제작</option>
          {entity.buildingId && !project.buildings.some(row => row.id === entity.buildingId) && <option value={entity.buildingId}>누락 · {entity.buildingId}</option>}
          {byName(project.buildings).map(row => <option key={row.id} value={row.id}>{row.name}</option>)}
        </select></Field>
        <label className="check-field"><input type="checkbox" checked={entity.isDefault} onChange={event => patch({ isDefault: event.target.checked })} /> 기본 제작법 후보</label>
        <QuantityEditor project={project} label="입력 재료" rows={entity.inputs} change={inputs => patch({ inputs })} report={report}
          limit={recipeBuilding?.inputSlots} />
        <QuantityEditor project={project} label="출력 결과물" rows={entity.outputs} change={outputs => patch({ outputs })} report={report} limit={recipeBuilding?.outputSlots} />
      </div>}
      {'objectives' in entity && <section className="inspector-section">
        <h3>세부 목표 <span>{entity.objectives.length}개</span></h3>
        <div className="research-summary">{entity.objectives.map(row => <span key={row.id}>{row.required ? '필수' : '선택'} · {row.name}</span>)}</div>
        <button className="secondary full" onClick={() => editLevels(selection)}><Settings2 size={15} />세부 목표 설정</button>
      </section>}
      {'rewardId' in entity && <section className="inspector-section">
        <h3>누적 보상 <span>{entity.levels.at(-1)!.rewardPercent}%</span></h3>
        <button className="secondary full" onClick={() => editLevels(selection)}><Settings2 size={15} />레벨별 설정</button>
      </section>}
      {'researchBuildingId' in entity && <section className="inspector-section">
        <h3>연구 효과</h3>
        <div className="research-summary">
          <strong>{effectSummary(entity, project.catalog.researchEffects) || '등록된 효과 없음'}</strong>
          <span>적용 대상 · {entity.targetBuildingIds.map(target => findEntity(project, 'building', target)?.name ?? '누락').join(', ') || '미지정'}</span>
        </div>
        <button className="secondary full" onClick={() => editLevels(selection)}><Settings2 size={15} />레벨별 설정</button>
      </section>}
      {isBuilding(entity) && <div className="inspector-section">
        <h3>건물 크기 <span>{buildingArea(entity.sizeX, entity.sizeZ).toString()}칸</span></h3>
        <div className="field-pair building-dimensions">
          <Field label="크기 X"><TextEdit numeric label="크기 X" value={entity.sizeX}
            commit={value => validate(() => patch({ sizeX: parseBuildingSize(value) }))} /></Field>
          <Field label="크기 Z"><TextEdit numeric label="크기 Z" value={entity.sizeZ}
            commit={value => validate(() => patch({ sizeZ: parseBuildingSize(value) }))} /></Field>
        </div>
        <h3>건설 조건</h3>
        <QuantityEditor project={project} label="건설 재료" rows={entity.requirements}
          change={requirements => patch({ requirements })} report={report} />
      </div>}
      {isBuilding(entity) && <div className="inspector-section">
        <h3>아이템 슬롯</h3>
        <div className="field-pair"><Field label="입력 슬롯"><TextEdit numeric label="입력 슬롯" value={entity.inputSlots}
          commit={value => validate(() => patch({ inputSlots: parseSlots(value) }))} /></Field>
          <Field label="출력 슬롯"><TextEdit numeric label="출력 슬롯" value={entity.outputSlots}
            commit={value => validate(() => patch({ outputSlots: parseSlots(value) }))} /></Field></div>
        {ports && <><h3>현재 입력 조합</h3>
          <p className="muted">{ports.recipes.length ? ports.recipes.map(recipe => recipe.name).join(', ') : entity.inputSlots === 0
            ? '입력 재료가 없는 제작법을 등록하세요.' : ports.inputs.size
            ? '연결된 입력과 일치하는 제작법이 없습니다.' : '입력 슬롯에 재료 아이템을 연결하세요.'}</p></>}
        <h3>지원 제작법 <span>{entity.supportedRecipeIds.length}</span></h3>
        {project.recipes.filter(recipe => recipe.buildingId === id).map(recipe => <button className="property-link" key={recipe.id} onClick={() => select({ type: 'recipe', id: recipe.id })}>
          <KindIcon type="recipe" /><span>{recipe.name}</span><ArrowRight size={14} />
        </button>)}
        {!entity.supportedRecipeIds.length && <p className="muted">연결된 제작법이 없습니다.</p>}
      </div>}
      {'prerequisites' in entity && <div className="inspector-section">
        <h3>달성 조건</h3>
        <QuantityEditor project={project} label="목표 아이템" rows={entity.requirements} change={requirements => patch({ requirements })} report={report} />
        <div className="small-label">선행 마일스톤</div>
        {entity.prerequisites.map(prerequisite => <div className="reference-row" key={prerequisite}>
          <button onClick={() => select({ type: 'milestone', id: prerequisite })}>{findEntity(project, 'milestone', prerequisite)?.name ?? `누락 · ${prerequisite}`}</button>
          {prerequisite === entity.parentId ? <span className="label-tag">상위 티어</span>
            : <IconButton label="선행 마일스톤 제거" onClick={() => patch({ prerequisites: entity.prerequisites.filter(row => row !== prerequisite) })}><X size={14} /></IconButton>}
        </div>)}
        <select aria-label="선행 마일스톤 추가" value="" onChange={event => patch({ prerequisites: [...entity.prerequisites, event.target.value] })}>
          <option value="">+ 선행 마일스톤 추가</option>
          {byName(project.milestones.filter(row => row.id !== id && !row.prerequisites.includes(id) && !entity.prerequisites.includes(row.id)))
            .map(row => <option key={row.id} value={row.id}>{tierCode(row)} · {row.name}</option>)}
        </select>
        <div className="small-label unlock-list">완료 시 해금 <span>{unlocks.length}</span></div>
        {unlocks.map(row => <button key={`${row.type}:${row.id}`} className="property-link" onClick={() => select({ type: row.type, id: row.id })}>
          <KindIcon type={row.type} /><span>{row.name}</span><ChevronRight size={14} />
        </button>)}
      </div>}
      {type !== 'recipe' && type !== 'research' && type !== 'subGoal' && type !== 'mainGoal' && <div className="inspector-section"><button className="secondary full" onClick={() => place(selection)}><Plus size={15} /> 다이어그램에 배치</button></div>}
    </div>
  </section>;
}
