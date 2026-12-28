import type { DiagramNode, Item, Project, Quantity, Recipe } from './schema';
import { defaultCatalog, SCHEMA_VERSION, unassigned } from './schema';
import { migrateRecipeNodes } from './diagramMigration';

const units = (...rows: [string, number][]): Quantity[] => rows.map(([itemId, amount]) => ({ itemId, amount }));
const item = (id: string, name: string, category: string, raw: boolean, description: string, unlockTierId: string | null = null, defaultRecipeId: string | null = null): Item =>
  ({ id, code: id, name, category, raw, description, unlockTierId, defaultRecipeId, tags: [] });
const recipe = (id: string, name: string, buildingId: string, productionTime: number, inputs: Quantity[], outputs: Quantity[], unlockTierId: string | null = null): Recipe =>
  ({ id, code: id, name, category: unassigned, buildingId, productionTime, inputs, outputs, unlockTierId, isDefault: false, description: '' });

export const sample = migrateRecipeNodes({
  schemaVersion: SCHEMA_VERSION,
  name: '북극 전초기지',
  items: [
    item('iron-ore', '철광석', '원재료', true, '철을 제련하는 데 쓰이는 기초 광석입니다.'),
    item('copper-ore', '구리 광석', '원재료', true, '구리 주괴의 원료입니다.'),
    item('coal', '석탄', '원재료', true, '합금 제련에 사용하는 탄소 원료입니다.'),
    item('iron', '철 주괴', '정제 재료', false, '철광석을 제련한 기초 소재입니다. 철판과 철봉 제작에 사용합니다.'),
    item('copper', '구리 주괴', '정제 재료', false, '전력 계통 부품의 기초 소재입니다.'),
    item('steel', '강철 주괴', '정제 재료', false, '고온 제련으로 만든 구조용 합금입니다.', 'm1'),
    item('plate', '철판', '부품', false, '철 주괴를 압연한 판재입니다.'),
    item('rod', '철봉', '부품', false, '설비 프레임에 사용하는 막대형 부품입니다.'),
    item('wire', '구리선', '부품', false, '장비 간 전력 공급에 사용하는 도선입니다.'),
    item('frame', '기계 프레임', '조립품', false, '자동화 설비의 기본 골격입니다.', 'm1'),
    item('coil', '전력 코일', '조립품', false, '기후 제어 설비의 전력 부품입니다.', 'm1'),
    item('scrap', '철 스크랩', '원재료', true, '재활용할 수 있는 금속 파편입니다.', 'm1'),
    item('slag', '제련 슬래그', '부산물', false, '강철 제련의 부산물입니다.', 'm1'),
  ],
  recipes: [
    recipe('smelt-iron', '철 제련', 'smelter', 2, units(['iron-ore', 1]), units(['iron', 1])),
    recipe('smelt-copper', '구리 제련', 'smelter', 2, units(['copper-ore', 1]), units(['copper', 1])),
    recipe('smelt-steel', '강철 제련', 'smelter', 8, units(['iron', 3], ['coal', 2]), units(['steel', 2], ['slag', 1]), 'm1'),
    recipe('roll', '철판 압연', 'press', 4, units(['iron', 3]), units(['plate', 2])),
    recipe('shape', '철봉 가공', 'press', 4, units(['iron', 2]), units(['rod', 3])),
    recipe('draw', '구리선 인발', 'press', 3, units(['copper', 1]), units(['wire', 3])),
    recipe('assemble', '프레임 조립', 'assembler', 6, units(['plate', 4], ['rod', 2]), units(['frame', 1]), 'm1'),
    recipe('wind', '코일 권선', 'assembler', 5, units(['wire', 4], ['steel', 1]), units(['coil', 1]), 'm1'),
    recipe('recycle', '철 재활용', 'smelter', 5, units(['scrap', 2]), units(['iron', 1]), 'm1'),
  ],
  buildings: [
    { id: 'smelter', code: 'smelter', name: '제련로', category: unassigned, description: '광석 및 합금 제련 설비', unlockTierId: null, supportedRecipeIds: ['smelt-iron', 'smelt-copper', 'smelt-steel', 'recycle'], sizeX: 1, sizeZ: 1, inputSlots: 3, outputSlots: 3, requirements: [] },
    { id: 'press', code: 'press', name: '가공기', category: unassigned, description: '금속 부품 가공 설비', unlockTierId: null, supportedRecipeIds: ['roll', 'shape', 'draw'], sizeX: 1, sizeZ: 1, inputSlots: 3, outputSlots: 3, requirements: [] },
    { id: 'assembler', code: 'assembler', name: '조립기', category: unassigned, description: '부품을 완제품으로 조립하는 설비', unlockTierId: 'm1', supportedRecipeIds: ['assemble', 'wind'], sizeX: 1, sizeZ: 1, inputSlots: 3, outputSlots: 3, requirements: [] },
  ],
  research: [],
  mainGoals: [],
  subGoals: [],
  milestones: [
    { id: 'm1', name: '기초 자동화', tier: 1, description: '기초 금속 부품을 생산해 조립기를 해금합니다.', requirements: units(['plate', 12], ['wire', 20]), prerequisites: [] },
    { id: 'm2', name: '극지 전력망', tier: 2, description: '전초기지 전력 공급에 필요한 설비를 구축합니다.', requirements: units(['frame', 5], ['coil', 12]), prerequisites: ['m1'] },
  ],
  nodes: ([
    ['iron-ore', 'item', 0, 55], ['smelt-iron', 'recipe', 246, 55], ['iron', 'item', 492, 55],
    ['roll', 'recipe', 738, 0], ['plate', 'item', 984, 0], ['shape', 'recipe', 738, 110], ['rod', 'item', 984, 110],
    ['scrap', 'item', 0, 153], ['recycle', 'recipe', 246, 153],
    ['copper-ore', 'item', 0, 248], ['smelt-copper', 'recipe', 246, 248], ['copper', 'item', 492, 248],
    ['draw', 'recipe', 738, 248], ['wire', 'item', 984, 248],
    ['coal', 'item', 0, 441], ['smelt-steel', 'recipe', 246, 441], ['steel', 'item', 492, 441], ['slag', 'item', 492, 552],
    ['wind', 'recipe', 738, 441], ['coil', 'item', 984, 441],
  ] satisfies [string, DiagramNode['entityType'], number, number][]).map(([id, entityType, x, y]) => ({
    id: `node-${id}`, referencedEntityId: id, entityType, position: { x, y }, displaySettings: {},
  })),
  groups: [],
  edges: [],
  catalog: defaultCatalog(),
  settings: { grid: true, snap: false, bridges: true, routing: 'orthogonal', compact: false, alternatives: true, collapsedAlternativeItemIds: [], direction: 'LR', spacing: 80 },
} satisfies Project);
sample.items.find(row => row.id === 'iron')!.defaultRecipeId = 'smelt-iron';
