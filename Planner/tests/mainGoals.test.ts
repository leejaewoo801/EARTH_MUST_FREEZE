import { describe, expect, it } from 'vitest';
import { addNode, createEditor, makeEntity, removeEntities, saveEntity } from '../src/model/editor';
import { sheetTierDisplay } from '../src/model/filters';
import { exportCsv, importCsv, referenceIssues } from '../src/model/interchange';
import { blockedPrerequisites, conditionLabels, moveRow, newObjective, removeObjective } from '../src/model/mainGoals';
import type { Condition, Objective } from '../src/model/mainGoals';
import { baseLevel } from '../src/model/research';
import { sample } from '../src/model/sample';
import { deserialize, emptyProject, serialize } from '../src/model/schema';

const research = { ...makeEntity(sample, 'research', '제련 연구'), levels: [baseLevel(), { ...baseLevel(), level: 1 }] };
const project = saveEntity(saveEntity(sample, 'research', research), 'subGoal', makeEntity(sample, 'subGoal', '별도 분야'));
const chapter = makeEntity(project, 'mainGoal', '첫 챕터');
const conditions: Condition[] = [
  { type: 'produce', itemId: 'iron', amount: 10, method: 'automatic' },
  { type: 'deliver', itemId: 'iron', amount: 2 },
  { type: 'receive', itemId: 'plate', amount: 1 },
  { type: 'build', buildingId: 'press', amount: 1 },
  { type: 'operate', buildingId: 'press', amount: 2 },
  { type: 'recipe', buildingId: 'press', recipeId: 'roll' },
  { type: 'connect', fromBuildingId: 'smelter', toBuildingId: 'press' },
  { type: 'milestone', milestoneId: 'm1' },
  { type: 'research', researchId: research.id, level: 1 },
  { type: 'unlockRegion', regionId: 'zone' },
  { type: 'visitRegion', regionId: 'zone' },
  { type: 'event', eventId: 'open', description: '메뉴, "열기"\n확인' },
];
function objective(id: string, ...prerequisites: string[]): Objective {
  return { ...newObjective([]), id, code: id, name: id, prerequisites, conditions: [conditions[0]!] };
}
const save = (objectives: Objective[]) => saveEntity(project, 'mainGoal', { ...chapter, objectives });

describe('메인 목표', () => {
  it('구형 프로젝트에 빈 목록만 추가하고 챕터 추가, 정렬, 삭제 이력을 독립적으로 관리한다', () => {
    const old = deserialize(JSON.stringify({ ...project, mainGoals: undefined, schemaVersion: 10 }));
    expect(old).toEqual(project);
    expect(emptyProject().mainGoals).toEqual([]);
    expect(chapter.code).toBe('MAIN-0001');
    expect(sheetTierDisplay(project, chapter, 4, 'exact')).toBe('normal');
    const editor = createEditor(old);
    editor.getState().update(p => saveEntity(p, 'mainGoal', chapter));
    editor.getState().undo();
    expect(editor.getState().project).toEqual(old);
    editor.getState().redo();
    expect(editor.getState().project.mainGoals).toEqual([chapter]);
    const first = save([]);
    const second = makeEntity(first, 'mainGoal', '두 번째');
    expect(second).toMatchObject({ code: 'MAIN-0002', chapterNumber: 2 });
    const both = saveEntity(first, 'mainGoal', second);
    const moved = { ...both, mainGoals: moveRow(both.mainGoals, 1, -1) };
    expect(deserialize(serialize(moved)).mainGoals).toEqual([second, chapter]);
    expect(removeEntities(both, 'mainGoal', new Set([second.id, chapter.id]))).toEqual(old);
    expect(() => addNode(first, { type: 'mainGoal', id: chapter.id }, { x: 0, y: 0 })).toThrow('시트');
    expect(() => saveEntity(first, 'mainGoal', { ...second, chapterNumber: 1 })).toThrow('챕터 번호');
    expect(() => saveEntity(first, 'mainGoal', { ...second, code: chapter.code })).toThrow('아이디');
  });

  it('모든 조건과 안내문, 소급 설정 및 복수 선행 목표를 파일과 CSV로 유지한다', () => {
    expect(conditions.map(row => row.type)).toEqual(Object.keys(conditionLabels));
    const rows = [objective('a'), objective('b'), { ...objective('c', 'a', 'b'), conditions, mode: 'OR' as const,
      tutorial: true, required: false, retroactive: true, guidance: '안내' }];
    const p = save(moveRow(rows, 2, -1));
    expect(referenceIssues(p)).toEqual([]);
    expect(deserialize(serialize(p))).toEqual(p);
    expect(importCsv(project, [exportCsv(p, 'mainGoals')])).toEqual(p);
    expect(removeObjective(rows, 'a')[1]?.prerequisites).toEqual(['b']);
    expect(blockedPrerequisites(rows, 'a')).toEqual(new Set(['a', 'c']));
    expect({ ...p, mainGoals: [] }).toEqual(project);
  });

  it('자기 참조, 중복, 순환 및 다른 챕터의 선행 목표를 편집과 불러오기에서 거부한다', () => {
    const rows = [objective('a'), objective('b', 'a'), objective('c', 'b')];
    expect(blockedPrerequisites(rows, 'a')).toEqual(new Set(['a', 'b', 'c']));
    for (const [bad, message] of [
      [objective('a', 'a'), '자기'], [objective('a', 'c'), '순환'], [objective('a', 'other'), '없는'],
      [objective('a', 'c', 'c'), '중복'], [{ ...objective('a'), code: 'b' }, '중복'],
    ] as const) {
      const objectives = [bad, ...rows.slice(1)];
      expect(() => save(objectives)).toThrow(message);
      expect(() => deserialize(serialize({ ...project, mainGoals: [{ ...chapter, objectives }] }))).toThrow(message);
    }
  });

  it('조건별 필수 입력과 대상, 수량, 연구 레벨 및 제작 건물을 검사한다', () => {
    expect(() => save([{ ...objective('a'), conditions: [] }])).toThrow('달성 조건');
    for (const c of [
      { type: 'produce', itemId: 'iron', amount: 0, method: 'manual' },
      { type: 'deliver', itemId: 'iron', amount: 1.5 },
      { type: 'operate', buildingId: 'missing', amount: 1 },
      { type: 'research', researchId: research.id, level: 2 },
      { type: 'recipe', buildingId: 'smelter', recipeId: 'roll' },
      { type: 'unlockRegion', regionId: ' ' }, { type: 'event', eventId: '', description: '' },
    ] satisfies Condition[]) expect(() => save([{ ...objective('x'), conditions: [c] }])).toThrow();
    const p = save([{ ...objective('a'), conditions }]);
    const missing = removeEntities(p, 'item', new Set(['iron']));
    expect(referenceIssues(missing).filter(issue => issue.ref?.type === 'mainGoal')).toHaveLength(2);
    expect(deserialize(serialize(missing)).mainGoals).toEqual(p.mainGoals);
  });
});
