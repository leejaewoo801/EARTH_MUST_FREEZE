import { z } from 'zod';
import { migrateRecipeNodes } from './diagramMigration';
import { buildingSizeSchema, slotCountSchema } from './entityOptions';
import { checkTierHierarchy } from './milestones';
import { migrateResearch, researchStructureError } from './research';
import { goalStructureError } from './subGoals';
import { chapterSchema } from './mainGoals';
import type { Chapter } from './mainGoals';

export const SCHEMA_VERSION = 11;
export const categoryTypes = ['item', 'building', 'recipe', 'research'] as const;
export type CategoryType = typeof categoryTypes[number];
export const categoryKeys = { item: 'categories', building: 'buildingCategories', recipe: 'recipeCategories', research: 'researchCategories' } as const;
export const unassigned = '미지정';
const category = z.string().trim().default(unassigned).transform(value => value || unassigned);
const id = z.string().trim().min(1);
const name = z.string().trim().min(1);
const unlock = id.nullable();
export const quantitySchema = z.object({ itemId: id, amount: z.number().positive() });
const base = { id, name, description: z.string() };
const coded = { ...base, code: id.optional() };
const withCode = <T extends { id: string; code?: string }>(row: T) => ({ ...row, code: row.code ?? row.id });
export const itemSchema = z.object({
  ...coded, category: z.string(), icon: z.string().optional(), unlockTierId: unlock,
  tags: z.array(z.string()), raw: z.boolean().default(true),
  defaultRecipeId: unlock.default(null),
}).transform(withCode);
export const recipeSchema = z.object({
  ...coded, category, inputs: z.array(quantitySchema), outputs: z.array(quantitySchema),
  productionTime: z.number().positive(), buildingId: id.nullable(), unlockTierId: unlock,
  isDefault: z.boolean(),
}).transform(withCode);
export const buildingSchema = z.object({
  ...coded, category, unlockTierId: unlock, supportedRecipeIds: z.array(id),
  sizeX: buildingSizeSchema.default(1), sizeZ: buildingSizeSchema.default(1),
  inputSlots: slotCountSchema.default(3), outputSlots: slotCountSchema.default(3),
  requirements: z.array(quantitySchema).refine(rows => new Set(rows.map(row => row.itemId)).size === rows.length).default([]),
}).transform(withCode);
export const milestoneSchema = z.object({
  ...base, tier: z.int().nonnegative(), parentId: id.optional(), subTier: z.int().positive().optional(),
  requirements: z.array(quantitySchema), prerequisites: z.array(id),
});
// 레벨의 식별자는 연구의 내부 ID와 level의 조합이다. 해금 단계는 기존 마일스톤을 참조한다.
const researchLevelSchema = z.object({
  level: z.int().nonnegative(), unlockTierId: unlock.default(null),
  requirements: z.array(quantitySchema).default([]),
  effects: z.array(z.object({ type: id, value: z.number() })).default([]),
});
export type ResearchLevel = z.infer<typeof researchLevelSchema>;
export const researchSchema = z.preprocess(migrateResearch, z.object({
  ...coded, category, researchBuildingId: unlock.default(null), targetBuildingIds: z.array(id).default([]),
  levels: z.array(researchLevelSchema),
}).transform(withCode));
// 서브 목표는 메인 마일스톤의 진행 조건과 별도로 저장한다. 보상은 해당 단계까지의 누적 퍼센트다.
export const subGoalSchema = z.object({
  ...base, code: id, facilityId: unlock, rewardId: id,
  levels: z.array(z.object({
    level: z.int().nonnegative(), name, description: z.string(), unlockTierId: unlock,
    requirements: z.array(z.object({ itemId: id, amount: z.int().positive() })), rewardPercent: z.number().nonnegative(),
  })).min(1),
});
export type SubGoal = z.infer<typeof subGoalSchema>;
export type SubGoalLevel = SubGoal['levels'][number];
const nodeTypes = ['item', 'recipe', 'building', 'milestone'] as const;
export const entityTypes = [...nodeTypes, 'research', 'mainGoal', 'subGoal'] as const;
export const sheetTypes = entityTypes.filter(type => type !== 'milestone');
export type SheetType = typeof sheetTypes[number];
const point = z.object({ x: z.number(), y: z.number() });
export const nodeSchema = z.object({
  id, referencedEntityId: id, entityType: z.enum(nodeTypes), position: point,
  displaySettings: z.object({ groupId: id.optional() }).default({}),
});
export const routing = z.enum(['orthogonal', 'straight', 'curve']);
export const edgeSchema = z.object({
  id, sourceNodeId: id, targetNodeId: id,
  sourceSlot: slotCountSchema.optional(), targetSlot: slotCountSchema.optional(),
  edgeType: z.enum(['input', 'output', 'reference']),
  routingSettings: z.object({ style: routing.optional() }).default({}),
});
export const groupSchema = z.object({
  id, name, color: z.string().regex(/^#[0-9a-f]{6}$/i), collapsed: z.boolean(),
});
export const settingsSchema = z.object({
  grid: z.boolean(), snap: z.boolean(), bridges: z.boolean(), routing, compact: z.boolean(),
  alternatives: z.boolean().default(true), collapsedAlternativeItemIds: z.array(id).default([]),
  direction: z.enum(['LR', 'TB']), spacing: z.number().min(20).max(300),
  viewport: point.extend({ zoom: z.number().min(.1).max(4) }).optional(),
});
export const defaultSettings: z.infer<typeof settingsSchema> = {
  grid: true, snap: false, bridges: true, routing: 'orthogonal', compact: false, alternatives: true, collapsedAlternativeItemIds: [], direction: 'LR', spacing: 80,
};
// 기존 효과의 식별자는 계속 사용하고, 이름과 단위는 프로젝트에서 관리한다.
export const researchEffectSchema = z.object({ id, label: name, unit: z.string().trim() });
export type ResearchEffect = z.infer<typeof researchEffectSchema>;
export const defaultResearchEffects = (): ResearchEffect[] => [
  { id: 'ProductionSpeed', label: '생산 속도', unit: '%' },
  { id: 'ProductionYield', label: '생산 수율', unit: '%' },
  { id: 'TransportCapacity', label: '운송량', unit: '개/min' },
];
const buildingRuleSchema = z.object({
  category: name, limitNewConstruction: z.boolean().default(false), penalizeExistingFacilities: z.boolean().default(false),
});
export type BuildingRule = z.infer<typeof buildingRuleSchema>;
export const rewardSchema = z.object({ id, name });
export type Reward = z.infer<typeof rewardSchema>;
const catalogSchema = z.object({
  subGoalRewards: z.array(rewardSchema).min(1)
    .refine(rows => new Set(rows.map(row => row.id)).size === rows.length, '서브 목표 보상 아이디가 중복됩니다.')
    .refine(rows => new Set(rows.map(row => row.name)).size === rows.length, '서브 목표 보상 이름이 중복됩니다.')
    .default(() => [
      { id: 'researchDeliveryReduction', name: '연구 납품 요구량 감소(%)' },
      { id: 'extraExtractionChance', name: '자원 추가 추출 확률 증가(%)' },
      { id: 'inventoryCapacity', name: '인벤토리 용량 증가(%)' },
    ]),
  categories: z.array(name).default([]), excludedDefaultRecipeIds: z.array(id).default([]),
  initialTierName: name.default('초기 해금'),
  researchCategories: z.array(name).min(1).default(() => [unassigned]),
  researchEffects: z.array(researchEffectSchema)
    .refine(rows => new Set(rows.map(row => row.id)).size === rows.length, '연구 효과 아이디가 중복됩니다.')
    .refine(rows => new Set(rows.map(row => row.label)).size === rows.length, '연구 효과 이름이 중복됩니다.')
    .default(defaultResearchEffects),
  buildingCategoryRules: z.array(buildingRuleSchema)
    .refine(rows => new Set(rows.map(row => row.category)).size === rows.length, '건물 분류별 설정이 중복됩니다.').default([]),
  // 건물과 제작법은 첫 항목을 기본 분류로 사용한다. 기본 분류의 이름도 프로젝트별로 바꿀 수 있다.
  buildingCategories: z.array(name).min(1).default(() => [unassigned, '생산 건물', '가공 건물', '저장 건물', '건설 구조물', '문명 재건 시설']),
  recipeCategories: z.array(name).min(1).default(() => [
    unassigned, '채굴', '금속 분리', '정밀 추출', '화학 추출', '금속 가공', '화학 가공', '화합물 배합',
    '합금 주조', '부품 조립', '반도체 가공', '전자 장치 제조', '정밀 조립', '종합 제조',
  ]),
});
export const defaultCatalog = () => catalogSchema.parse({});
export const projectSchema = z.object({
  schemaVersion: z.literal(SCHEMA_VERSION), name, items: z.array(itemSchema), recipes: z.array(recipeSchema),
  buildings: z.array(buildingSchema), milestones: z.array(milestoneSchema), research: z.array(researchSchema).default([]),
  mainGoals: z.array(chapterSchema).refine(rows => new Set(rows.map(row => row.chapterNumber)).size === rows.length,
    '챕터 번호가 중복됩니다.').default([]),
  subGoals: z.array(subGoalSchema).default([]),
  nodes: z.array(nodeSchema), edges: z.array(edgeSchema), groups: z.array(groupSchema).default([]),
  settings: settingsSchema, catalog: catalogSchema.default(defaultCatalog),
}).superRefine((project, ctx) => {
  // 단계 값의 유효 범위는 해당 파일에 저장된 효과 단위로 검사한다.
  project.subGoals.forEach((row, index) => {
    const message = goalStructureError(row);
    if (message) ctx.addIssue({ code: 'custom', path: ['subGoals', index], message });
  });
  project.research.forEach((row, index) => {
    const message = researchStructureError(row, project.catalog.researchEffects);
    if (message) ctx.addIssue({ code: 'custom', path: ['research', index], message });
  });
});
export type Project = z.infer<typeof projectSchema>;
export type Item = z.infer<typeof itemSchema>;
export type Recipe = z.infer<typeof recipeSchema>;
export type Building = z.infer<typeof buildingSchema>;
export type Milestone = z.infer<typeof milestoneSchema>;
export type Research = z.infer<typeof researchSchema>;
export type DiagramNode = z.infer<typeof nodeSchema>;
export type DiagramEdge = z.infer<typeof edgeSchema>;
export type Quantity = z.infer<typeof quantitySchema>;
export type EntityType = typeof entityTypes[number];
export interface Entities { item: Item; recipe: Recipe; building: Building; milestone: Milestone; research: Research; mainGoal: Chapter; subGoal: SubGoal }
export type Ref = { type: EntityType; id: string };
export const labels: Record<EntityType, string> = { item: '아이템', recipe: '제작법', building: '건물', milestone: '마일스톤', research: '연구', mainGoal: '메인 목표', subGoal: '서브 목표' };

export function defaultCategory(project: Project, type: CategoryType) {
  return type === 'item' ? '' : project.catalog[categoryKeys[type]][0]!;
}

export function emptyProject(name = '새 프로젝트'): Project {
  return {
    schemaVersion: SCHEMA_VERSION, name, items: [], recipes: [], buildings: [], milestones: [], research: [], mainGoals: [], subGoals: [],
    nodes: [], edges: [], groups: [], settings: { ...defaultSettings }, catalog: defaultCatalog(),
  };
}

export function serialize(project: Project): string {
  return JSON.stringify(project, null, 2);
}

export function deserialize(contents: string): Project {
  let data: unknown;
  try { data = JSON.parse(contents.replace(/^\uFEFF/, '')); }
  catch { throw new Error('JSON 형식을 읽을 수 없습니다. 프로젝트 파일이 맞는지 확인하세요.'); }
  let legacy = false;
  if (typeof data === 'object' && data !== null && 'schemaVersion' in data) {
    switch (data.schemaVersion) {
      case 0: legacy = true; data = { ...data, schemaVersion: SCHEMA_VERSION, settings: { ...defaultSettings, ...('settings' in data && typeof data.settings === 'object' ? data.settings : {}) } }; break;
      case 1: legacy = true; data = { ...data, schemaVersion: SCHEMA_VERSION }; break;
      case 2:
      case 3:
      case 4:
      case 5:
      case 6:
      case 7:
      case 8:
      case 9:
      case 10: data = { ...data, schemaVersion: SCHEMA_VERSION }; break;
      case SCHEMA_VERSION: break;
      default: throw new Error(`지원하지 않는 파일 버전입니다 (${String(data.schemaVersion)}).`);
    }
  }
  const result = projectSchema.safeParse(data);
  if (!result.success) {
    const fields = result.error.issues.slice(0, 8).map(issue => {
      const location = issue.path.join('.') || '프로젝트';
      const problem = issue.code === 'custom' ? issue.message : issue.code === 'too_small' ? '최솟값을 충족해야 합니다' : '필드 형식이나 값이 올바르지 않습니다';
      return `${location} — ${problem}`;
    });
    throw new Error(fields.join('\n'));
  }
  checkTierHierarchy(result.data.milestones);
  return legacy ? migrateRecipeNodes(result.data) : result.data;
}
