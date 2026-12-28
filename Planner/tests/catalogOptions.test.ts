import { describe, expect, it } from 'vitest';
import { addCategory, buildingRule, removeCategory, removeResearchEffect, renameCategory, saveResearchEffect, setBuildingRule } from '../src/model/catalog';
import { createEditor, makeEntity, saveEntity } from '../src/model/editor';
import { exportCsv, importCsv, referenceIssues } from '../src/model/interchange';
import { baseLevel, effectSummary } from '../src/model/research';
import { draftLevel, readLevel } from '../src/model/researchDraft';
import { deserialize, emptyProject, serialize } from '../src/model/schema';
import { sample } from '../src/model/sample';

function customResearch() {
  const data = saveResearchEffect(emptyProject(), '소비 전력', 'kW');
  const type = data.catalog.researchEffects.at(-1)!.id;
  const levels = [1.5, 2, 3].map((value, level) => ({ ...baseLevel(), level,
    effects: [{ type, value }, { type: 'ProductionSpeed', value: 1.25 }] }));
  const row = { ...makeEntity(data, 'research', '시험'), levels };
  return { project: saveEntity(data, 'research', row), row, type };
}

describe('선택 목록의 연구 효과', () => {
  it('버전 8에서는 기본 세 효과와 기존 분류 및 연구 값을 복원하고 빈 목록은 그대로 저장한다', () => {
    const row = { ...makeEntity(sample, 'research', '구형'), category: '자원', levels: [
      { ...baseLevel(), effects: [{ type: 'TransportCapacity', value: 60 }] },
    ] };
    const old = deserialize(JSON.stringify({ ...sample, schemaVersion: 8, research: [row], catalog: {
      ...sample.catalog, researchCategories: ['미지정', '자원'], researchEffects: undefined, buildingCategoryRules: undefined,
    } }));
    expect(old.schemaVersion).toBe(11);
    expect(old.catalog.researchEffects.map(def => def.label)).toEqual(['생산 속도', '생산 수율', '운송량']);
    expect(old.research[0]).toEqual(row);
    expect(old.catalog.researchCategories).toEqual(['미지정', '자원']);
    expect(buildingRule(old, '생산 건물')).toMatchObject({ limitNewConstruction: false, penalizeExistingFacilities: false });
    const cleared = old.catalog.researchEffects.reduce((p, effect) => removeResearchEffect(p, effect.id), old);
    expect(deserialize(serialize(cleared)).catalog.researchEffects).toEqual([]);
    expect(cleared.research[0]?.levels).toEqual([baseLevel()]);
  });

  it('이름은 참조를 유지하고 단위 변경은 모든 레벨의 표시 숫자를 유지한다', () => {
    const { project, row, type } = customResearch();
    const renamed = saveResearchEffect(project, '처리 전력', 'kW', type);
    expect(renamed.research).toBe(project.research);
    expect(effectSummary(row, renamed.catalog.researchEffects)).toBe('생산 속도, 처리 전력');
    const changed = saveResearchEffect(renamed, '전력 비율', '%', type);
    const definitions = changed.catalog.researchEffects;
    const levels = changed.research[0]!.levels;
    expect(levels.map(level => level.effects[0]?.value)).toEqual([0.015, 0.02, 0.03]);
    const draft = draftLevel(levels[0]!, definitions);
    expect(draft.effects[0]?.value).toBe('1.5');
    expect(readLevel(draft, definitions)).toEqual(levels[0]);
    expect(() => saveResearchEffect(changed, '처리량', '개/min', type)).toThrow('양의 정수');
    expect(saveResearchEffect(changed, '소비 전력', 'kW', type)).toEqual(project);
    expect(deserialize(serialize(changed))).toEqual(changed);
  });

  it('중복 이름, 빈 이름, 누락된 효과 및 잘못된 수치를 거절한다', () => {
    const { project, row, type } = customResearch();
    expect(() => saveResearchEffect(project, '   ', '')).toThrow('이름');
    expect(() => saveResearchEffect(project, ' 생산 수율 ', '%', type)).toThrow('이미 등록');
    expect(() => saveResearchEffect(project, '소비 전력', '개/min')).toThrow('이미 등록');
    expect(() => saveEntity(emptyProject(), 'research', row)).toThrow('등록되지 않은');
    expect(() => saveEntity(project, 'research', { ...row, levels: [{ ...baseLevel(), effects: [{ type, value: -1 }] }] })).toThrow('0 이상');
    const missing = { ...project, catalog: emptyProject().catalog };
    expect(() => deserialize(serialize(missing))).toThrow('등록되지 않은');
    expect(referenceIssues(missing)[0]?.message).toContain('등록되지 않은');
  });

  it('일반 효과의 Lv.0 값 0을 파일, 편집, 단위 변경 및 CSV에서 보존하고 빈 입력과 구분한다', () => {
    const { project, row, type } = customResearch();
    const levels = [0, 1, 2].map(level => ({ ...baseLevel(), level, effects: [{ type, value: level }] }));
    const data = saveEntity(project, 'research', { ...row, levels });
    const changed = saveResearchEffect(data, '최대 레벨', 'Lv.', type);
    const defs = changed.catalog.researchEffects;
    expect(deserialize(serialize(changed))).toEqual(changed);
    expect(referenceIssues(changed)).toEqual([]);
    expect(importCsv(emptyProject(), [exportCsv(changed, 'research')])).toEqual(changed);
    const draft = draftLevel(levels[0]!, defs);
    expect(draft.effects[0]?.value).toBe('0');
    expect(readLevel(draft, defs)).toEqual(levels[0]);
    for (const value of ['', '   ']) {
      expect(() => readLevel({ ...draft, effects: [{ type, value }] }, defs)).toThrow('값을 입력');
    }
    expect(() => saveResearchEffect(changed, '효율', '%', type)).toThrow('백분율');
    expect(() => saveResearchEffect(changed, '수량', '개/min', type)).toThrow('양의 정수');
    expect(() => saveEntity(changed, 'research', { ...row, levels: [baseLevel(), { ...levels[0]!, level: 1 }] })).toThrow('0보다 큰');
  });

  it('사용 중인 효과만 지우고 실행 취소 시 정의와 각 단계의 값을 함께 복원한다', () => {
    const { project, type } = customResearch();
    const store = createEditor(project);
    store.getState().update(p => removeResearchEffect(p, type));
    const changed = store.getState().project;
    expect(referenceIssues(changed)).toEqual([]);
    expect(changed.research[0]?.levels.map(level => level.effects)).toEqual(Array(3).fill([{ type: 'ProductionSpeed', value: 1.25 }]));
    store.getState().undo();
    expect(store.getState().project).toEqual(project);
    store.getState().redo();
    expect(store.getState().project).toEqual(changed);
  });

  it('새 연구 CSV에 사용한 효과 정의를 함께 싣고 이전 형식도 읽는다', () => {
    const { project } = customResearch();
    const renamed = saveResearchEffect(project, '가동 속도', '%', 'ProductionSpeed');
    const value = exportCsv(renamed, 'research');
    expect(importCsv(emptyProject(), [value])).toEqual(renamed);
    expect(() => importCsv(project, [value])).toThrow('기존 정의');
    const legacy = 'id,name,description,code,category,researchBuildingId,targetBuildingIds,levels\r\nold,이전,,R1,미지정,,[],"[{""level"":0}]"';
    expect(importCsv(emptyProject(), [legacy]).research[0]?.levels).toEqual([baseLevel()]);
  });
});

describe('건물 분류별 위험도 설정', () => {
  it('개별 체크, 이름 변경, 삭제, 동일 이름 재등록 및 실행 취소를 독립적으로 처리한다', () => {
    const store = createEditor(addCategory(sample, '동력 시설', 'building'));
    const { update, undo } = store.getState();
    update(p => setBuildingRule(p, '미지정', 'penalizeExistingFacilities', true));
    update(p => setBuildingRule(p, '동력 시설', 'limitNewConstruction', true));
    update(p => setBuildingRule(p, '동력 시설', 'penalizeExistingFacilities', true));
    update(p => setBuildingRule(p, '동력 시설', 'penalizeExistingFacilities', false));
    update(p => renameCategory(p, '동력 시설', '발전 시설', 'building'));
    const renamed = store.getState().project;
    expect(buildingRule(renamed, '발전 시설')).toMatchObject({ limitNewConstruction: true, penalizeExistingFacilities: false });
    expect(buildingRule(renamed, '미지정')).toMatchObject({ limitNewConstruction: false, penalizeExistingFacilities: true });
    expect(deserialize(serialize(renamed))).toEqual(renamed);
    update(p => removeCategory(p, '발전 시설', 'building'));
    expect(buildingRule(store.getState().project, '미지정')).toEqual(buildingRule(renamed, '미지정'));
    update(p => addCategory(p, '발전 시설', 'building'));
    expect(buildingRule(store.getState().project, '발전 시설').limitNewConstruction).toBe(false);
    undo();
    undo();
    expect(store.getState().project).toEqual(renamed);
  });
});
