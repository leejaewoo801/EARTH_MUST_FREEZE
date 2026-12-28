import { z } from 'zod';
import type { Project } from './schema';

const id = z.string().trim().min(1, '아이디 또는 선택 항목을 확인하세요.');
const amount = z.int('요구 수량은 양의 정수로 입력하세요.').positive('요구 수량은 양의 정수로 입력하세요.');
const conditionSchema = z.discriminatedUnion('type', [
  z.object({ type: z.literal('produce'), itemId: id, amount, method: z.enum(['all', 'manual', 'automatic']) }),
  z.object({ type: z.literal('deliver'), itemId: id, amount }),
  z.object({ type: z.literal('receive'), itemId: id, amount }),
  z.object({ type: z.literal('build'), buildingId: id, amount }),
  z.object({ type: z.literal('operate'), buildingId: id, amount }),
  z.object({ type: z.literal('recipe'), buildingId: id, recipeId: id }),
  z.object({ type: z.literal('connect'), fromBuildingId: id, toBuildingId: id }),
  z.object({ type: z.literal('milestone'), milestoneId: id }),
  z.object({ type: z.literal('research'), researchId: id, level: z.int().positive() }),
  z.object({ type: z.literal('unlockRegion'), regionId: id }),
  z.object({ type: z.literal('visitRegion'), regionId: id }),
  z.object({ type: z.literal('event'), eventId: id, description: z.string() }),
]);
export type Condition = z.infer<typeof conditionSchema>;
export const conditionLabels: Record<Condition['type'], string> = {
  produce: '아이템 생산', deliver: '아이템 납품', receive: '아이템 입고', build: '건물 건설',
  operate: '건물 가동', recipe: '제작법 설정', connect: '건물 연결', milestone: '마일스톤 달성',
  research: '연구 완료', unlockRegion: '지역 개방', visitRegion: '지역 방문', event: '특정 행동 수행',
};
export const methods = { all: '전체', manual: '수동', automatic: '자동' };

export function newCondition(type: Condition['type']): Condition {
  switch (type) {
    case 'produce': return { type, itemId: '', amount: 1, method: 'all' };
    case 'deliver': case 'receive': return { type, itemId: '', amount: 1 };
    case 'build': case 'operate': return { type, buildingId: '', amount: 1 };
    case 'recipe': return { type, buildingId: '', recipeId: '' };
    case 'connect': return { type, fromBuildingId: '', toBuildingId: '' };
    case 'milestone': return { type, milestoneId: '' };
    case 'research': return { type, researchId: '', level: 1 };
    case 'unlockRegion': case 'visitRegion': return { type, regionId: '' };
    case 'event': return { type, eventId: '', description: '' };
  }
}

export const objectiveSchema = z.object({
  id, code: id, name: z.string().trim().min(1, '목표 이름을 입력하세요.'), description: z.string(), guidance: z.string(),
  required: z.boolean(), tutorial: z.boolean(), retroactive: z.boolean(),
  prerequisites: z.array(id), mode: z.enum(['AND', 'OR']),
  conditions: z.array(conditionSchema).min(1, '달성 조건을 하나 이상 추가하세요.'),
});
export type Objective = z.infer<typeof objectiveSchema>;

export function newObjective(rows: Objective[]): Objective {
  const codes = new Set(rows.map(row => row.code.trim()));
  let n = rows.length + 1;
  const code = () => 'OBJ-' + String(n).padStart(4, '0');
  while (codes.has(code())) n++;
  return { id: crypto.randomUUID(), code: code(), name: '', description: '', guidance: '', required: true,
    tutorial: false, retroactive: false, prerequisites: [], mode: 'AND', conditions: [] };
}

// 선행 관계는 표시 순서나 사용자가 편집하는 코드와 독립적인 내부 ID로 연결한다.
function successorMap(rows: Objective[]) {
  const successors = new Map<string, string[]>();
  for (const row of rows) for (const prior of row.prerequisites) {
    const list = successors.get(prior) ?? [];
    list.push(row.id);
    successors.set(prior, list);
  }
  return successors;
}

export function blockedPrerequisites(rows: Objective[], selected: string) {
  const successors = successorMap(rows);
  const blocked = new Set([selected]);
  for (const id of blocked) for (const next of successors.get(id) ?? []) blocked.add(next);
  return blocked;
}

function graphError(rows: Objective[]) {
  const ids = new Set(rows.map(row => row.id));
  if (ids.size !== rows.length || new Set(rows.map(row => row.code)).size !== rows.length) return '세부 목표 아이디가 중복됩니다.';
  const remaining = new Map(rows.map(row => [row.id, row.prerequisites.length]));
  const successors = successorMap(rows);
  for (const row of rows) {
    if (new Set(row.prerequisites).size !== row.prerequisites.length) return '선행 목표가 중복됩니다.';
    for (const prior of row.prerequisites) {
      if (prior === row.id) return '자기 자신을 선행 목표로 선택할 수 없습니다.';
      if (!ids.has(prior)) return '현재 챕터에 없는 선행 목표입니다.';
    }
  }
  // 선행 목표가 없는 지점부터 제거한 뒤 남은 연결이 있으면 순환이다.
  const ready = rows.filter(row => !row.prerequisites.length).map(row => row.id);
  for (const id of ready) for (const next of successors.get(id) ?? []) {
    const count = remaining.get(next)! - 1;
    remaining.set(next, count);
    if (!count) ready.push(next);
  }
  if (ready.length !== rows.length) return '선행 목표가 순환합니다.';
}

export const chapterSchema = z.object({
  id, code: id, name: z.string().trim().min(1, '챕터 이름을 입력하세요.'), description: z.string(),
  chapterNumber: z.int().nonnegative(), tutorial: z.boolean(), objectives: z.array(objectiveSchema),
}).superRefine((row, ctx) => {
  const message = graphError(row.objectives);
  if (message) ctx.addIssue({ code: 'custom', message });
});
export type Chapter = z.infer<typeof chapterSchema>;

export function moveRow<T>(rows: T[], index: number, delta: -1 | 1) {
  const dest = index + delta;
  if (index < 0 || index >= rows.length || dest < 0 || dest >= rows.length) return rows;
  const next = rows.slice();
  next.splice(dest, 0, ...next.splice(index, 1));
  return next;
}

export function removeObjective(rows: Objective[], id: string) {
  return rows.filter(row => row.id !== id).map(row => ({ ...row, prerequisites: row.prerequisites.filter(prior => prior !== id) }));
}

export function conditionTargets(project: Project, c: Condition) {
  const building = (id: string) => project.buildings.find(b => b.id === id);
  switch (c.type) {
    case 'produce': case 'receive': case 'deliver': return [project.items.find(row => row.id === c.itemId)];
    case 'operate': case 'build': return [building(c.buildingId)];
    case 'recipe': return [building(c.buildingId), project.recipes.find(row => row.id === c.recipeId)];
    case 'connect': return [building(c.fromBuildingId), building(c.toBuildingId)];
    case 'research': return [project.research.find(row => row.id === c.researchId)];
    case 'milestone': return [project.milestones.find(row => row.id === c.milestoneId)];
    default: return [];
  }
}

export function chapterIssues(project: Project, chapter: Chapter) {
  const errors: string[] = [];
  if (project.mainGoals.some(row => row.id !== chapter.id && row.chapterNumber === chapter.chapterNumber)) {
    errors.push('이미 사용 중인 챕터 번호입니다.');
  }
  for (const [index, objective] of chapter.objectives.entries()) for (const c of objective.conditions) {
    const label = (index + 1) + '번째 세부 목표 · ' + objective.name + ' · ' + conditionLabels[c.type];
    if (conditionTargets(project, c).some(row => !row)) errors.push(label + ' 대상이 누락되었습니다. 다시 선택하세요.');
    else if (c.type === 'research' && !project.research.find(row => row.id === c.researchId)?.levels.some(l => l.level === c.level)) {
      errors.push(label + '의 요구 레벨을 확인하세요.');
    } else if (c.type === 'recipe' && project.recipes.find(row => row.id === c.recipeId)?.buildingId !== c.buildingId) {
      errors.push(label + '의 건물과 제작법이 일치하지 않습니다.');
    }
  }
  return errors;
}

export function validateChapter(project: Project, chapter: Chapter) {
  if (!Number.isSafeInteger(chapter.chapterNumber) || chapter.chapterNumber < 0) throw new Error('챕터 번호는 0 이상의 정수로 입력하세요.');
  const parsed = chapterSchema.safeParse(chapter);
  if (!parsed.success) {
    const issue = parsed.error.issues[0]!;
    const [, index, field, condition, key] = issue.path;
    const prefix = typeof index === 'number' ? (index + 1) + '번째 세부 목표 · ' : '';
    const detail = field === 'conditions' && typeof condition === 'number'
      ? (condition + 1) + '번째 조건의 ' + (key === 'amount' ? '요구 수량은 양의 정수로 입력하세요.' : '대상 또는 ID를 확인하세요.')
      : issue.message;
    throw new Error(prefix + detail);
  }
  const error = chapterIssues(project, parsed.data)[0];
  if (error) throw new Error(error);
  return parsed.data;
}
