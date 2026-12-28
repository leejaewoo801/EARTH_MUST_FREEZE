import { useEffect, useMemo, useRef, useState } from 'react';
import type { ClipboardEvent } from 'react';
import { flexRender } from '@tanstack/react-table';
import { getCoreRowModel, getFilteredRowModel, getSortedRowModel, useLegacyTable } from '@tanstack/react-table/legacy';
import type { LegacyColumnDef, LegacyRow } from '@tanstack/react-table/legacy';
import { ArrowDown, ArrowUp, Filter, Plus, Search, SlidersHorizontal, Trash2 } from 'lucide-react';
import { entities, makeEntity, newRecipeName, removeEntities, saveEntity, shiftEntityCodes } from '../model/editor';
import { categoryOptions, defaultRecipeOptions } from '../model/catalog';
import { buildingArea, byName, compareNames, parseBuildingSize, parseSlots } from '../model/entityOptions';
import { getTier, sheetTierDisplay } from '../model/filters';
import { baseLevel, effectSummary } from '../model/research';
import type { TierMode } from '../model/filters';
import { parseDelimited } from '../model/interchange';
import { tierCode, unlockTierOptions } from '../model/milestones';
import type { CodeTemplates } from '../model/preferences';
import { defaultCategory, sheetTypes, labels, researchSchema, subGoalSchema } from '../model/schema';
import type { Entities, EntityType, Project, Quantity, Ref, SheetType } from '../model/schema';
import { editable, entityIcon, errorText, KindIcon, safeName, safeNumber, TextEdit, useEditor } from './common';
import type { Report } from './common';
import { CategorySelect, DefaultRecipeSelect, UnlockSelect } from './CatalogSelects';
import { EntityCreateDialog } from './EntityCreateDialog';
import { conditionLabels, conditionTargets, methods, moveRow, objectiveSchema } from '../model/mainGoals';
import { MainGoalDialog } from './MainGoalDialog';
import { FacilitySelect, RewardSelect, SubGoalDialog } from './SubGoalDialog';
import { ResearchBuildingSelect, ResearchDialog } from './ResearchDialog';

type Row = Entities[SheetType];
type FieldKey = 'chapterNumber' | 'chapterOrder' | 'objectives' | 'tutorial' | 'name' | 'code' | 'sizeX' | 'sizeZ' | 'area' | 'inputSlots' | 'outputSlots' | 'description' | 'category' | 'icon' | 'unlockTierId' | 'tags' | 'raw' |
  'inputs' | 'outputs' | 'productionTime' | 'buildingId' | 'isDefault' | 'defaultRecipeId' | 'supportedRecipeIds' | 'requirements' |
  'researchBuildingId' | 'targetBuildingIds' | 'levels' | 'maxLevel' | 'effects' | 'levelSettings' | 'facilityId' | 'rewardId' | 'rewardPercent';
const standardFields: Record<FieldKey, string> = {
  chapterNumber: '챕터 번호', chapterOrder: '기본 순서', objectives: '세부 목표', tutorial: '튜토리얼',
  name: '이름', description: '설명', category: '분류', icon: '아이콘', unlockTierId: '해금 티어',
  code: '아이디', sizeX: '크기 X', sizeZ: '크기 Z', area: '점유 면적', inputSlots: '입력 슬롯', outputSlots: '출력 슬롯',
  tags: '태그', raw: '직접 획득', inputs: '입력 재료', outputs: '출력 결과물', productionTime: '제작 시간(초)', buildingId: '제작 건물',
  isDefault: '기본 후보', defaultRecipeId: '기본 제작법', supportedRecipeIds: '지원 제작법', requirements: '건설 재료',
  researchBuildingId: '담당 연구 건물', targetBuildingIds: '적용 대상 건물', levels: '연구 레벨 데이터',
  facilityId: '담당 건물', rewardId: '보상 종류', rewardPercent: '누적 보상',
  maxLevel: '최대 레벨', effects: '연구 효과', levelSettings: '레벨별 설정',
};
const researchFields = { ...standardFields, unlockTierId: '연구 가능 티어', requirements: '요구 아이템' };
const columns: Record<SheetType, FieldKey[]> = {
  item: ['name', 'code', 'category', 'unlockTierId', 'raw', 'defaultRecipeId', 'icon', 'description'],
  recipe: ['name', 'code', 'category', 'inputs', 'outputs', 'productionTime', 'buildingId', 'unlockTierId', 'isDefault', 'description'],
  building: ['name', 'code', 'category', 'sizeX', 'sizeZ', 'area', 'inputSlots', 'outputSlots', 'requirements', 'unlockTierId', 'supportedRecipeIds', 'description'],
  mainGoal: ['chapterOrder', 'name', 'code', 'chapterNumber', 'tutorial', 'objectives', 'description'],
  subGoal: ['name', 'code', 'facilityId', 'rewardId', 'maxLevel', 'rewardPercent', 'description', 'levelSettings'],
  research: ['name', 'code', 'researchBuildingId', 'maxLevel', 'effects', 'levelSettings'],
};
// 표에서 계산해 표시하는 요약 대신 복사할 때는 각 단계의 원본 참조와 수량을 전달한다.
const goalClipboard: FieldKey[] = ['name', 'code', 'facilityId', 'rewardId', 'levels', 'description'];
const researchClipboard: FieldKey[] = ['name', 'code', 'category', 'researchBuildingId', 'targetBuildingIds', 'levels', 'description'];
const researchWidths: Partial<Record<FieldKey, number>> = {
  chapterOrder: 104, chapterNumber: 99, tutorial: 89, objectives: 112,
  facilityId: 149, rewardId: 210, rewardPercent: 90, description: 230,
  name: 152, code: 112, researchBuildingId: 134, maxLevel: 82, effects: 182, levelSettings: 87,
};
const columnWidths: Partial<Record<FieldKey, number>> = {
  name: 170, description: 270, requirements: 215, unlockTierId: 170, raw: 95, inputSlots: 95, outputSlots: 95,
  sizeX: 76, sizeZ: 76, area: 88,
};
const quote = (value: string) => /["\t\r\n]/.test(value) ? `"${value.replaceAll('"', '""')}"` : value;
const nameFor = (project: Project, type: EntityType, id: string) => entities(project, type).find(entity => entity.id === id)?.name ?? id;
const nameOfId = (project: Project, type: EntityType, value: string) => {
  const rows = entities(project, type);
  if (rows.some(entity => entity.id === value)) return value;
  const coded = rows.find(entity => 'code' in entity && entity.code === value);
  if (coded) return coded.id;
  const matching = rows.filter(entity => entity.name === value);
  if (matching.length !== 1) throw new Error(`“${value}” 참조를 하나로 확인할 수 없습니다. ID를 사용해 보세요.`);
  return matching[0]!.id;
};
const quantityFields = new Set<FieldKey>(['inputs', 'outputs', 'requirements']);

function cellText(project: Project, row: Row, key: FieldKey, copying = false): string {
  const value = (row as unknown as Partial<Record<FieldKey, unknown>>)[key];
  if ('objectives' in row) {
    if (key === 'chapterOrder') return String(project.mainGoals.indexOf(row) + 1);
    if (key === 'objectives') return copying ? JSON.stringify(row.objectives) : row.objectives.length + '개';
  }
  if (key === 'area' && 'sizeX' in row) return `${buildingArea(row.sizeX, row.sizeZ)}칸`;
  if ('levels' in row) {
    if (key === 'maxLevel') return `Lv.${row.levels.length - 1}`;
    if ('rewardId' in row) {
      if (key === 'rewardPercent') return `${row.levels.at(-1)!.rewardPercent}%`;
      if (key === 'facilityId' && !copying) return row.facilityId ? nameFor(project, 'building', row.facilityId) : '미지정';
      if (key === 'rewardId' && !copying) return project.catalog.subGoalRewards.find(entry => entry.id === row.rewardId)?.name ?? '누락';
    }
    if (key === 'effects' && 'researchBuildingId' in row) return effectSummary(row, project.catalog.researchEffects) || '없음';
    if (key === 'levelSettings') return '레벨별 설정';
    if (key === 'levels' || key === 'targetBuildingIds') return JSON.stringify(value);
    if (key === 'researchBuildingId' && 'researchBuildingId' in row && !copying) return row.researchBuildingId ? nameFor(project, 'building', row.researchBuildingId) : '미지정';
  }
  if (key === 'unlockTierId') {
    if (copying) return String(value ?? '');
    if (!value) return `T0 · ${project.catalog.initialTierName}`;
    const tier = project.milestones.find(entry => entry.id === value);
    return tier ? `${tierCode(tier)} · ${tier.name}` : `누락된 참조 · ${value}`;
  }
  if (Array.isArray(value)) {
    if (quantityFields.has(key)) return (value as Quantity[]).map(quantity => `${copying ? quantity.itemId : nameFor(project, 'item', quantity.itemId)} × ${quantity.amount}`).join(' | ');
    if (key === 'supportedRecipeIds') return value.map(id => copying ? id : nameFor(project, 'recipe', id)).join(' | ');
    return value.join(', ');
  }
  if (typeof value === 'boolean') return value ? '예' : '아니요';
  if (!copying && typeof value === 'string' && key === 'buildingId') return nameFor(project, 'building', value);
  if (!copying && typeof value === 'string' && key === 'defaultRecipeId') return nameFor(project, 'recipe', value);
  return String(value ?? '');
}

function setCell(project: Project, type: SheetType, row: Row, key: FieldKey, value: string): Row {
  const input = value.trim();
  if (key === 'name') return { ...row, name: safeName(input) };
  if (key === 'category' && type !== 'subGoal' && type !== 'mainGoal') return { ...row, category: input || defaultCategory(project, type) };
  if (key === 'code') return { ...row, code: safeName(input) };
  if (key === 'sizeX' || key === 'sizeZ') return { ...row, [key]: parseBuildingSize(input) };
  if (key === 'area') return row;
  if (key === 'inputSlots' || key === 'outputSlots') return { ...row, [key]: parseSlots(input) };
  if (key === 'description') return { ...row, description: value };
  if ('levels' in row) {
    if ('rewardId' in row) {
      if (key === 'facilityId') return { ...row, facilityId: input ? nameOfId(project, 'building', input) : null };
      if (key === 'rewardId') return { ...row, rewardId: project.catalog.subGoalRewards.find(entry => entry.id === input || entry.name === input)?.id ?? input };
      if (key === 'levels' && input) {
        try { return subGoalSchema.parse({ ...row, levels: JSON.parse(input) }); }
        catch { throw new Error('붙여넣은 서브 목표 단계와 수량을 확인하세요.'); }
      }
      return row;
    }
    if (key === 'researchBuildingId') return { ...row, researchBuildingId: input ? nameOfId(project, 'building', input) : null };
    if (key === 'levels' || key === 'targetBuildingIds') {
      if (!input) return row;
      try { return researchSchema.parse({ ...row, [key]: JSON.parse(input) }); }
      catch { throw new Error('붙여넣은 연구 레벨 또는 적용 대상 건물 데이터를 확인하세요.'); }
    }
    // 이전 시트에서 복사한 공통 해금 조건과 비용도 Lv.1로 옮긴다.
    if (key === 'unlockTierId' || key === 'requirements') {
      const first = row.levels[1] ?? { ...baseLevel(), level: 1 };
      const next = key === 'unlockTierId' ? { ...first, unlockTierId: input ? nameOfId(project, 'milestone', input) : null }
        : { ...first, requirements: parseQuantities(project, input) };
      return { ...row, levels: [row.levels[0]!, next, ...row.levels.slice(2)] };
    }
    return row;
  }
  if ('objectives' in row) {
    if (key === 'chapterNumber') return { ...row, chapterNumber: input ? Number(input) : NaN };
    if (key === 'objectives' && input) {
      try { return { ...row, objectives: objectiveSchema.array().parse(JSON.parse(input)) }; }
      catch { throw new Error('붙여넣은 세부 목표와 달성 조건을 확인하세요.'); }
    }
    if (key !== 'tutorial') return row;
  }
  if (key === 'productionTime') return { ...row, [key]: safeNumber(input) };
  if (key === 'raw' || key === 'isDefault' || key === 'tutorial') {
    if (!['예', '아니요', 'true', 'false', '1', '0'].includes(input)) throw new Error('예 또는 아니요를 입력하세요.');
    return { ...row, [key]: ['예', 'true', '1'].includes(input) };
  }
  if (key === 'supportedRecipeIds') return row;
  if (quantityFields.has(key)) return { ...row, [key]: parseQuantities(project, input) };
  if (key === 'defaultRecipeId') {
    const recipeId = input ? nameOfId(project, 'recipe', input) : null;
    if (recipeId && !defaultRecipeOptions(project).some(recipe => recipe.id === recipeId)) throw new Error('기본 제작법 선택 목록에서 이용할 수 있는 제작법을 선택하세요.');
    return { ...row, defaultRecipeId: recipeId };
  }
  if (key === 'buildingId' || key === 'unlockTierId') {
    return { ...row, [key]: input ? nameOfId(project, key === 'buildingId' ? 'building' : 'milestone', input) : null };
  }
  if (key === 'tags') return { ...row, tags: input.split(',').map(tag => tag.trim()).filter(Boolean) };
  return { ...row, [key]: key === 'icon' && !input ? undefined : input };
}

function parseQuantities(project: Project, input: string) {
  const quantities = input ? input.split('|').map(part => {
    const separator = part.lastIndexOf('×');
    if (separator < 0) throw new Error('“아이템 × 수량” 형식으로 입력하고 여러 항목은 |로 구분하세요.');
    return { itemId: nameOfId(project, 'item', part.slice(0, separator).trim()), amount: safeNumber(part.slice(separator + 1)) };
  }) : [];
  if (new Set(quantities.map(quantity => quantity.itemId)).size !== quantities.length) throw new Error('같은 아이템을 한 번만 입력하세요.');
  return quantities;
}

function matches(project: Project, row: Row, key: FieldKey, query: string) {
  const needle = query.trim().toLocaleLowerCase();
  if (!needle) return true;
  if (key === 'objectives' && 'objectives' in row) {
    return row.objectives.some(goal => [
      goal.code, goal.name, goal.description, goal.guidance, goal.mode, goal.required ? '필수' : '선택',
      goal.tutorial ? '튜토리얼' : '', goal.retroactive ? '소급 인정' : '',
      ...goal.conditions.flatMap(c => [conditionLabels[c.type], 'method' in c ? methods[c.method] : '',
        'eventId' in c ? c.eventId + ' ' + c.description : '', 'regionId' in c ? c.regionId : '',
        ...conditionTargets(project, c).map(target => target ? target.name + ' ' + ('code' in target ? target.code : tierCode(target)) : '')]),
    ].some(text => text.toLocaleLowerCase().includes(needle)));
  }
  if (key !== 'levelSettings' || !('levels' in row)) return cellText(project, row, key).toLocaleLowerCase().includes(needle);
  const contains = (text: string) => text.toLocaleLowerCase().includes(needle);
  return contains(row.description) || ('category' in row && (contains(row.category) || row.targetBuildingIds.some(id => contains(nameFor(project, 'building', id))))) ||
    row.levels.some(level => {
      if ('rewardPercent' in level && (contains(level.name) || contains(level.description) || contains(`${level.rewardPercent}%`))) return true;
      const tier = project.milestones.find(t => t.id === level.unlockTierId);
      return (tier && contains(`${tierCode(tier)} · ${tier.name}`)) || level.requirements.some(item => contains(nameFor(project, 'item', item.itemId)));
    });
}

export function Sheet({ type, setType, selection, select, tier, mode, globalQuery, report, creating, setCreating, templates, onCreated, editLevels }: {
  type: SheetType; setType: (type: SheetType) => void; selection: Ref | null; select: (ref: Ref) => void;
  tier: number; mode: TierMode; globalQuery: string; report: Report;
  creating: boolean; setCreating: (creating: boolean) => void; templates: CodeTemplates; onCreated: (ref: Ref) => void;
  editLevels: (ref: Ref) => void;
}) {
  const project = useEditor(state => state.project);
  const fields = type === 'mainGoal' ? { ...standardFields, name: '챕터 이름' } : type === 'research' ? researchFields : type === 'subGoal' ? { ...standardFields, levels: '서브 목표 레벨 데이터' } : standardFields;
  const update = useEditor(state => state.update);
  const [query, setQuery] = useState('');
  const [filter, setFilter] = useState(false);
  const scroll = useRef<HTMLDivElement>(null);
  const categories = useMemo(() => type === 'mainGoal' || type === 'subGoal' ? [] : categoryOptions(project, type), [project, type]);
  const buildings = useMemo(() => byName(project.buildings), [project.buildings]);
  const unlockOptions = useMemo(() => unlockTierOptions(project.milestones), [project.milestones]);
  const data = useMemo(() => entities(project, type).filter(row => sheetTierDisplay(project, row, tier, mode) !== 'hide' &&
    columns[type].some(key => matches(project, row, key, globalQuery))), [project, type, tier, mode, globalQuery]);
  const defs = useMemo<LegacyColumnDef<Row>[]>(() => columns[type].map(key => ({
    id: key, header: fields[key], enableSorting: key !== 'levelSettings' && key !== 'chapterOrder',
    size: (type === 'research' || type === 'mainGoal' || type === 'subGoal' ? researchWidths : columnWidths)[key] ?? 140,
    minSize: 66, accessorFn: row => {
      if ('objectives' in row && key === 'chapterNumber') return row.chapterNumber;
      if ('objectives' in row && key === 'objectives') return row.objectives.length;
      if (key === 'unlockTierId') return getTier(project, row);
      if (key === 'rewardPercent' && 'rewardId' in row) return row.levels.at(-1)!.rewardPercent;
      if (key === 'maxLevel' && 'levels' in row) return row.levels.length - 1;
      if (key === 'productionTime' && 'productionTime' in row) return row.productionTime;
      if ((key === 'inputSlots' || key === 'outputSlots' || key === 'sizeX' || key === 'sizeZ') && 'inputSlots' in row) return row[key];
      return cellText(project, row, key);
    },
    filterFn: (row, _, value: string) => matches(project, row.original, key, value),
    ...((key === 'code' || key === 'area') && { sortingFn: (a: LegacyRow<Row>, b: LegacyRow<Row>) => compareNames(a.getValue(key), b.getValue(key)) }),
  })), [project, type]);
  const table = useLegacyTable({
    data, columns: defs, getRowId: row => row.id, getCoreRowModel: getCoreRowModel(),
    getSortedRowModel: getSortedRowModel(), getFilteredRowModel: getFilteredRowModel(), columnResizeMode: 'onChange',
    initialState: { sorting: type === 'mainGoal' ? [] : [{ id: 'code', desc: false }] },
    globalFilterFn: (row, columnId, value: string) => matches(project, row.original, columnId as FieldKey, value),
  });
  const picked = table.getSelectedRowModel().rows.map(row => row.original);
  const codeRows = picked.length ? picked : table.getRowModel().rows
    .filter(row => selection?.type === type && selection.id === row.id).map(row => row.original);
  const commit = (id: string, key: FieldKey, value: string) => {
    try {
      update(current => {
        const row = entities(current, type).find(entry => entry.id === id);
        return row ? saveEntity(current, type, setCell(current, type, row, key, value)) : current;
      });
    } catch (error) { report(errorText(error), true); }
  };
  function insert(row: Row) {
    update(current => saveEntity(current, type, row));
    onCreated({ type, id: row.id });
    table.setGlobalFilter('');
    setQuery('');
    requestAnimationFrame(() => scroll.current?.querySelector<HTMLElement>(`[data-row-id="${row.id}"] input[aria-label="${labels[type]} ${fields.name}"]`)?.focus());
  }
  function add() {
    setCreating(true);
  }
  function remove() {
    const ids = new Set(picked.map(row => row.id));
    if (!ids.size && selection?.type === type) ids.add(selection.id);
    if (!ids.size) return;
    update(current => removeEntities(current, type, ids));
    table.resetRowSelection();
    report(`${ids.size}개 행을 삭제했습니다.`);
  }
  const canMove = type === 'mainGoal' && !table.getState().sorting.length && table.getRowModel().rows.length === project.mainGoals.length;
  function moveChapter(index: number, delta: -1 | 1) {
    update(current => ({ ...current, mainGoals: moveRow(current.mainGoals, index, delta) }));
  }
  function shiftCodes(delta: -1 | 1) {
    if (!codeRows.length) return;
    const ids = new Set(codeRows.map(row => row.id));
    try {
      update(current => shiftEntityCodes(current, type, ids, delta, templates[type]));
      report(`${ids.size}개 행의 아이디 숫자를 ${delta === 1 ? '1 늘렸습니다.' : '1 줄였습니다.'}`);
    } catch (error) { report(errorText(error), true); }
  }
  function copy(event: ClipboardEvent) {
    if (editable(event.target)) return;
    const rows = picked.length ? picked : data.filter(row => selection?.id === row.id && selection.type === type);
    if (!rows.length) return;
    event.preventDefault();
    const copyFields = type === 'research' ? researchClipboard : type === 'subGoal' ? goalClipboard : columns[type].filter(key => key !== 'area' && key !== 'chapterOrder');
    event.clipboardData.setData('text/plain', [
      copyFields.map(key => quote(fields[key])).join('\t'),
      ...rows.map(row => copyFields.map(key => quote(cellText(project, row, key, true))).join('\t')),
    ].join('\n'));
  }
  function paste(event: ClipboardEvent) {
    if (editable(event.target)) return;
    const text = event.clipboardData.getData('text/plain');
    if (!text.trim()) return;
    event.preventDefault();
    try {
      const lines = parseDelimited(text, '\t');
      // 이전 시트에서 복사한 행의 태그도 읽되 새 시트의 열과 복사 범위에서는 제외한다.
      const pasteFields = columns[type].slice();
      if (type === 'subGoal') pasteFields.push(...goalClipboard);
      if (type === 'research') pasteFields.push(...researchClipboard, 'unlockTierId', 'requirements');
      if (type === 'item') pasteFields.splice(pasteFields.indexOf('icon'), 0, 'tags');
      const header = lines[0]?.map(value => pasteFields.find(key => fields[key] === value || key === value));
      const hasHeader = header?.length && header.every(key => key !== undefined);
      const rows = hasHeader ? lines.slice(1) : lines;
      // 헤더 없이 붙여넣은 이전 형식에서는 이름 다음에 입력 슬롯이나 입력 재료가 온다.
      const legacy = (type === 'building' || type === 'recipe') && !rows.some(row => categories.includes(row[1]?.trim() ?? ''));
      const oldItem = type === 'item' && rows.some(row => row.length === pasteFields.length - 1);
      let keys = hasHeader ? header : (oldItem ? pasteFields : columns[type]).filter(key =>
        key !== 'code' && key !== 'area' && key !== 'chapterOrder' && !(legacy && key === 'category'));
      if (!hasHeader && type === 'building') {
        // 크기를 추가하기 전에는 이름·분류 다음에 슬롯 두 칸만 있었다.
        const slots = keys.indexOf('inputSlots');
        const withSize = rows.some(row => row.length > keys.length - 2 ||
          [slots, slots + 1].every(index => /^\d+$/.test(row[index]?.trim() ?? '')));
        if (!withSize) {
          keys = keys.filter(key => key !== 'sizeX' && key !== 'sizeZ');
          // 건설 재료 열도 없던 행은 출력 슬롯 바로 뒤에 해금 티어가 온다.
          const material = keys.indexOf('requirements');
          if (rows.every(row => row.length < keys.length && !row[material]?.includes('×'))) {
            keys = keys.filter(key => key !== 'requirements');
          }
        }
      }
      update(current => rows.reduce((next, values) => {
        if (!values.some(Boolean)) return next;
        if (values.length > keys.length) throw new Error('붙여넣을 열이 너무 많습니다.');
        if (type === 'building' && (['inputSlots', 'outputSlots'] as const).some(key => !values[keys.indexOf(key)]?.trim())) {
          throw new Error('건물마다 입력 슬롯과 출력 슬롯을 지정하세요.');
        }
        const initial = makeEntity(next, type, `새 ${labels[type]}`, templates);
        let row = values.reduce<Row>((row, value, i) => {
          const key = keys[i];
          if (key === 'name' && type === 'recipe' && !value.trim()) return { ...row, name: '' };
          return key ? setCell(next, type, row, key, value) : row;
        }, initial);
        if ('outputs' in row && !row.name) row = { ...row, name: newRecipeName(next, row.name, row.outputs) };
        if ('code' in row && 'code' in initial) {
          const code = row.code;
          if (entities(next, type).some(entity => 'code' in entity && entity.code === code)) row = { ...row, code: initial.code };
        }
        if ('objectives' in row && 'objectives' in initial) {
          const number = row.chapterNumber;
          if (next.mainGoals.some(chapter => chapter.chapterNumber === number)) row = { ...row, chapterNumber: initial.chapterNumber };
        }
        return saveEntity(next, type, row);
      }, current));
      report(`${rows.length}개 행을 붙여넣었습니다.`);
    } catch (error) { report(errorText(error), true); }
  }
  useEffect(() => {
    if (selection?.type === type) {
      const match = Array.from(scroll.current?.querySelectorAll<HTMLElement>('[data-row-id]') ?? []).find(row => row.dataset.rowId === selection.id);
      match?.scrollIntoView({ block: 'nearest' });
    }
  }, [selection, type]);

  return <section className="sheet-view">
    <div className="workspace-heading"><div><h1>데이터 시트</h1><span>프로젝트에 등록된 데이터</span></div>
      <button className="primary" onClick={add}><Plus size={16} /> {type === 'mainGoal' ? '챕터 추가' : type === 'building' ? '건물 추가' : '행 추가'}</button>
    </div>
    <div className="content-tabs">{sheetTypes.map(key => {
      const Icon = entityIcon[key];
      return <button className={key === type ? 'active' : ''} key={key} onClick={() => setType(key)}><Icon size={15} /> {labels[key]} <span>{entities(project, key).length}</span></button>;
    })}</div>
    {creating && (type === 'research' ? <ResearchDialog project={project} templates={templates} save={insert} close={() => setCreating(false)} />
      : type === 'mainGoal' ? <MainGoalDialog project={project} templates={templates} save={insert} close={() => setCreating(false)} />
      : type === 'subGoal' ? <SubGoalDialog project={project} templates={templates} save={insert} close={() => setCreating(false)} />
      : <EntityCreateDialog project={project} type={type} templates={templates} insert={insert} close={() => setCreating(false)} />)}
    <div className="sheet-tools"><label className="search-box"><Search size={15} /><input aria-label="시트 검색" placeholder="시트에서 검색" value={query}
      onChange={event => { setQuery(event.target.value); table.setGlobalFilter(event.target.value); }} /></label>
      <button className={`secondary${filter ? ' active' : ''}`} onClick={() => setFilter(!filter)}><Filter size={14} /> 열 필터</button>
      {type === 'mainGoal' && Boolean(table.getState().sorting.length || query || table.getState().columnFilters.length) && <button className="secondary" onClick={() => {
        table.setSorting([]); table.resetColumnFilters(); table.setGlobalFilter(''); setQuery('');
      }}>기본 순서 보기</button>}
      <div className="code-shift" role="group" aria-label="아이디 숫자 이동">
        <button className="secondary" disabled={!codeRows.length} onClick={() => shiftCodes(-1)}>아이디 -1</button>
        <button className="secondary" disabled={!codeRows.length} onClick={() => shiftCodes(1)}>아이디 +1</button>
      </div>
      <button className="secondary danger delete-rows" disabled={!picked.length && selection?.type !== type} onClick={remove}><Trash2 size={14} /> 삭제 {picked.length > 0 && `(${picked.length})`}</button>
    </div>
    <div className="sheet-scroll" ref={scroll} tabIndex={0} onCopy={copy} onPaste={paste} onKeyDown={event => {
      if (event.key === 'Delete' && !editable(event.target)) { event.preventDefault(); remove(); }
    }}>
      <table className={type === 'research' || type === 'mainGoal' || type === 'subGoal' ? 'data-table research-table' : 'data-table'} style={{ width: Math.max(400, table.getTotalSize() + 43) }}>
        <thead>{table.getHeaderGroups().map(group => <tr key={group.id}>
          <th style={{ width: 43 }}><input aria-label="모든 행 선택" type="checkbox" checked={table.getIsAllRowsSelected()} onChange={table.getToggleAllRowsSelectedHandler()} /></th>
          {group.headers.map(header => <th key={header.id} style={{ width: header.getSize() }}>
            <button onClick={header.column.getToggleSortingHandler()}>{flexRender(header.column.columnDef.header, header.getContext())}
              {header.column.getIsSorted() === 'asc' ? <ArrowUp size={12} /> : header.column.getIsSorted() === 'desc' ? <ArrowDown size={12} /> : null}</button>
            {filter && <input aria-label={`${fields[header.id as FieldKey]} 필터`} placeholder="필터 입력" value={String(header.column.getFilterValue() ?? '')} onChange={event => header.column.setFilterValue(event.target.value)} />}
            <div className="column-handle" onMouseDown={header.getResizeHandler()} onTouchStart={header.getResizeHandler()} />
          </th>)}
        </tr>)}</thead>
        <tbody>{table.getRowModel().rows.map(row => {
          const entry = row.original;
          const status = sheetTierDisplay(project, entry, tier, mode);
          return <tr key={row.id} data-row-id={row.id} className={`${status} ${selection?.type === type && selection.id === row.id ? 'active' : ''}`}
            onClick={event => {
              select({ type, id: row.id });
              if ((event.shiftKey || event.ctrlKey || event.metaKey) && !editable(event.target)) row.toggleSelected();
            }}>
            <td><input type="checkbox" aria-label={`${entry.name} 행 선택`} checked={row.getIsSelected()} onChange={row.getToggleSelectedHandler()} /></td>
            {row.getVisibleCells().map(cell => {
              const key = cell.column.id as FieldKey;
              const value = cellText(project, entry, key);
              const edit = (text: string) => commit(row.id, key, text);
              return <td key={cell.id} title={value}>
                {key === 'chapterOrder' ? <div className="chapter-order" title={canMove ? '챕터 순서 변경' : '정렬과 검색을 해제하면 순서를 변경할 수 있습니다.'}>
                  <span>{value}</span>
                  <button aria-label={entry.name + ' 챕터 위로'} disabled={!canMove || row.index === 0} onClick={() => moveChapter(row.index, -1)}><ArrowUp size={14} /></button>
                  <button aria-label={entry.name + ' 챕터 아래로'} disabled={!canMove || row.index === project.mainGoals.length - 1} onClick={() => moveChapter(row.index, 1)}><ArrowDown size={14} /></button>
                </div>
                  : key === 'objectives' ? <button className="level-button" aria-label={entry.name + ' 세부 목표 설정'} onClick={() => editLevels({ type, id: entry.id })}><SlidersHorizontal size={14} />{value} 설정</button>
                  : key === 'researchBuildingId' && 'researchBuildingId' in entry ? <ResearchBuildingSelect buildings={buildings} value={entry.researchBuildingId} change={id => edit(id ?? '')} />
                  : key === 'facilityId' && 'facilityId' in entry ? <FacilitySelect project={project} value={entry.facilityId} change={id => edit(id ?? '')} />
                  : key === 'rewardId' && 'rewardId' in entry ? <RewardSelect project={project} value={entry.rewardId} change={edit} />
                  : key === 'rewardPercent' ? <span className="building-area">{value}</span>
                  : key === 'area' ? <span className="building-area">{value}</span>
                  : key === 'maxLevel' ? <span className="tier-badge">{value}</span>
                  : key === 'effects' ? <span className="effect-summary">{value}</span>
                  : key === 'levelSettings' ? <button className="level-button" aria-label={`${entry.name} 레벨별 설정`} onClick={() => editLevels({ type, id: entry.id })}><SlidersHorizontal size={14} />설정</button>
                  : key === 'unlockTierId' && 'unlockTierId' in entry ? <UnlockSelect label={fields.unlockTierId} project={project} options={unlockOptions} value={entry.unlockTierId} change={edit} />
                  : key === 'category' && type !== 'subGoal' && type !== 'mainGoal' && 'category' in entry ? <CategorySelect type={type} options={categories} value={entry.category} change={edit} />
                  : key === 'buildingId' && 'buildingId' in entry ? <select aria-label={fields[key]} value={entry.buildingId ?? ''} onChange={event => edit(event.target.value)}>
                    <option value="">—</option>{buildings.map(row => <option key={row.id} value={row.id}>{row.name}</option>)}
                  </select>
                    : key === 'defaultRecipeId' && 'defaultRecipeId' in entry ? <DefaultRecipeSelect project={project} item={entry} change={value => edit(value ?? '')} />
                      : key === 'raw' || key === 'isDefault' || key === 'tutorial' ? <input type="checkbox" aria-label={fields[key]} checked={value === '예'} onChange={event => edit(event.target.checked ? '예' : '아니요')} />
                        : key === 'supportedRecipeIds' ? <span>{value || '—'}</span>
                          : <div className={key === 'name' ? 'sheet-name' : ''}>
                            {key === 'name' && <KindIcon type={type} category={'category' in entry ? entry.category : undefined} />}
                            <TextEdit label={key === 'name' || key === 'code' ? `${labels[type]} ${fields[key]}` : fields[key]} value={value} commit={edit}
                              numeric={key === 'chapterNumber' || key === 'productionTime' || key === 'inputSlots' || key === 'outputSlots' || key === 'sizeX' || key === 'sizeZ'} />
                          </div>}
              </td>;
            })}
          </tr>;
        })}</tbody>
      </table>
      {!table.getRowModel().rows.length && <div className="empty-panel"><p>표시할 행이 없습니다.</p><button className="secondary" onClick={add}><Plus size={14} /> {type === 'mainGoal' ? '메인 목표 추가' : type === 'subGoal' ? '서브 목표 추가' : type === 'research' ? '연구 추가' : type === 'building' ? '건물 추가' : '행 추가'}</button></div>}
    </div>
    <div className="sheet-footer">{table.getRowModel().rows.length}개 행 <span className="middot">·</span> {picked.length}개 선택</div>
  </section>;
}
