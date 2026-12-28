import { describe, expect, it } from 'vitest';
import { addEntity, addNode, connectNodes, createEditor, diagramEdges, disconnectEdges, editNode, findEntity, makeEntity, relinkNode, removeNodes, renameNodeItem, saveEntity, shiftEntityCodes } from '../src/model/editor';
import { exportCsv, importCsv, referenceIssues } from '../src/model/interchange';
import { sample } from '../src/model/sample';
import { deserialize, emptyProject, SCHEMA_VERSION, serialize } from '../src/model/schema';
import { addCategory, addDefaultRecipeOption, addUnlockTier, categoryOptions, defaultRecipeOptions, editUnlockTier, removeCategory, renameCategory, setDefaultRecipeOption } from '../src/model/catalog';
import { checkMilestone } from '../src/model/analysis';
import { tierFilterOptions } from '../src/model/filters';
import { pasteItems } from '../src/model/itemClipboard';
import { removeEntities } from '../src/model/editor';
import { parseSlots, recipesUsingItem } from '../src/model/entityOptions';
import { visibleSlots } from '../src/model/diagramSlots';

describe('공용 프로젝트 편집', () => {
  it('다이어그램과 시트가 같은 ID를 읽고 이름 수정과 실행 취소를 공유한다', () => {
    const store = createEditor(sample);
    const node = sample.nodes.find(row => row.referencedEntityId === 'iron')!;
    store.getState().update(project => saveEntity(project, 'item', { ...findEntity(project, 'item', 'iron')!, name: '정제 철' }));
    const edited = store.getState().project;
    expect(findEntity(edited, node.entityType, node.referencedEntityId)?.name).toBe('정제 철');
    expect(edited.recipes.find(row => row.id === 'roll')?.inputs[0]?.itemId).toBe('iron');
    store.getState().undo();
    expect(findEntity(store.getState().project, 'item', 'iron')?.name).toBe('철 주괴');
    store.getState().redo();
    expect(findEntity(store.getState().project, 'item', 'iron')?.name).toBe('정제 철');
  });

  it('건물에 새 입력을 연결하거나 해제하면 다이어그램만 변경한다', () => {
    const [withItem, ref] = addEntity(sample, 'item', '얼음');
    const [placed, node] = addNode(withItem, ref, { x: 0, y: 0 });
    const input = { sourceNodeId: node.id, targetNodeId: 'node-smelt-iron', targetSlot: 1 };
    const linked = connectNodes(placed, input);
    const repeated = connectNodes(linked, input);
    expect(repeated).toBe(linked);
    expect(linked.recipes).toBe(placed.recipes);
    expect(linked.edges.some(edge => edge.sourceNodeId === 'node-smelt-iron')).toBe(false);
    const edge = diagramEdges(linked).find(edge => edge.sourceNodeId === node.id)!;
    expect(disconnectEdges(linked, [edge]).edges).not.toContainEqual(edge);
    expect(removeNodes(linked, new Set([node.id])).recipes).toBe(placed.recipes);
    expect(() => connectNodes(placed, { sourceNodeId: node.id, targetNodeId: 'node-iron' })).toThrow('사이에만');
  });

  it('선행 마일스톤을 따라 순환 추가를 거부한다', () => {
    const first = sample.milestones[0]!;
    expect(() => saveEntity(sample, 'milestone', { ...first, prerequisites: ['m2'] })).toThrow('기초 자동화 → 극지 전력망 → 기초 자동화');
    expect(saveEntity(sample, 'milestone', { ...first, description: '설명 변경' }).milestones[0]?.description).toBe('설명 변경');
  });

  it('노드에서 변경한 이름을 모든 배치에서 공유하고 연결과 제작량을 보존한다', () => {
    const [withCopy, duplicate] = addNode(sample, { type: 'item', id: 'iron' }, { x: 500, y: 180 });
    const linked = withCopy;
    const renamed = renameNodeItem(linked, duplicate.id, ' 정제 철 ');
    expect(findEntity(renamed, 'item', 'iron')?.name).toBe('정제 철');
    expect(renamed.items).toHaveLength(sample.items.length);
    expect(renamed.nodes).toBe(linked.nodes);
    expect(renamed.edges).toEqual(linked.edges);
    expect(renamed.recipes).toEqual(linked.recipes);
    expect(relinkNode(renamed, 'node-iron', 'iron')).toBe(renamed);
  });

  it('같은 아이템을 배치한 노드 중 선택한 노드의 좌표와 그룹만 편집한다', () => {
    const [project, node] = addNode({ ...sample, groups: [{ id: 'metal', name: '금속', color: '#53dfb4', collapsed: false }] },
      { type: 'item', id: 'iron' }, { x: 550, y: 90 });
    const edited = editNode(project, node.id, { position: { x: -20.5 }, groupId: 'metal' });
    expect(edited.nodes.find(row => row.id === 'node-iron')).toBe(project.nodes.find(row => row.id === 'node-iron'));
    expect(edited.nodes.at(-1)).toMatchObject({ referencedEntityId: 'iron', position: { x: -20.5, y: 90 }, displaySettings: { groupId: 'metal' } });
    const parsed = deserialize(serialize(edited));
    expect(parsed).toEqual(edited);
    expect(editNode(parsed, node.id, { groupId: null }).nodes.at(-1)?.displaySettings).toEqual({});
    expect(() => editNode(edited, node.id, { position: { x: Infinity } })).toThrow('좌표');
  });
});

describe('로컬 프로젝트 교환', () => {
  it('JSON을 왕복하고 이전 버전 기본값을 마이그레이션한다', () => {
    expect(deserialize(serialize(sample))).toEqual(sample);
    expect(deserialize(JSON.stringify({ ...sample, schemaVersion: 0, settings: { grid: false } })).settings.grid).toBe(false);
  });

  it('잘못된 수량과 미래 버전을 거부한다', () => {
    const corrupt = structuredClone(sample);
    corrupt.recipes[0]!.inputs[0]!.amount = -1;
    expect(() => deserialize(serialize(corrupt))).toThrow('recipes.0.inputs.0.amount');
    expect(() => deserialize(JSON.stringify({ ...sample, schemaVersion: 92 }))).toThrow('지원하지 않는');
  });

  it('엔티티별 CSV를 한 번에 가져오고 중복과 누락 참조를 확인한다', () => {
    const files = [exportCsv(sample, 'items'), exportCsv(sample, 'recipes'), exportCsv(sample, 'buildings'), exportCsv(sample, 'milestones')];
    const copy = importCsv(emptyProject(), files);
    expect(copy.items).toEqual(sample.items);
    expect(copy.recipes).toEqual(sample.recipes);
    expect(referenceIssues(copy)).toEqual([]);
    expect(() => importCsv(copy, files)).toThrow('중복');
    expect(() => importCsv(emptyProject(), [files[1]!])).toThrow('참조');
  });
});

describe('해금 티어 이름과 필요 아이템', () => {
  it('해금 조건을 한 번에 수정하고 기존 할당과 선행 관계를 유지한다', () => {
    const store = createEditor(sample);
    const requirements = [{ itemId: 'iron', amount: 2.5 }, { itemId: 'coal', amount: 8 }];
    store.getState().update(project => editUnlockTier(project, 'm1', ' 기초 가공 ', requirements));
    const updated = store.getState().project;
    expect(updated.milestones[0]).toEqual({ ...sample.milestones[0], name: '기초 가공', requirements });
    expect(updated.milestones[1]?.prerequisites).toEqual(['m1']);
    expect(updated.items).toEqual(sample.items);
    expect(updated.buildings).toEqual(sample.buildings);
    expect(updated.recipes).toEqual(sample.recipes);
    expect(updated.edges).toEqual(sample.edges);
    expect(checkMilestone(updated, 'm1', []).requirements).toEqual(requirements.map(row => ({ ...row, available: true })));
    expect(editUnlockTier(updated, 'm1', '기초 가공', requirements)).toBe(updated);
    expect(deserialize(serialize(updated))).toEqual(updated);
    store.getState().undo();
    expect(store.getState().project).toBe(sample);
    store.getState().redo();
    expect(store.getState().project).toBe(updated);
    const changed = editUnlockTier(updated, 'm2', '전기 설비', []);
    expect(changed.milestones[1]).toEqual({ ...sample.milestones[1], name: '전기 설비', requirements: [] });
  });

  it('추가한 티어의 조건을 CSV에도 유지하고 아직 해금할 수 없는 재료를 분석한다', () => {
    const requirements = [{ itemId: 'frame', amount: 6 }];
    const project = addUnlockTier(sample, '시설 건설', 3, requirements);
    const tier = project.milestones.at(-1)!;
    expect(tier.requirements).toEqual(requirements);
    expect(checkMilestone(project, tier.id, []).possible).toBe(false);
    expect(checkMilestone(project, tier.id, ['m1']).possible).toBe(true);
    const files = [exportCsv(project, 'items'), exportCsv(project, 'buildings'), exportCsv(project, 'recipes'), exportCsv(project, 'milestones')];
    expect(importCsv(emptyProject(), files).milestones).toEqual(project.milestones);
  });

  it('빈 이름과 잘못된 번호, 누락·중복 아이템 및 유효하지 않은 수량을 거부한다', () => {
    const row = { itemId: 'iron', amount: 1 };
    expect(() => addUnlockTier(sample, '새 티어', 0)).toThrow('티어 번호');
    expect(() => editUnlockTier(sample, 'm1', ' ', [])).toThrow('이름');
    expect(() => editUnlockTier(sample, 'unknown', '없음', [])).toThrow('찾을 수 없습니다');
    expect(() => addUnlockTier(sample, '시험', 5, [row, row])).toThrow('한 번만');
    expect(() => editUnlockTier(sample, 'm1', '시험', [{ ...row, itemId: 'none' }])).toThrow('누락');
    for (const amount of [0, -1, Infinity, NaN]) {
      expect(() => addUnlockTier(sample, '시험', 5, [{ ...row, amount }])).toThrow('수량');
    }
  });

  it('기존 프로젝트의 T0 이름을 변경하고 같은 티어 번호의 마일스톤도 필터에 표시한다', () => {
    const old = deserialize(JSON.stringify({ ...sample, catalog: { ...sample.catalog, initialTierName: undefined } }));
    expect(old.catalog.initialTierName).toBe('초기 해금');
    const named = deserialize(serialize(editUnlockTier(old, null, '시작 단계', [])));
    expect(named.milestones).toEqual(sample.milestones);
    expect(named.catalog.initialTierName).toBe('시작 단계');
    expect(tierFilterOptions(addUnlockTier(named, '농업', 1)).slice(0, 2)).toEqual([
      { tier: 0, label: 'T0 · 시작 단계' }, { tier: 1, label: 'T1 · 기초 자동화, 농업' },
    ]);
  });
});

describe('건물과 제작법 분류', () => {
  it('분류가 없는 버전 3 프로젝트를 열면 요청한 기본 목록을 채우고 기존 제작 관계를 보존한다', () => {
    const legacy = {
      ...sample, schemaVersion: 3, catalog: { categories: ['희귀 자원'], excludedDefaultRecipeIds: ['roll'] },
      recipes: sample.recipes.map(row => ({ ...row, category: undefined })),
      buildings: sample.buildings.map(row => ({ ...row, category: undefined })),
    };
    const loaded = deserialize(JSON.stringify(legacy));
    expect(loaded.schemaVersion).toBe(SCHEMA_VERSION);
    expect(loaded.catalog).toMatchObject(legacy.catalog);
    expect(loaded.recipes).toEqual(sample.recipes);
    expect(loaded.buildings).toEqual(sample.buildings);
    expect(loaded.edges).toEqual(sample.edges);
    expect(loaded.catalog.buildingCategories).toEqual(['미지정', '생산 건물', '가공 건물', '저장 건물', '건설 구조물', '문명 재건 시설']);
    expect(loaded.catalog.recipeCategories).toEqual(['미지정', '채굴', '금속 분리', '정밀 추출', '화학 추출', '금속 가공',
      '화학 가공', '화합물 배합', '합금 주조', '부품 조립', '반도체 가공', '전자 장치 제조', '정밀 조립', '종합 제조']);
    expect(emptyProject().catalog.recipeCategories).toEqual(loaded.catalog.recipeCategories);
    expect(emptyProject().catalog.buildingCategories).toEqual(loaded.catalog.buildingCategories);
  });

  it('같은 이름을 각 목록에 따로 등록하고 변경과 삭제를 해당 유형에만 적용한다', () => {
    const shared = addCategory(addCategory(sample, '부품', 'recipe'), '부품', 'building');
    const building = saveEntity(shared, 'building', { ...findEntity(shared, 'building', 'press')!, category: '부품' });
    const both = saveEntity(building, 'recipe', { ...findEntity(building, 'recipe', 'roll')!, category: '부품' });
    const changed = renameCategory(both, '부품', '압연 설비', 'building');
    expect(findEntity(changed, 'building', 'press')?.category).toBe('압연 설비');
    expect(findEntity(changed, 'recipe', 'roll')?.category).toBe('부품');
    expect(findEntity(changed, 'item', 'plate')?.category).toBe('부품');
    expect(() => renameCategory(changed, '부품', '채굴', 'recipe')).toThrow('이미 등록');
    const renamed = renameCategory(changed, '부품', '압연', 'recipe');
    const removed = removeCategory(renamed, '압연 설비', 'building');
    expect(findEntity(removed, 'building', 'press')?.category).toBe('미지정');
    expect(findEntity(removed, 'recipe', 'roll')?.category).toBe('압연');
    expect(categoryOptions(removed, 'building')).not.toContain('압연 설비');
    expect(deserialize(serialize(removed))).toEqual(removed);
  });

  it('기본 분류의 이름을 바꾼 뒤 생성·삭제·저장할 때 바뀐 기본값을 사용한다', () => {
    const renamed = renameCategory(sample, '미지정', '기타 공정', 'recipe');
    const changed = renameCategory(renamed, '미지정', '기타 시설', 'building');
    const loaded = deserialize(serialize(changed));
    expect(loaded.recipes.every(row => row.category === '기타 공정')).toBe(true);
    expect(loaded.buildings.every(row => row.category === '기타 시설')).toBe(true);
    expect(makeEntity(loaded, 'building', '시험 설비').category).toBe('기타 시설');
    expect(makeEntity(loaded, 'recipe', '시험 제작법').category).toBe('기타 공정');
    expect(categoryOptions(loaded, 'recipe')[0]).toBe('기타 공정');
    const assigned = saveEntity(loaded, 'recipe', { ...loaded.recipes[0]!, category: '채굴' });
    const removed = deserialize(serialize(removeCategory(assigned, '채굴', 'recipe')));
    expect(removed.recipes[0]?.category).toBe('기타 공정');
    expect(categoryOptions(removed, 'recipe')).not.toContain('채굴');
    expect(() => removeCategory(loaded, '기타 시설', 'building')).toThrow('기본 분류');
    expect(makeEntity(emptyProject(), 'recipe', '새 제작법').category).toBe('미지정');
  });

  it('건물·제작법 CSV에서 분류를 보존하고 이전 형식의 열도 읽는다', () => {
    const building = saveEntity(sample, 'building', { ...sample.buildings[0]!, category: '가공 건물' });
    const project = saveEntity(building, 'recipe', { ...sample.recipes[0]!, category: '금속 분리' });
    const others = [exportCsv(project, 'items'), exportCsv(project, 'milestones')];
    const tables = [exportCsv(project, 'buildings'), exportCsv(project, 'recipes')];
    const copy = importCsv(emptyProject(), [...others, ...tables]);
    expect(copy.buildings).toEqual(project.buildings);
    expect(copy.recipes).toEqual(project.recipes);
    const previous = tables.map(csv => {
      const lines = csv.split('\r\n');
      const header = lines[0]!.split(',');
      const extraColumns = header.length - header.indexOf('category');
      return lines.map(line => line.split(',').slice(0, -extraColumns).join(',')).join('\r\n');
    });
    const migrated = importCsv(renameCategory(emptyProject(), '미지정', '기본 시설', 'building'), [...others, ...previous]);
    expect(migrated.buildings.every(row => row.category === '기본 시설')).toBe(true);
    expect(migrated.recipes.every(row => row.category === '미지정')).toBe(true);
  });
});

describe('아이템 목록과 선택 목록', () => {
  it('이전 파일에서 아이템으로만 정의된 분류도 한 번에 변경하고 실행 취소한다', () => {
    const store = createEditor(sample);
    store.getState().update(project => renameCategory(project, '정제 재료', ' 금속 주괴 '));
    const renamed = store.getState().project;
    expect(renamed.catalog.categories).toContain('금속 주괴');
    expect(categoryOptions(renamed)).not.toContain('정제 재료');
    expect(renamed.items.filter(item => item.category === '금속 주괴').map(item => item.id)).toEqual(['iron', 'copper', 'steel']);
    expect(findEntity(renamed, 'item', 'iron-ore')?.category).toBe('원재료');
    expect(renamed.recipes).toBe(sample.recipes);
    expect(deserialize(serialize(renamed))).toEqual(renamed);
    store.getState().undo();
    expect(store.getState().project).toBe(sample);
    store.getState().redo();
    expect(store.getState().project).toBe(renamed);
  });

  it('사용 전인 분류도 수정하고 빈 이름과 기존 분류로의 변경을 막는다', () => {
    const project = addCategory(sample, '새 분류');
    expect(renameCategory(project, '새 분류', '새 분류 ')).toBe(project);
    expect(() => renameCategory(project, '새 분류', '  ')).toThrow('분류 이름');
    expect(() => renameCategory(project, '새 분류', ' 원재료 ')).toThrow('이미 등록');
    expect(() => renameCategory(project, '원재료', '새 분류')).toThrow('이미 등록');
    const renamed = renameCategory(project, '새 분류', '연료');
    expect(renamed.catalog.categories).toEqual(['연료']);
    expect(renamed.items).toEqual(sample.items);
  });

  it('해당 아이템을 입력으로 쓰는 모든 제작법을 수량과 함께 한 번씩 표시한다', () => {
    const project = setDefaultRecipeOption(sample, 'roll', false);
    const recipes = project.recipes.map(recipe => recipe.id === 'roll'
      ? { ...recipe, inputs: [...recipe.inputs, { itemId: 'iron', amount: 0.5 }] } : recipe);
    expect(recipesUsingItem(recipes, 'iron')).toEqual([
      { id: 'smelt-steel', name: '강철 제련', amount: 3 },
      { id: 'shape', name: '철봉 가공', amount: 2 },
      { id: 'roll', name: '철판 압연', amount: 3.5 },
    ]);
    expect(recipesUsingItem(recipes, 'frame')).toEqual([]);
  });

  it('이전 파일의 분류와 기본 제작법을 읽고 추가된 선택 목록을 저장한다', () => {
    const older = deserialize(JSON.stringify({ ...sample, catalog: undefined }));
    expect(categoryOptions(older)).toContain('원재료');
    expect(defaultRecipeOptions(older, 'iron').map(recipe => recipe.id)).toContain('smelt-iron');
    const added = addCategory(older, '희귀 자원');
    expect(categoryOptions(deserialize(serialize(added)))).toContain('희귀 자원');
    const changed = saveEntity(added, 'item', { ...findEntity(added, 'item', 'iron')!, category: '희귀 자원' });
    expect(findEntity(removeCategory(changed, '희귀 자원'), 'item', 'iron')?.category).toBe('');
  });

  it('기본 제작법 선택을 삭제해도 제작 데이터는 보존한다', () => {
    const added = addDefaultRecipeOption(sample, '새 제련', 'iron');
    const recipe = added.recipes.at(-1)!;
    const tier = addUnlockTier(added, '특수 가공', 4);
    expect(tier.milestones.at(-1)?.tier).toBe(4);
    const assigned = saveEntity(tier, 'item', { ...findEntity(tier, 'item', 'iron')!, defaultRecipeId: recipe.id });
    const excluded = setDefaultRecipeOption(assigned, recipe.id, false);
    expect(defaultRecipeOptions(excluded, 'iron').map(row => row.id)).not.toContain(recipe.id);
    expect(findEntity(excluded, 'item', 'iron')?.defaultRecipeId).toBeNull();
    expect(findEntity(excluded, 'recipe', recipe.id)).toEqual(recipe);
    expect(defaultRecipeOptions(setDefaultRecipeOption(excluded, recipe.id, true), 'iron')).toContainEqual(recipe);
  });

  it('잘라낸 아이템은 원래 ID와 제작·마일스톤 참조를 살리고 복사본은 새 ID를 가진다', () => {
    const item = findEntity(sample, 'item', 'plate')!;
    const without = removeEntities(sample, 'item', new Set([item.id]));
    const intervening = saveEntity(without, 'recipe', { ...findEntity(without, 'recipe', 'roll')!, productionTime: 7 });
    const pasted = pasteItems(intervening, { items: [item], source: sample });
    expect(pasted.itemIds).toEqual([item.id]);
    expect(findEntity(pasted.project, 'recipe', 'roll')?.outputs).toContainEqual({ itemId: 'plate', amount: 2 });
    expect(findEntity(pasted.project, 'recipe', 'roll')?.productionTime).toBe(7);
    expect(findEntity(pasted.project, 'milestone', 'm1')?.requirements).toContainEqual({ itemId: 'plate', amount: 12 });
    expect(pasted.project.nodes.some(node => node.id === 'node-plate')).toBe(true);
    expect(pasteItems(pasted.project, { items: [item] }).itemIds).not.toContain(item.id);
  });

  it('여러 아이템을 한 번에 붙여넣으며 서로 다른 제작 연결을 유지한다', () => {
    const bothLinked = sample;
    const ids = new Set(['iron-ore', 'iron']);
    const items = bothLinked.items.filter(item => ids.has(item.id));
    const cut = removeEntities(bothLinked, 'item', ids);
    const pasted = pasteItems(cut, { items, source: bothLinked });
    expect(pasted.itemIds).toEqual(['iron-ore', 'iron']);
    expect(pasted.project.items).toEqual(bothLinked.items);
    expect(pasted.project.recipes).toEqual(bothLinked.recipes);
    expect(pasted.project.edges).toHaveLength(bothLinked.edges.length);
    expect(pasted.project.edges).toEqual(expect.arrayContaining(bothLinked.edges));
  });
});

describe('아이디와 제작 슬롯', () => {
  it('기존 프로젝트와 CSV의 아이디 및 슬롯 기본값을 복구한다', () => {
    const legacy = deserialize(JSON.stringify(sample, (field, value: unknown) =>
      ['code', 'inputSlots', 'outputSlots'].includes(field) ? undefined : value));
    expect(findEntity(legacy, 'item', 'iron')?.code).toBe('iron');
    expect(findEntity(legacy, 'building', 'smelter')).toMatchObject({ code: 'smelter', inputSlots: 3, outputSlots: 3 });
    const csv = 'id,name,description,unlockTierId,supportedRecipeIds\r\nfactory,설비,,,[]';
    expect(importCsv(emptyProject(), [csv]).buildings[0]).toMatchObject({ code: 'factory', inputSlots: 3, outputSlots: 3 });
  });

  it('표시 아이디를 편집하되 내부 참조는 보존하고 중복은 거절한다', () => {
    const item = findEntity(sample, 'item', 'iron')!;
    const updated = saveEntity(sample, 'item', { ...item, code: '금속-12' });
    expect(findEntity(updated, 'item', item.id)?.code).toBe('금속-12');
    expect(updated.nodes).toEqual(sample.nodes);
    expect(updated.recipes).toEqual(sample.recipes);
    expect(() => saveEntity(sample, 'item', { ...item, code: 'coal' })).toThrow('이미 사용 중');
  });

  it('연속 아이디를 한 번에 이동하며 실행 취소도 한 단계로 처리한다', () => {
    const project = {
      ...sample,
      items: sample.items.map(item => item.id === 'iron' ? { ...item, code: 'item-1' }
        : item.id === 'coal' ? { ...item, code: 'item-2' } : item),
    };
    const ids = new Set(['iron', 'coal']);
    const store = createEditor(project);
    store.getState().update(current => shiftEntityCodes(current, 'item', ids, 1));
    const shifted = store.getState().project;
    expect(findEntity(shifted, 'item', 'iron')?.code).toBe('item-2');
    expect(findEntity(shifted, 'item', 'coal')?.code).toBe('item-3');
    expect(shifted.nodes).toBe(project.nodes);
    expect(shifted.edges).toBe(project.edges);
    expect(shifted.recipes).toBe(project.recipes);
    expect(shiftEntityCodes(shifted, 'item', ids, -1)).toEqual(project);
    store.getState().undo();
    expect(store.getState().project).toBe(project);
    expect(store.getState().past).toHaveLength(0);
  });

  it.each([
    { iron: 'p-1', coal: 'p-4', blocker: 'p-5', duplicate: 'p-5' },
    { iron: 'p-9', coal: 'p-09', blocker: 'p-12', duplicate: 'p-10' },
    { iron: 'p-1', coal: '숫자없음', blocker: 'p-5', duplicate: '숫자없음' },
  ])('아이디 $coal 이동을 검증하다 오류가 나면 행과 실행 취소 이력을 보존한다', codes => {
    const project = { ...sample, items: sample.items.map(item => {
      const code = item.id === 'iron' ? codes.iron : item.id === 'coal' ? codes.coal : item.id === 'copper' ? codes.blocker : item.code;
      return { ...item, code };
    }) };
    const store = createEditor(project);
    expect(() => store.getState().update(current => shiftEntityCodes(current, 'item', new Set(['iron', 'coal']), 1)))
      .toThrow(codes.duplicate);
    expect(store.getState().project).toBe(project);
    expect(store.getState().past).toHaveLength(0);
  });

  it('설정된 숫자 위치와 자릿수를 유지하고 큰 숫자와 음수를 정확히 이동한다', () => {
    const project = { ...sample,
      buildings: sample.buildings.map(row => row.id === 'press' ? { ...row, code: 'T2-009-V7' } : row),
      recipes: sample.recipes.map(row => row.id === 'roll' ? { ...row, code: '제작9007199254740999-A' } : row),
      items: sample.items.map(row => ({
        ...row, code: row.id === 'iron' ? 'item-0' : row.id === 'coal' ? '석탄0' : row.code,
      })),
    };
    const building = shiftEntityCodes(project, 'building', new Set(['press']), 1, 'T2-{n}-V7');
    expect(findEntity(building, 'building', 'press')?.code).toBe('T2-010-V7');
    const recipe = shiftEntityCodes(building, 'recipe', new Set(['roll']), 1);
    expect(findEntity(recipe, 'recipe', 'roll')?.code).toBe('제작9007199254741000-A');
    const ids = new Set(['iron', 'coal']);
    const negative = shiftEntityCodes(recipe, 'item', ids, -1);
    expect(findEntity(negative, 'item', 'iron')?.code).toBe('item--1');
    expect(findEntity(negative, 'item', 'coal')?.code).toBe('석탄−1');
    expect(shiftEntityCodes(negative, 'item', ids, 1)).toEqual(recipe);
  });

  it('양이 아닌 서로 다른 입력 종류를 세고 연결선으로 넘기는 경우도 차단한다', () => {
    const building = { ...findEntity(sample, 'building', 'smelter')!, id: 'single', code: 'single', inputSlots: 1 };
    const project = saveEntity(sample, 'building', building);
    const iron = findEntity(project, 'recipe', 'smelt-iron')!;
    const linked = saveEntity(project, 'recipe', {
      ...iron, buildingId: building.id, inputs: [...iron.inputs, { itemId: 'iron-ore', amount: 20 }],
    });
    const [placed, node] = addNode(linked, { type: 'building', id: building.id }, { x: 0, y: 0 });
    expect(() => connectNodes(placed, { sourceNodeId: 'node-coal', targetNodeId: node.id, targetSlot: 1 })).toThrow('입력 슬롯');
    expect(() => saveEntity(linked, 'building', { ...building, inputSlots: 0 })).toThrow('입력 슬롯 0개를 초과');
    expect(() => saveEntity(linked, 'building', { ...building, outputSlots: -1 })).toThrow('0 이상의 정수');
  });

  it('입력 슬롯이 없는 건물은 무재료 제작법의 결과물만 큰 번호의 출력 슬롯에 연결한다', () => {
    const smelter = findEntity(sample, 'building', 'smelter')!;
    const extractor = { ...smelter, id: 'extractor', code: 'extractor', inputSlots: 0, outputSlots: 1_000_000 };
    const base = saveEntity(sample, 'building', extractor);
    const recipe = { ...findEntity(base, 'recipe', 'smelt-iron')!, id: 'extract-ore', code: 'extract-ore',
      buildingId: extractor.id, inputs: [], outputs: [{ itemId: 'iron-ore', amount: 1 }] };
    const [project, node] = addNode(saveEntity(base, 'recipe', recipe), { type: 'building', id: extractor.id }, { x: -300, y: 100 });
    const connection = { sourceNodeId: node.id, targetNodeId: 'node-iron-ore', sourceSlot: 999_999 };
    expect(() => connectNodes(project, { ...connection, targetNodeId: 'node-coal' })).toThrow('결과물만 연결');
    const connected = connectNodes(project, connection);
    expect(connected.edges.at(-1)).toMatchObject(connection);
    expect(deserialize(serialize(connected))).toEqual(connected);
    expect(diagramEdges(connected)).toEqual(connected.edges);

    const [withInput, other] = addNode(saveEntity(project, 'building', { ...extractor, inputSlots: 40 }),
      { type: 'building', id: extractor.id }, { x: 500, y: 0 });
    expect(() => connectNodes(withInput, { ...connection, sourceNodeId: other.id })).toThrow('먼저 연결');
    const input = connectNodes(withInput, { sourceNodeId: 'node-iron-ore', targetNodeId: other.id, targetSlot: 39 });
    expect(deserialize(serialize(input)).edges.at(-1)?.targetSlot).toBe(39);
  });

  it('슬롯 수를 큰 정수로 입력하고 CSV에서 복구하며 노드 페이지는 필요한 슬롯만 만든다', () => {
    const available = 1_000_000;
    expect(parseSlots(String(available))).toBe(available);
    for (const invalid of ['', '-1', '2.5', '0x10']) expect(() => parseSlots(invalid)).toThrow('0 이상의 정수');
    const project = saveEntity(sample, 'building', { ...findEntity(sample, 'building', 'press')!, inputSlots: 21, outputSlots: available });
    const files = [exportCsv(project, 'items'), exportCsv(project, 'recipes'), exportCsv(project, 'buildings'), exportCsv(project, 'milestones')];
    expect(findEntity(importCsv(emptyProject(), files), 'building', 'press'))
      .toMatchObject({ inputSlots: 21, outputSlots: available });
    expect(visibleSlots(available, [0], 124_999)).toEqual([0, 999_992, 999_993, 999_994, 999_995, 999_996, 999_997, 999_998, 999_999]);
    expect(visibleSlots(2, [], 124_999)).toEqual([0, 1]);
  });

  it('출력 종류가 슬롯을 넘는 건물 지정, 연결선 추가, 슬롯 축소를 차단한다', () => {
    const building = { ...findEntity(sample, 'building', 'smelter')!, id: 'single', code: 'single', outputSlots: 1 };
    const project = saveEntity(sample, 'building', building);
    const iron = findEntity(project, 'recipe', 'smelt-iron')!;
    const steel = findEntity(project, 'recipe', 'smelt-steel')!;
    expect(() => saveEntity(project, 'recipe', { ...steel, buildingId: building.id })).toThrow('출력 슬롯 1개를 초과');
    const linked = saveEntity(project, 'recipe', {
      ...iron, buildingId: building.id, outputs: [...iron.outputs, { itemId: 'iron', amount: 20 }],
    });
    const [placed, node] = addNode(linked, { type: 'building', id: building.id }, { x: 0, y: 0 });
    const connected = connectNodes(placed, { sourceNodeId: 'node-iron-ore', targetNodeId: node.id, targetSlot: 0 });
    expect(() => connectNodes(connected, { sourceNodeId: node.id, targetNodeId: 'node-iron', sourceSlot: 1 })).toThrow('출력 슬롯');
    expect(() => saveEntity(linked, 'building', { ...building, outputSlots: 0 })).toThrow('출력 슬롯 0개를 초과');
    expect(saveEntity(project, 'recipe', { ...steel, buildingId: null })).toBeDefined();
  });

  it('기존 프로젝트에 남아 있는 입력과 출력 초과분을 단계적으로 줄인다', () => {
    const legacy = deserialize(serialize({ ...sample, buildings: sample.buildings.map(building => building.id === 'smelter'
      ? { ...building, inputSlots: 1, outputSlots: 1 } : building) }));
    const steel = findEntity(legacy, 'recipe', 'smelt-steel')!;
    expect(() => saveEntity(legacy, 'recipe', { ...steel, inputs: steel.inputs.slice(0, 1),
      outputs: [...steel.outputs, { itemId: 'scrap', amount: 1 }] })).toThrow('출력 슬롯 1개를 초과');
    const reduced = saveEntity(legacy, 'recipe', { ...steel, outputs: steel.outputs.slice(0, 1) });
    const fixed = saveEntity(reduced, 'recipe', { ...findEntity(reduced, 'recipe', steel.id)!, inputs: steel.inputs.slice(0, 1) });
    expect(findEntity(fixed, 'recipe', steel.id)).toMatchObject({ inputs: steel.inputs.slice(0, 1), outputs: steel.outputs.slice(0, 1) });
  });

  it('출력 제한을 넘는 잘라내기 복원과 CSV 가져오기를 차단한다', () => {
    const slag = findEntity(sample, 'item', 'slag')!;
    const cut = removeEntities(sample, 'item', new Set([slag.id]));
    const building = findEntity(cut, 'building', 'smelter')!;
    const reduced = saveEntity(cut, 'building', { ...building, outputSlots: 1 });
    expect(() => pasteItems(reduced, { items: [slag], source: sample })).toThrow('출력 슬롯 1개를 초과');
    const files = [exportCsv(sample, 'items'), exportCsv(reduced, 'buildings'), exportCsv(sample, 'recipes'), exportCsv(sample, 'milestones')];
    expect(() => importCsv(emptyProject(), files)).toThrow('출력 슬롯 1개를 초과');
  });
});
