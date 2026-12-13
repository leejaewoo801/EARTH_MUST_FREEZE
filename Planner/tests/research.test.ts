import { describe, expect, it } from 'vitest';
import { checkMilestone } from '../src/model/analysis';
import { addCategory, addSubTier, categoryOptions, editUnlockTier, removeCategory, renameCategory } from '../src/model/catalog';
import { createEditor, makeEntity, removeEntities, saveEntity, shiftEntityCodes } from '../src/model/editor';
import { entityTierCode, getTier } from '../src/model/filters';
import { csvTables, exportCsv, importCsv, referenceIssues } from '../src/model/interchange';
import { pasteItems } from '../src/model/itemClipboard';
import { tierCode } from '../src/model/milestones';
import { defaultTheme, parsePreferences, themeSurface } from '../src/model/preferences';
import { sample } from '../src/model/sample';
import { deserialize, emptyProject, serialize } from '../src/model/schema';

const requirements = [{ itemId: 'plate', amount: 8 }, { itemId: 'wire', amount: 3 }];

function setup() {
  const project = addCategory(addSubTier(sample, 'm1', '강화 가공', requirements), '가공', 'research');
  const minor = project.milestones.at(-1)!;
  const initial = makeEntity(project, 'research', '복합 소재');
  const research = { ...initial, category: '가공', levels: [...initial.levels, { level: 1, unlockTierId: minor.id, requirements, effects: [] }] };
  return { project: saveEntity(project, 'research', research), minor, research };
}

describe('소규모 마일스톤과 연구', () => {
  it('상위 티어별로 번호를 정하고 이름 변경·중간 삭제 후에도 다른 번호와 할당을 유지한다', () => {
    const { project, minor, research } = setup();
    const next = addSubTier(addSubTier(project, 'm1', '가공 2', []), 'm2', '발전', []);
    const added = addSubTier(next, null, '도입', []);
    expect(added.milestones.map(tierCode)).toEqual(['T1', 'T2', 'T1-1', 'T1-2', 'T2-1', 'T0-1']);
    expect(checkMilestone(added, minor.id, []).possible).toBe(false);
    expect(checkMilestone(added, minor.id, ['m1']).possible).toBe(true);
    expect(checkMilestone(added, added.milestones.at(-1)!.id, []).possible).toBe(true);
    expect(() => addSubTier(added, minor.id, '한 단계 더', [])).toThrow('상위');
    const renamed = editUnlockTier(added, minor.id, '강화', [{ itemId: 'coal', amount: 15 }]);
    expect(renamed.milestones[2]).toMatchObject({ name: '강화', parentId: 'm1', prerequisites: ['m1'], subTier: 1 });
    expect(renamed.research[0]).toEqual(research);
    expect(entityTierCode(renamed, research)).toBe('T1-1');
    const changed = saveEntity(renamed, 'milestone', { ...renamed.milestones[0]!, tier: 4 });
    expect(entityTierCode(changed, research)).toBe('T4-1');
    expect(getTier(changed, research)).toBe(4);
    const removed = removeEntities(changed, 'milestone', new Set([minor.id]));
    expect(removed.research[0]?.levels[1]?.unlockTierId).toBeNull();
    expect(removed.milestones.map(tierCode)).toContain('T4-2');
    expect(tierCode(addSubTier(removed, 'm1', '재가공', []).milestones.at(-1)!)).toBe('T4-3');
  });

  it('상위 티어를 삭제하면 하위 단계의 참조도 정리하고 한 번에 복원한다', () => {
    const { project, minor } = setup();
    const linked = saveEntity(project, 'item', { ...project.items[0]!, unlockTierId: minor.id });
    const store = createEditor(linked);
    store.getState().update(current => removeEntities(current, 'milestone', new Set(['m1'])));
    const removed = store.getState().project;
    expect(removed.milestones.map(row => row.id)).toEqual(['m2']);
    expect(removed.items[0]?.unlockTierId).toBeNull();
    expect(removed.research[0]?.levels[1]?.unlockTierId).toBeNull();
    expect(referenceIssues(removed)).toEqual([]);
    store.getState().undo();
    expect(store.getState().project).toEqual(linked);
  });

  it('연구의 분류, 아이디, 요구 수량을 수정하고 아이템 잘라내기와 복원을 반영한다', () => {
    const { project, research } = setup();
    expect(research.code).toBe('research-1');
    expect(() => saveEntity(project, 'research', { ...research, id: 'other' })).toThrow('아이디');
    const change = (items: typeof requirements) => saveEntity(project, 'research', { ...research,
      levels: [research.levels[0]!, { ...research.levels[1]!, requirements: items }] });
    expect(() => change([...requirements, ...requirements])).toThrow('한 번만');
    expect(() => change([{ itemId: 'wire', amount: 0 }])).toThrow('수량');
    const changed = renameCategory(project, '가공', '응용', 'research');
    expect(changed.research[0]?.category).toBe('응용');
    expect(categoryOptions(changed, 'item')).not.toContain('응용');
    const shifted = shiftEntityCodes(changed, 'research', new Set([research.id]), 1);
    expect(shifted.research[0]?.code).toBe('research-2');
    expect(removeCategory(shifted, '응용', 'research').research[0]?.category).toBe('미지정');
    const cut = removeEntities(shifted, 'item', new Set(['plate']));
    expect(cut.research[0]?.levels[1]?.requirements).toEqual(requirements.slice(1));
    const restored = pasteItems(cut, { items: [shifted.items.find(row => row.id === 'plate')!], source: shifted });
    expect(restored.project.research).toEqual(shifted.research);
  });

  it('버전 4의 프로젝트와 이전 CSV를 읽고 새 항목을 프로젝트 및 CSV에 보존한다', () => {
    const old = deserialize(JSON.stringify({ ...sample, schemaVersion: 4, research: undefined,
      catalog: { ...sample.catalog, researchCategories: undefined } }));
    expect(old).toEqual(sample);
    const { project, minor } = setup();
    expect(deserialize(serialize(project))).toEqual(project);
    const csv = importCsv(emptyProject(), csvTables.map(key => exportCsv(project, key)));
    expect(csv.research).toEqual(project.research);
    expect(csv.milestones).toEqual(project.milestones);
    const legacy = exportCsv(sample, 'milestones').split('\r\n').map(row => row.replace(/,parentId,subTier$|,,$/, '')).join('\r\n');
    expect(importCsv(emptyProject(), csvTables.map(key => key === 'milestones' ? legacy : exportCsv(sample, key))).milestones).toEqual(sample.milestones);
    expect(() => deserialize(serialize({ ...project, milestones: [...project.milestones, { ...minor, id: 'clone' }] }))).toThrow('번호');
    expect(() => saveEntity(project, 'milestone', { ...minor, prerequisites: [] })).toThrow('상위');
  });
});

it('기존 설정의 아이디 형식과 색상을 보존하고 누락되거나 잘못된 설정은 기본값을 사용한다', () => {
  const parsed = parsePreferences({ codeTemplates: { item: '재료-{n}' }, theme: { left: '#123456', right: 'oops' } });
  expect(parsed.codeTemplates.item).toBe('재료-{n}');
  expect(parsed.codeTemplates.research).toBe('research-{n}');
  expect(parsed.theme).toEqual({ ...defaultTheme, left: '#123456' });
  expect(themeSurface('#123456')).toBe('#123456');
  expect(themeSurface('#ffffff')).not.toBe('#ffffff');
});
