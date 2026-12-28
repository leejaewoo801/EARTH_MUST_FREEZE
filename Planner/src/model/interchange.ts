import { defaultCategory, defaultResearchEffects, deserialize, entityTypes, researchEffectSchema } from './schema';
import type { Project, Ref } from './schema';
import { entities } from './editor';
import { slotViolation } from './entityOptions';
import { researchIssues, usedEffects } from './research';
import { chapterIssues } from './mainGoals';
import { goalIssues } from './subGoals';

export type ReferenceIssue = { ref?: Ref; location: string; message: string; duplicate?: boolean };

export function referenceIssues(project: Project): ReferenceIssue[] {
  const issues: ReferenceIssue[] = [];
  const index = {
    item: new Set<string>(), recipe: new Set<string>(), building: new Set<string>(), milestone: new Set<string>(), research: new Set<string>(),
    mainGoal: new Set<string>(), subGoal: new Set<string>(), node: new Set<string>(), edge: new Set<string>(), group: new Set<string>(),
  };
  for (const type of entityTypes) {
    const codes = new Set<string>();
    for (const row of entities(project, type)) {
      if (index[type].has(row.id)) issues.push({ ref: { type, id: row.id }, location: row.name, message: `중복 ID (${row.id})`, duplicate: true });
      index[type].add(row.id);
      if ('code' in row) {
        if (codes.has(row.code)) issues.push({ ref: { type, id: row.id }, location: row.name, message: `중복 아이디 (${row.code})`, duplicate: true });
        codes.add(row.code);
      }
    }
  }
  for (const [type, rows] of [['node', project.nodes], ['edge', project.edges], ['group', project.groups]] as const) {
    for (const { id } of rows) {
      if (index[type].has(id)) issues.push({ location: id, message: `중복 ID (${id})`, duplicate: true });
      index[type].add(id);
    }
  }
  const check = (type: keyof typeof index, id: string | null | undefined, location: string, field: string, ref?: Ref) => {
    if (id != null && !index[type].has(id)) issues.push({ ref, location, message: `${field} 참조를 찾을 수 없습니다 (${id}).` });
  };
  for (const type of entityTypes) {
    for (const row of entities(project, type)) {
      const ref = { type, id: row.id };
      if ('researchBuildingId' in row) for (const message of researchIssues(row, index, project.catalog.researchEffects)) issues.push({ ref, location: row.name, message });
      if ('objectives' in row) for (const message of chapterIssues(project, row)) issues.push({ ref, location: row.name, message });
      if ('rewardId' in row) for (const message of goalIssues(project, row)) issues.push({ ref, location: row.name, message });
      if ('unlockTierId' in row) check('milestone', row.unlockTierId, row.name, '해금 마일스톤', ref);
      if ('defaultRecipeId' in row) check('recipe', row.defaultRecipeId, row.name, '기본 제작법', ref);
      if ('buildingId' in row) {
        check('building', row.buildingId, row.name, '건물', ref);
        for (const input of row.inputs) check('item', input.itemId, row.name, '입력 아이템', ref);
        for (const output of row.outputs) check('item', output.itemId, row.name, '출력 아이템', ref);
      }
      if ('supportedRecipeIds' in row) for (const id of row.supportedRecipeIds) check('recipe', id, row.name, '지원 제작법', ref);
      if ('prerequisites' in row) {
        for (const id of row.prerequisites) check('milestone', id, row.name, '선행 마일스톤', ref);
      }
      if ('requirements' in row) for (const requirement of row.requirements) check('item', requirement.itemId, row.name, '요구 아이템', ref);
    }
  }
  for (const node of project.nodes) {
    check(node.entityType, node.referencedEntityId, node.id, '노드 데이터');
    check('group', node.displaySettings.groupId, node.id, '그룹');
  }
  for (const edge of project.edges) {
    check('node', edge.sourceNodeId, edge.id, '출발 노드');
    check('node', edge.targetNodeId, edge.id, '도착 노드');
  }
  return issues;
}

const columns = {
  items: ['id', 'name', 'description', 'category', 'icon', 'unlockTierId', 'tags', 'raw', 'defaultRecipeId', 'code'],
  recipes: ['id', 'name', 'description', 'inputs', 'outputs', 'productionTime', 'buildingId', 'unlockTierId', 'isDefault', 'code', 'category'],
  buildings: ['id', 'name', 'description', 'unlockTierId', 'supportedRecipeIds', 'code', 'inputSlots', 'outputSlots', 'category', 'requirements', 'sizeX', 'sizeZ'],
  milestones: ['id', 'name', 'description', 'tier', 'requirements', 'prerequisites', 'parentId', 'subTier'],
  research: ['id', 'name', 'description', 'code', 'category', 'researchBuildingId', 'targetBuildingIds', 'levels', 'effectDefinitions'],
  mainGoals: ['id', 'name', 'description', 'code', 'chapterNumber', 'tutorial', 'objectives'],
  subGoals: ['id', 'name', 'description', 'code', 'facilityId', 'rewardId', 'rewardName', 'levels'],
} as const;
export type SheetKey = keyof typeof columns;
export const csvTables = Object.keys(columns) as SheetKey[];
const jsonFields = new Set(['chapterNumber', 'tutorial', 'objectives', 'tags', 'inputs', 'outputs', 'supportedRecipeIds', 'requirements', 'prerequisites', 'raw', 'isDefault', 'tier', 'subTier', 'productionTime', 'inputSlots', 'outputSlots', 'sizeX', 'sizeZ', 'targetBuildingIds', 'levels', 'effectDefinitions']);
const addedFields = new Set(['code', 'inputSlots', 'outputSlots']);
const quote = (value: string) => /[",\r\n]/.test(value) ? `"${value.replaceAll('"', '""')}"` : value;

export function exportCsv(project: Project, key: SheetKey): string {
  return '\uFEFF' + [columns[key].join(','), ...project[key].map(row => {
    const values: Record<string, unknown> = row;
    return columns[key].map(field => {
      const value = field === 'effectDefinitions' && 'researchBuildingId' in row ? usedEffects(row, project.catalog.researchEffects)
        : field === 'rewardName' && 'rewardId' in row ? project.catalog.subGoalRewards.find(entry => entry.id === row.rewardId)?.name : values[field];
      return quote(value == null ? '' : jsonFields.has(field) ? JSON.stringify(value) : String(value));
    }).join(',');
  })].join('\r\n');
}

export function parseDelimited(contents: string, delimiter = ','): string[][] {
  const rows: string[][] = [];
  let row: string[] = [];
  let field = '';
  let quoted = false;
  let closed = false;
  const input = contents.replace(/^\uFEFF/, '');
  const finish = () => { row.push(field); field = ''; closed = false; };
  for (let i = 0; i < input.length; i++) {
    const char = input[i];
    if (quoted) {
      if (char === '"' && input[i + 1] === '"') { field += '"'; i++; }
      else if (char === '"') { quoted = false; closed = true; }
      else field += char;
    } else if (char === delimiter) finish();
    else if (char === '\r' || char === '\n') {
      finish();
      rows.push(row);
      row = [];
      if (char === '\r' && input[i + 1] === '\n') i++;
    } else if (!field && !closed && char === '"') quoted = true;
    else {
      if (closed || char === '"') throw new Error(`CSV ${rows.length + 1}행의 따옴표를 확인하세요.`);
      field += char;
    }
  }
  if (quoted) throw new Error('닫히지 않은 CSV 따옴표가 있습니다.');
  if (row.length || field.length || closed) { finish(); rows.push(row); }
  return rows;
}

export function importCsv(project: Project, files: readonly string[]): Project {
  // 다른 프로젝트에서 만든 연구도 단위가 바뀌지 않도록 필요한 효과 정의를 함께 읽는다.
  const definitions = new Map(project.catalog.researchEffects.map(effect => [effect.id, effect]));
  const defaults = defaultResearchEffects();
  const imported = new Set<string>();
  const rewards = new Map(project.catalog.subGoalRewards.map(row => [row.id, row]));
  const importedRewards = new Set<string>();
  const draft: Record<SheetKey, unknown[]> = {
    mainGoals: [...project.mainGoals], subGoals: [...project.subGoals],
    items: [...project.items], recipes: [...project.recipes], buildings: [...project.buildings], milestones: [...project.milestones], research: [...project.research],
  };
  for (const contents of files) {
    const [header, ...rows] = parseDelimited(contents);
    const key = csvTables.find(table => {
      const fields = columns[table];
      if (table === 'mainGoals' || table === 'subGoals') return fields.join(',') === header?.join(',');
      if (table === 'research') return [fields.join(','), fields.slice(0, -1).join(','), 'id,name,description,code,category,unlockTierId,requirements']
        .includes(header?.join(',') ?? '');
      const beforeSize = fields.filter(field => field !== 'sizeX' && field !== 'sizeZ');
      const beforeConstruction = beforeSize.filter(field => table !== 'buildings' || field !== 'requirements');
      const previous = beforeConstruction.filter(field => field !== 'parentId' && field !== 'subTier' && (field !== 'category' || table === 'items'));
      return [fields, beforeSize, beforeConstruction, previous, previous.filter(field => !addedFields.has(field))]
        .some(version => version.join(',') === header?.join(','));
    });
    if (!key || !header) throw new Error('알 수 없는 CSV 열입니다. 내보낸 엔티티별 CSV 열을 사용하세요.');
    for (const [index, row] of rows.entries()) {
      if (row.length === 1 && !row[0]) continue;
      if (row.length !== header.length) throw new Error(`${key} CSV ${index + 2}행의 열 개수가 다릅니다.`);
      const record = Object.fromEntries(header.map((field, i) => {
        const value = row[i] ?? '';
        if (!value && (field === 'parentId' || field === 'subTier' || (key === 'buildings' && field === 'requirements'))) return [field, undefined];
        if (jsonFields.has(field)) {
          try { return [field, JSON.parse(value)]; }
          catch { throw new Error(`${key} CSV ${index + 2}행의 ${field} 값이 올바르지 않습니다.`); }
        }
        if (!value && field === 'icon') return [field, undefined];
        if (!value && ['unlockTierId', 'defaultRecipeId', 'buildingId', 'researchBuildingId', 'facilityId'].includes(field)) return [field, null];
        return [field, value];
      }));
      if ((key === 'buildings' || key === 'recipes' || key === 'research') && !record.category?.trim()) {
        record.category = defaultCategory(project, key === 'buildings' ? 'building' : key === 'research' ? 'research' : 'recipe');
      }
      if (key === 'research' && record.effectDefinitions !== undefined) {
        const result = researchEffectSchema.array().safeParse(record.effectDefinitions);
        if (!result.success) throw new Error(`연구 CSV ${index + 2}행의 효과 정의를 확인하세요.`);
        for (const entry of result.data) {
          const existing = definitions.get(entry.id);
          if (existing && (existing.label !== entry.label || existing.unit !== entry.unit)) {
            const initial = defaults.some(d => d.id === existing.id && d.label === existing.label && d.unit === existing.unit);
            if (!initial || imported.has(entry.id) || project.research.length) throw new Error(`“${entry.label}” 효과의 이름 또는 단위가 기존 정의와 다릅니다.`);
          }
          definitions.set(entry.id, entry);
          imported.add(entry.id);
        }
        delete record.effectDefinitions;
      }
      if (key === 'subGoals') {
        const id = record.rewardId.trim();
        const name = record.rewardName.trim();
        if (!id || !name) throw new Error(`서브 목표 CSV ${index + 2}행의 보상 종류를 확인하세요.`);
        const existing = rewards.get(id);
        if (existing && existing.name !== name && (importedRewards.has(id) || project.subGoals.length)) {
          throw new Error(`“${name}” 보상이 기존 보상 종류와 충돌합니다.`);
        }
        rewards.set(id, { id, name });
        importedRewards.add(id);
        delete record.rewardName;
      }
      draft[key].push(record);
    }
  }
  const parsed = deserialize(JSON.stringify({ ...project, ...draft, catalog: {
    ...project.catalog, researchEffects: [...definitions.values()], subGoalRewards: [...rewards.values()],
  } }));
  const issues = referenceIssues(parsed);
  if (issues.length) throw new Error(`${issues.length}건의 중복 또는 참조 오류가 있습니다.\n${issues.slice(0, 8).map(issue => `${issue.location} — ${issue.message}`).join('\n')}`);
  const buildings = new Map(parsed.buildings.map(building => [building.id, building]));
  for (const recipe of parsed.recipes) {
    const violation = recipe.buildingId ? slotViolation(recipe, buildings.get(recipe.buildingId)) : undefined;
    if (violation) throw new Error(violation);
  }
  return parsed;
}
