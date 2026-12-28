import { describe, expect, it } from 'vitest';
import { addSubTier, removeCategory, renameCategory } from '../src/model/catalog';
import { createEditor, makeEntity, removeEntities, saveEntity, shiftEntityCodes } from '../src/model/editor';
import { sheetTierDisplay } from '../src/model/filters';
import { csvTables, exportCsv, importCsv, referenceIssues } from '../src/model/interchange';
import { pasteItems } from '../src/model/itemClipboard';
import { deserialize, emptyProject, serialize } from '../src/model/schema';
import { sample } from '../src/model/sample';
import { facilityCategory, initialGoalLevel, updateRewards } from '../src/model/subGoals';

function fixture() {
  const base = addSubTier(sample, 'm1', '정비', []);
  const building = { ...makeEntity(base, 'building', '재건 본부'), category: facilityCategory };
  const before = saveEntity(base, 'building', building);
  const goal = makeEntity(before, 'subGoal', '환경 복원');
  const tier = before.milestones.at(-1)!.id;
  const step = { level: 1, name: '기초 정화', description: '준비', unlockTierId: tier, rewardPercent: 1.5,
    requirements: [{ itemId: 'iron', amount: 20 }, { itemId: 'plate', amount: 50 }] };
  const row = { ...goal, facilityId: building.id, levels: [...goal.levels, step] };
  return { project: saveEntity(before, 'subGoal', row), before, row, step, building, tier };
}

describe('서브 목표', () => {
  it('이전 프로젝트에 빈 목록과 보상 세 개만 추가하고 메인 마일스톤과 독립적으로 관리한다', () => {
    const old = { ...sample, schemaVersion: 9, subGoals: undefined, catalog: { ...sample.catalog, subGoalRewards: undefined } };
    const loaded = deserialize(JSON.stringify(old));
    expect(loaded).toEqual(sample);
    expect(loaded.catalog.subGoalRewards.map(row => row.name)).toEqual(['연구 납품 요구량 감소(%)', '자원 추가 추출 확률 증가(%)', '인벤토리 용량 증가(%)']);
    const { project, before, row } = fixture();
    expect({ ...project, subGoals: [] }).toEqual(before);
    expect(row.code).toBe('SUB-0001');
    expect(row.levels[0]).toEqual(initialGoalLevel());
    expect(makeEntity(project, 'subGoal', '다음').code).toBe('SUB-0002');
    expect(shiftEntityCodes(project, 'subGoal', new Set([row.id]), 1).subGoals[0]?.code).toBe('SUB-0002');
    expect(() => saveEntity(project, 'subGoal', { ...row, id: 'duplicate' })).toThrow('아이디');
    expect(sheetTierDisplay(project, row, 1, 'exact')).toBe('normal');
    expect(sheetTierDisplay(project, row, 2, 'exact')).toBe('hide');
    expect(removeEntities(project, 'subGoal', new Set([row.id]))).toEqual(before);
    expect(deserialize(serialize(project))).toEqual(project);
  });

  it('단계 번호, 초기 상태, 이름, 수량, 누적 수치 및 연결 대상을 검증한다', () => {
    const { row, step, project } = fixture();
    const first = initialGoalLevel();
    const edit = (patch: Partial<typeof row>) => saveEntity(project, 'subGoal', { ...row, ...patch });
    expect(() => edit({ levels: [] })).toThrow('Lv.0');
    expect(() => edit({ levels: [step] })).toThrow('연속');
    expect(() => edit({ levels: [{ ...first, requirements: step.requirements }] })).toThrow('Lv.0');
    expect(() => edit({ levels: [{ ...first, rewardPercent: 1 }] })).toThrow('Lv.0');
    expect(() => edit({ levels: [first, { ...step, name: ' ' }] })).toThrow('이름');
    expect(() => edit({ levels: [...row.levels, { ...step, level: 2, rewardPercent: 0 }] })).toThrow('이전 단계');
    for (const rewardPercent of [-1, NaN, Infinity]) expect(() => edit({ levels: [first, { ...step, rewardPercent }] })).toThrow('누적 보상');
    for (const amount of [0, -1, 1.5]) expect(() => edit({ levels: [first, { ...step, requirements: [{ itemId: 'iron', amount }] }] })).toThrow('양의 정수');
    expect(() => edit({ levels: [first, { ...step, requirements: [...step.requirements, ...step.requirements] }] })).toThrow('한 번만');
    expect(() => edit({ facilityId: 'press' })).toThrow('문명 재건 시설');
    expect(() => edit({ rewardId: 'missing' })).toThrow('보상');
    const invalid = { ...row, facilityId: 'missing', rewardId: 'missing', levels: [first, { ...step,
      unlockTierId: 'missing', requirements: [{ itemId: 'lost', amount: 1 }] }] };
    expect(referenceIssues({ ...project, subGoals: [invalid] }).filter(issue => issue.ref?.type === 'subGoal')).toHaveLength(4);
    expect(() => deserialize(serialize({ ...project, subGoals: [{ ...row, levels: [first, step, step] }] }))).toThrow('연속');
  });

  it('아이템 잘라내기와 복원, 건물 재분류, 참조 삭제, 실행 취소를 처리한다', () => {
    const { project, row, building, tier } = fixture();
    const cut = removeEntities(project, 'item', new Set(['iron']));
    expect(cut.subGoals[0]?.levels[1]?.requirements).toHaveLength(1);
    expect(pasteItems(cut, { items: project.items.filter(item => item.id === 'iron'), source: project }).project.subGoals).toEqual([row]);
    expect(removeEntities(project, 'building', new Set([building.id])).subGoals[0]?.facilityId).toBeNull();
    expect(saveEntity(project, 'building', { ...building, category: '가공 건물' }).subGoals[0]?.facilityId).toBeNull();
    expect(renameCategory(project, facilityCategory, '일반 시설', 'building').subGoals[0]?.facilityId).toBeNull();
    expect(removeCategory(project, facilityCategory, 'building').subGoals[0]?.facilityId).toBeNull();
    const editor = createEditor(project);
    editor.getState().update(p => removeEntities(p, 'milestone', new Set([tier])));
    expect(editor.getState().project.subGoals[0]?.levels[1]?.unlockTierId).toBeNull();
    editor.getState().undo();
    expect(editor.getState().project).toEqual(project);
  });

  it('보상 이름 변경과 선택을 파일 및 CSV에 보존한다', () => {
    const { project, row } = fixture();
    const added = updateRewards(project, [...project.catalog.subGoalRewards, { id: 'heat', name: '효율' }]);
    const changed = saveEntity(added, 'subGoal', { ...row, rewardId: 'heat' });
    const renamed = updateRewards(changed, changed.catalog.subGoalRewards.map(entry => entry.id === 'heat' ? { ...entry, name: '난방 효율' } : entry));
    expect(renamed.subGoals[0]?.rewardId).toBe('heat');
    expect(deserialize(serialize(renamed))).toEqual(renamed);
    const copied = importCsv(emptyProject(), csvTables.map(key => exportCsv(renamed, key)));
    expect(copied.subGoals).toEqual(renamed.subGoals);
    expect(copied.catalog.subGoalRewards).toEqual(renamed.catalog.subGoalRewards);
  });
});
