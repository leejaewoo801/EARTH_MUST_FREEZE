import { describe, expect, it } from 'vitest';
import { createEditor, makeEntity, removeEntities, saveEntity } from '../src/model/editor';
import { buildingArea, buildingsUsingItem, parseBuildingSize } from '../src/model/entityOptions';
import { csvTables, exportCsv, importCsv, referenceIssues } from '../src/model/interchange';
import { pasteItems } from '../src/model/itemClipboard';
import { sample } from '../src/model/sample';
import { deserialize, emptyProject, SCHEMA_VERSION, serialize } from '../src/model/schema';

const materials = [{ itemId: 'plate', amount: 12 }, { itemId: 'wire', amount: 5 }];

describe('건물 크기', () => {
  it('기존 프로젝트와 CSV는 1 × 1로 열고 새 크기와 건설 재료를 함께 저장한다', () => {
    const previous = { ...sample, schemaVersion: 7, buildings: sample.buildings.map(row =>
      ({ ...row, sizeX: undefined, sizeZ: undefined, requirements: materials })) };
    const loaded = deserialize(JSON.stringify(previous));
    expect(loaded.schemaVersion).toBe(SCHEMA_VERSION);
    expect(loaded.buildings[0]).toMatchObject({ sizeX: 1, sizeZ: 1, requirements: materials });
    const oldCsv = exportCsv(loaded, 'buildings').replace(/,sizeX,sizeZ|,1,1(?=\r\n|$)/g, '');
    expect(importCsv(emptyProject(), csvTables.map(key => key === 'buildings' ? oldCsv : exportCsv(loaded, key))).buildings).toEqual(loaded.buildings);
    const project = saveEntity(loaded, 'building', { ...loaded.buildings[0]!, sizeX: 2, sizeZ: 5 });
    expect(project.buildings[1]).toEqual(loaded.buildings[1]);
    expect(project.nodes).toEqual(loaded.nodes);
    expect(project.edges).toEqual(loaded.edges);
    expect(deserialize(serialize(project))).toEqual(project);
    expect(importCsv(emptyProject(), csvTables.map(key => exportCsv(project, key))).buildings).toEqual(project.buildings);
  });

  it('건물은 두 축 모두 양의 정수여야 하고 그리드 점유 면적은 X와 Z를 곱한다', () => {
    const row = makeEntity(sample, 'building', '창고');
    expect(row).toMatchObject({ sizeX: 1, sizeZ: 1 });
    expect(buildingArea(2, 2)).toBe(4n);
    expect(buildingArea(3, 5)).toBe(15n);
    expect(parseBuildingSize(' 12 ')).toBe(12);
    for (const value of ['', ' ', '0', '-1', '1.5', '2e1', '2칸', '9007199254740992']) {
      expect(() => parseBuildingSize(value)).toThrow('1 이상의 정수');
    }
    for (const invalid of [{ sizeZ: 0 }, { sizeX: -2 }, { sizeZ: 1.5 }]) {
      const building = { ...row, ...invalid };
      expect(() => saveEntity(sample, 'building', building)).toThrow('건물 크기');
      expect(() => deserialize(JSON.stringify({ ...sample, buildings: [building] }))).toThrow('buildings.0.size');
    }
  });
});

describe('건설 재료', () => {
  it('건설 재료는 제작 슬롯과 무관하고 건물별 필요 수량을 이름순으로 조회한다', () => {
    const building = makeEntity(sample, 'building', '창고');
    expect(building).toMatchObject({ requirements: [], inputSlots: 0, outputSlots: 0 });
    const first = saveEntity(sample, 'building', { ...building, requirements: materials });
    const press = sample.buildings.find(row => row.id === 'press')!;
    const project = saveEntity(first, 'building', { ...press, requirements: [{ itemId: 'plate', amount: 2 }] });
    expect(buildingsUsingItem(project.buildings, 'plate')).toEqual([
      { id: press.id, name: '가공기', amount: 2 }, { id: building.id, name: '창고', amount: 12 },
    ]);
    expect(buildingsUsingItem(project.buildings, 'iron')).toEqual([]);
    expect(project.recipes).toEqual(sample.recipes);
    expect(project.edges).toEqual(sample.edges);
    expect(() => saveEntity(first, 'building', { ...building, requirements: [...materials, ...materials] })).toThrow('한 번만');
    expect(() => saveEntity(first, 'building', { ...building, requirements: [{ itemId: 'wire', amount: 0 }] })).toThrow('0보다 큰');
    expect(() => saveEntity(first, 'building', { ...building, requirements: [{ itemId: 'missing', amount: 2 }] })).toThrow('누락');
  });

  it('재료를 잘라낸 뒤 다른 수량을 편집하고 붙여넣어도 두 값이 모두 유지된다', () => {
    const building = { ...sample.buildings[0]!, requirements: materials };
    const project = saveEntity(sample, 'building', building);
    const store = createEditor(project);
    store.getState().update(current => removeEntities(current, 'item', new Set(['plate'])));
    const cut = store.getState().project;
    expect(cut.buildings[0]?.requirements).toEqual(materials.slice(1));
    expect(referenceIssues(cut)).toEqual([]);
    store.getState().undo();
    expect(store.getState().project).toEqual(project);
    const changed = saveEntity(cut, 'building', { ...building, requirements: [{ itemId: 'wire', amount: 7 }] });
    const restored = pasteItems(changed, { items: project.items.filter(row => row.id === 'plate'), source: project });
    expect(restored.project.buildings[0]?.requirements).toEqual([materials[0], { itemId: 'wire', amount: 7 }]);
    expect(referenceIssues(restored.project)).toEqual([]);
  });

  it('버전 5와 이전 건물 CSV는 빈 목록으로 읽고 버전 6과 새 CSV에는 재료와 수량을 보존한다', () => {
    const legacy = { ...sample, schemaVersion: 5, buildings: sample.buildings.map(row => ({ ...row, requirements: undefined })) };
    expect(deserialize(JSON.stringify(legacy))).toEqual(sample);
    const project = saveEntity(sample, 'building', { ...sample.buildings[0]!, category: '가공 건물', requirements: materials });
    expect(deserialize(serialize(project))).toEqual(project);
    const tables = csvTables.map(key => exportCsv(project, key));
    expect(importCsv(emptyProject(), tables).buildings).toEqual(project.buildings);
    const previous = exportCsv(sample, 'buildings').replace(/,requirements,sizeX,sizeZ|,\[\],1,1(?=\r\n|$)/g, '').replace('미지정', '가공 건물');
    const older = importCsv(emptyProject(), csvTables.map(key => key === 'buildings' ? previous : exportCsv(sample, key)));
    expect(older.buildings[0]).toEqual({ ...sample.buildings[0], category: '가공 건물' });
    const missing = { ...project, items: project.items.filter(item => item.id !== 'plate') };
    expect(referenceIssues(missing)).toContainEqual(expect.objectContaining({
      ref: { type: 'building', id: sample.buildings[0]!.id }, message: expect.stringContaining('plate'),
    }));
  });
});
