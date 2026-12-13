import { describe, expect, it } from 'vitest';
import { validateProject } from '../src/model/analysis';
import { addSubTier } from '../src/model/catalog';
import { createEditor, makeEntity, removeEntities, saveEntity } from '../src/model/editor';
import { sheetTierDisplay } from '../src/model/filters';
import { csvTables, exportCsv, importCsv, referenceIssues } from '../src/model/interchange';
import { pasteItems } from '../src/model/itemClipboard';
import { baseLevel, canStartLevel, effectDisplayValue, effectStoredValue, effectSummary } from '../src/model/research';
import { appendLevel, draftLevel, readLevel, removeLastLevel } from '../src/model/researchDraft';
import { sample } from '../src/model/sample';
import { deserialize, emptyProject, serialize } from '../src/model/schema';
import type { Research, ResearchLevel } from '../src/model/schema';

const definitions = sample.catalog.researchEffects;

function fixture() {
  const data = addSubTier(addSubTier(sample, 'm1', '시작', []), 'm2', '고급', []);
  const first = data.milestones.at(-2)!.id;
  const second = data.milestones.at(-1)!.id;
  const row: Research = {
    ...makeEntity(data, 'research', '다단계 기술'), description: '설명, "테스트"\n두 번째 줄',
    researchBuildingId: 'press', targetBuildingIds: ['press', 'smelter'],
    levels: [
      { ...baseLevel(), effects: [{ type: 'ProductionSpeed', value: 1 }] },
      { level: 1, unlockTierId: first, requirements: [{ itemId: 'iron', amount: 12 }, { itemId: 'plate', amount: 30 }],
        effects: [{ type: 'ProductionSpeed', value: 1.25 }, { type: 'ProductionYield', value: 1 }] },
      { level: 2, unlockTierId: second, requirements: [{ itemId: 'plate', amount: 45 }],
        effects: [{ type: 'ProductionSpeed', value: 1.5 }, { type: 'ProductionYield', value: 1.25 }, { type: 'TransportCapacity', value: 120 }] },
    ],
  };
  return { data, row, first, second, project: saveEntity(data, 'research', row) };
}

describe('연구 레벨 편집', () => {
  it('Lv.0에서 시작해 효과만 독립적으로 복사하고 마지막 단계부터 삭제한다', () => {
    const row = makeEntity(sample, 'research', '실험');
    expect(row.levels).toEqual([baseLevel()]);
    let drafts = row.levels.map(level => draftLevel(level, definitions));
    expect(removeLastLevel(drafts)).toBe(drafts);
    drafts[0]!.effects.push({ type: 'ProductionYield', value: '115' });
    drafts = appendLevel(drafts);
    drafts[1]!.effects[0]!.value = '175';
    drafts[1]!.unlockTierId = 'm1';
    drafts[1]!.requirements = [{ itemId: 'iron', amount: '10' }];
    drafts = appendLevel(drafts);
    expect(drafts[0]!.effects[0]!.value).toBe('115');
    expect(readLevel(drafts[2]!, definitions)).toEqual({ ...baseLevel(), level: 2, effects: [{ type: 'ProductionYield', value: 1.75 }] });
    expect(readLevel(drafts[2]!, definitions)).not.toHaveProperty('id');
    for (let i = 0; i < 120; i++) drafts = appendLevel(drafts);
    expect(removeLastLevel(drafts).at(-1)?.level).toBe(121);
  });

  it('앞 단계를 완료하고 해당 마일스톤에 도달한 경우에만 다음 레벨을 시작한다', () => {
    const { project, row, first, second } = fixture();
    expect(canStartLevel(row, 0, -1, new Set())).toBe(false);
    expect(canStartLevel(row, 1, 0, new Set([first]))).toBe(true);
    expect(canStartLevel(row, 2, 0, new Set([first, second]))).toBe(false);
    expect(canStartLevel(row, 2, 1, new Set([first]))).toBe(false);
    expect(canStartLevel(row, 2, 1, new Set([first, second]))).toBe(true);
    expect(canStartLevel(row, 3, 2, new Set())).toBe(false);
    expect(sheetTierDisplay(project, row, 1, 'exact')).toBe('normal');
    expect(sheetTierDisplay(project, row, 2, 'exact')).toBe('normal');
    expect(sheetTierDisplay(project, row, 0, 'exact')).toBe('hide');
  });

  it('백분율은 최종 배율로, 운송량은 분당 개수로 변환하고 매번 같은 값을 복원한다', () => {
    for (const type of ['ProductionSpeed', 'ProductionYield'] as const) {
      const unit = definitions.find(row => row.id === type)!.unit;
      expect(effectDisplayValue(unit, 1.15)).toBe(115);
      expect(effectStoredValue(unit, '125.5')).toBe(1.255);
      expect(effectStoredValue(unit, '150')).toBe(1.5);
    }
    expect(effectStoredValue('개/min', '180')).toBe(180);
    const { row } = fixture();
    expect(row.levels.map(level => readLevel(draftLevel(level, definitions), definitions))).toEqual(row.levels);
    expect(effectSummary(row, definitions)).toBe('생산 속도, 생산 수율, 운송량');
  });

  it('기본 단계와 연속 번호, 중복, 수량, 효과 단위와 건물 참조를 검증한다', () => {
    const { row, data } = fixture();
    const save = (changes: Partial<Research>) => saveEntity(data, 'research', { ...row, ...changes });
    const level = (changes: Partial<ResearchLevel>) => save({ levels: [baseLevel(), { ...row.levels[1]!, ...changes }] });
    expect(() => save({ levels: [] })).toThrow('Lv.0');
    expect(() => save({ levels: row.levels.slice(1) })).toThrow('Lv.0');
    expect(() => save({ levels: [{ ...baseLevel(), unlockTierId: 'm1' }] })).toThrow('Lv.0');
    expect(() => save({ levels: [{ ...baseLevel(), requirements: row.levels[1]!.requirements }] })).toThrow('Lv.0');
    for (const number of [0, 2, 3]) expect(() => level({ level: number })).toThrow('연속');
    expect(() => level({ effects: [...row.levels[1]!.effects, ...row.levels[1]!.effects] })).toThrow('한 번만');
    for (const amount of [0, -1, 1.5, Infinity, NaN]) {
      expect(() => level({ requirements: [{ itemId: 'iron', amount }] })).toThrow('양의 정수');
      expect(() => level({ effects: [{ type: 'TransportCapacity', value: amount }] })).toThrow('양의 정수');
    }
    for (const value of [0, -1, Infinity, NaN]) {
      expect(() => level({ effects: [{ type: 'ProductionSpeed', value }] })).toThrow('백분율');
      expect(() => level({ effects: [{ type: 'ProductionYield', value }] })).toThrow('백분율');
    }
    expect(() => save({ researchBuildingId: 'unknown' })).toThrow('담당 연구 건물');
    expect(() => save({ targetBuildingIds: ['unknown'] })).toThrow('대상 건물');
    expect(() => save({ targetBuildingIds: ['press', 'press'] })).toThrow('한 번만');
    expect(() => level({ unlockTierId: 'unknown' })).toThrow('마일스톤');
    expect(() => level({ requirements: [{ itemId: 'unknown', amount: 1 }] })).toThrow('아이템');
    expect(() => deserialize(serialize({ ...data, research: [{ ...row, levels: [baseLevel(), row.levels[2]!] }] }))).toThrow('연속');
  });

  it('여러 단계의 참조를 삭제·복원하고 연구 변경 시 다른 데이터는 그대로 유지한다', () => {
    const { project, data, row, second } = fixture();
    expect({ ...project, research: [] }).toEqual(data);
    expect(removeEntities(project, 'research', new Set([row.id]))).toEqual(data);
    const cut = removeEntities(project, 'item', new Set(['plate']));
    expect(cut.research[0]?.levels.map(entry => entry.requirements.length)).toEqual([0, 1, 0]);
    expect(pasteItems(cut, { items: project.items.filter(item => item.id === 'plate'), source: project }).project.research).toEqual([row]);
    const store = createEditor(project);
    store.getState().update(p => removeEntities(p, 'building', new Set(['press'])));
    expect(store.getState().project.research[0]).toMatchObject({ researchBuildingId: null, targetBuildingIds: ['smelter'] });
    store.getState().update(p => removeEntities(p, 'milestone', new Set(['m1'])));
    expect(store.getState().project.research[0]?.levels.map(level => level.unlockTierId)).toEqual([null, null, second]);
    expect(referenceIssues(store.getState().project)).toEqual([]);
    store.getState().undo();
    store.getState().undo();
    expect(store.getState().project).toEqual(project);
  });

  it('이전 연구의 ID와 참조 및 효과는 Lv.1에 한 번만 이전하며 소수 수량은 보존해 알린다', () => {
    const { data, first } = fixture();
    const original = { id: 'tech', code: 'ST-04', name: '기존 연구', description: '설명', category: '시험',
      unlockTierId: first, requirements: [{ itemId: 'plate', amount: 3.5 }], effects: { ProductionYield: 1.2 } };
    const loaded = deserialize(JSON.stringify({ ...data, schemaVersion: 6, research: [original] }));
    expect(loaded.research[0]).toEqual({
      id: 'tech', code: 'ST-04', name: '기존 연구', description: '설명', category: '시험',
      researchBuildingId: null, targetBuildingIds: [], levels: [baseLevel(), { level: 1, unlockTierId: first,
        requirements: original.requirements, effects: [{ type: 'ProductionYield', value: 1.2 }] }],
    });
    expect(validateProject(loaded).some(issue => issue.ref?.id === 'tech' && issue.message.includes('양의 정수'))).toBe(true);
    expect(deserialize(serialize(loaded))).toEqual(loaded);
    expect(deserialize(JSON.stringify({ ...loaded, schemaVersion: 6 }))).toEqual(loaded);
    expect({ ...loaded, research: [] }).toEqual(data);
    const missing = deserialize(JSON.stringify({ ...data, schemaVersion: 5, research: [{ ...original,
      unlockTierId: 'gone', requirements: [{ itemId: 'lost', amount: 1 }], effects: [], researchBuildingId: 'missing', targetBuildingIds: ['absent'] }] }));
    expect(referenceIssues(missing).filter(issue => issue.ref?.id === 'tech')).toHaveLength(4);
  });

  it('프로젝트와 CSV는 모든 레벨과 건물 연결을 보존하고 구형 연구 CSV도 가져온다', () => {
    const { project, data } = fixture();
    expect(deserialize(serialize(project))).toEqual(project);
    expect(importCsv(emptyProject(), csvTables.map(key => exportCsv(project, key))).research).toEqual(project.research);
    const old = 'id,name,description,code,category,unlockTierId,requirements\r\nold,시험,,S1,연구,m1,"[{""itemId"":""wire"",""amount"":4}]"';
    expect(importCsv(data, [old]).research[0]?.levels).toEqual([baseLevel(),
      { level: 1, unlockTierId: 'm1', requirements: [{ itemId: 'wire', amount: 4 }], effects: [] }]);
  });
});
