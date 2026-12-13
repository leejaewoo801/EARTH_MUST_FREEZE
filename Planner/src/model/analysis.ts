import { defaultRecipe } from './editor';
import { slotViolation, slotViolations } from './entityOptions';
import { referenceIssues } from './interchange';
import { prerequisitePath } from './milestones';
import type { Item, Milestone, Project, Quantity, Recipe, Ref } from './schema';

export interface Issue {
  severity: 'error' | 'warning'; location: string; message: string; fix: string; ref?: Ref;
}
export interface MilestoneResult {
  possible: boolean;
  requirements: { itemId: string; amount: number; available: boolean }[];
  reasons: string[];
}
export type RecipeChoices = Record<string, string>;
export interface CraftRow { recipeId: string; buildingId: string | null; runs: number; outputs: Quantity[] }
export interface MaterialResult { raw: Quantity[]; intermediate: Quantity[]; surplus: Quantity[]; steps: CraftRow[] }
export interface ProductionRow extends CraftRow {
  perBuilding: number; exactBuildings: number; buildings: number; installed: number; capacity: number; bottleneck: boolean;
}
export interface ProductionResult { raw: Quantity[]; intermediate: Quantity[]; steps: ProductionRow[] }

function indexProject(project: Project) {
  const items = new Map(project.items.map(item => [item.id, item]));
  const buildings = new Map(project.buildings.map(building => [building.id, building]));
  const milestones = new Map(project.milestones.map(milestone => [milestone.id, milestone]));
  const producers = new Map<string, Recipe[]>();
  for (const recipe of project.recipes) for (const itemId of new Set(recipe.outputs.map(output => output.itemId))) {
    const list = producers.get(itemId) ?? [];
    list.push(recipe);
    producers.set(itemId, list);
  }
  return { items, buildings, milestones, producers };
}
type Index = ReturnType<typeof indexProject>;
const validAmount = (value: number) => Number.isFinite(value) && value > 0;

export function availableItems(project: Project, completed: ReadonlySet<string>, maxTier = Infinity, index = indexProject(project)): Set<string> {
  const unlocked = (id: string | null) => id === null || (completed.has(id) && (index.milestones.get(id)?.tier ?? Infinity) <= maxTier);
  const available = new Set(project.items.filter(item => item.raw && unlocked(item.unlockTierId)).map(item => item.id));
  const consumers = new Map<string, Recipe[]>();
  const waiting = new Map<string, number>();
  const queue = [...available];
  const addOutputs = (recipe: Recipe) => {
    for (const { itemId } of recipe.outputs) {
      const output = index.items.get(itemId);
      if (output && unlocked(output.unlockTierId) && !available.has(itemId)) {
        available.add(itemId);
        queue.push(itemId);
      }
    }
  };
  // 해금 가능한 원재료부터 시작해 모든 입력을 확보한 제작법의 출력만 전파한다.
  for (const recipe of project.recipes) {
    const building = recipe.buildingId ? index.buildings.get(recipe.buildingId) : null;
    if (!unlocked(recipe.unlockTierId) || (recipe.buildingId && (!building || !unlocked(building.unlockTierId) || slotViolation(recipe, building))) ||
      !validAmount(recipe.productionTime) || !recipe.outputs.length || [...recipe.inputs, ...recipe.outputs].some(row => !validAmount(row.amount) || !index.items.has(row.itemId))) continue;
    const input = new Set(recipe.inputs.map(row => row.itemId));
    waiting.set(recipe.id, input.size);
    if (!input.size) addOutputs(recipe);
    for (const id of input) {
      const list = consumers.get(id) ?? [];
      list.push(recipe);
      consumers.set(id, list);
    }
  }
  for (const item of queue) for (const recipe of consumers.get(item) ?? []) {
    const remaining = (waiting.get(recipe.id) ?? 0) - 1;
    waiting.set(recipe.id, remaining);
    if (remaining === 0) addOutputs(recipe);
  }
  return available;
}

function acceptedCompletions(index: Index, chosen: ReadonlySet<string>, maxTier: number, excluding: string): Set<string> {
  const completed = new Set<string>();
  let changed = true;
  while (changed) {
    changed = false;
    for (const id of chosen) {
      const row = index.milestones.get(id);
      if (!row || id === excluding || row.tier > maxTier || completed.has(id) || !row.prerequisites.every(prerequisite => completed.has(prerequisite))) continue;
      completed.add(id);
      changed = true;
    }
  }
  return completed;
}

function availabilityReasons(id: string, available: Set<string>, completed: ReadonlySet<string>, milestone: Milestone, index: Index, path = new Set<string>(), budget = { remaining: 96 }): string[] {
  const name = index.items.get(id)?.name ?? id;
  if (budget.remaining-- <= 0) return [`${name} · 하위 제작 재료를 확보할 수 없습니다.`];
  if (available.has(id)) return [];
  if (path.has(id)) return [`${name} · 제작 의존성이 순환합니다.`];
  const item = index.items.get(id);
  if (!item) return [`${name} · 아이템 참조를 찾을 수 없습니다.`];
  const locked = (unlock: string | null) => unlock && !completed.has(unlock) ? index.milestones.get(unlock)?.name ?? unlock : null;
  const itemLock = locked(item.unlockTierId);
  if (itemLock) return [`${name} · ${itemLock} 마일스톤 이후 해금됩니다.`];
  const alternatives = index.producers.get(id) ?? [];
  if (!alternatives.length) return [`${name} · 직접 획득하거나 제작할 방법이 없습니다.`];
  path.add(id);
  const notes = alternatives.slice(0, 8).map(recipe => {
    const recipeLock = locked(recipe.unlockTierId);
    if (recipeLock) return `${recipe.name} · ${recipeLock} 마일스톤 이후 해금됩니다.`;
    const building = recipe.buildingId ? index.buildings.get(recipe.buildingId) : undefined;
    if (recipe.buildingId && !building) return `${recipe.name} · 제작 건물이 누락되었습니다.`;
    const slotError = slotViolation(recipe, building);
    if (slotError) return slotError;
    const buildingLock = building && locked(building.unlockTierId);
    if (buildingLock) return `${recipe.name} · ${building.name} 건물은 ${buildingLock} 마일스톤 이후 해금됩니다.`;
    if (!validAmount(recipe.productionTime) || [...recipe.inputs, ...recipe.outputs].some(row => !validAmount(row.amount))) return `${recipe.name} · 제작 시간이나 재료 수량을 확인하세요.`;
    if (path.size >= 12) return `${recipe.name} · 하위 제작 재료를 확보할 수 없습니다.`;
    const missing = recipe.inputs.filter(row => !available.has(row.itemId));
    const details = missing.slice(0, 4).map(row => availabilityReasons(row.itemId, available, completed, milestone, index, path, budget)[0]);
    return `${recipe.name} · ${details.length ? details.join(' / ') : `T${milestone.tier}에서 생산할 수 없습니다.`}`;
  });
  path.delete(id);
  return notes;
}

export function checkMilestone(project: Project, id: string, chosen: string[], index = indexProject(project)): MilestoneResult {
  const milestone = index.milestones.get(id);
  if (!milestone) throw new Error('마일스톤을 찾을 수 없습니다.');
  const completed = acceptedCompletions(index, new Set(chosen), milestone.tier, id);
  const available = availableItems(project, completed, milestone.tier, index);
  const requirements = milestone.requirements.map(row => ({ ...row, available: validAmount(row.amount) && available.has(row.itemId) }));
  const reasons = milestone.prerequisites.filter(row => !completed.has(row)).map(row => {
    const prerequisite = index.milestones.get(row);
    if (!prerequisite) return `선행 마일스톤 ${row}를 찾을 수 없습니다.`;
    if (prerequisite.tier > milestone.tier) return `${prerequisite.name}의 티어(T${prerequisite.tier})가 목표보다 높습니다.`;
    return `선행 마일스톤 “${prerequisite.name}”을 완료해야 합니다.`;
  });
  for (const row of requirements.filter(row => !row.available)) {
    if (!validAmount(row.amount)) { reasons.push(`${index.items.get(row.itemId)?.name ?? row.itemId} · 목표 수량을 확인하세요.`); continue; }
    reasons.push(...availabilityReasons(row.itemId, available, completed, milestone, index));
  }
  return { possible: !reasons.length, requirements, reasons: [...new Set(reasons)] };
}

function attainablePrerequisites(project: Project, milestone: Milestone, index: Index) {
  const candidates = new Set<string>();
  const queue = [...milestone.prerequisites];
  for (const id of queue) {
    if (id === milestone.id || candidates.has(id)) continue;
    const prerequisite = index.milestones.get(id);
    if (!prerequisite || prerequisite.tier > milestone.tier) continue;
    candidates.add(id);
    queue.push(...prerequisite.prerequisites);
  }
  const completed: string[] = [];
  let changed = true;
  while (changed) {
    changed = false;
    for (const id of candidates) {
      if (completed.includes(id) || !checkMilestone(project, id, completed, index).possible) continue;
      completed.push(id);
      changed = true;
    }
  }
  return completed;
}

function cycles(graph: ReadonlyMap<string, string[]>) {
  const visited = new Set<string>();
  const path = new Set<string>();
  const cycleNodes = new Set<string>();
  const result: string[][] = [];
  for (const root of graph.keys()) {
    if (visited.has(root)) continue;
    const stack = [{ id: root, neighbors: (graph.get(root) ?? [])[Symbol.iterator]() }];
    visited.add(root);
    path.add(root);
    while (stack.length) {
      const current = stack.at(-1)!;
      const next = current.neighbors.next();
      if (next.done) { path.delete(current.id); stack.pop(); continue; }
      const id = next.value;
      if (path.has(id) && !cycleNodes.has(id)) {
        const cycle = stack.slice(stack.findIndex(frame => frame.id === id)).map(frame => frame.id);
        for (const item of cycle) cycleNodes.add(item);
        result.push([...cycle, id]);
      }
      if (visited.has(id)) continue;
      visited.add(id);
      path.add(id);
      stack.push({ id, neighbors: (graph.get(id) ?? [])[Symbol.iterator]() });
    }
  }
  return result;
}

export function validateProject(project: Project): Issue[] {
  const index = indexProject(project);
  const issues: Issue[] = referenceIssues(project).map(row => ({
    ...row, severity: 'error', fix: row.duplicate ? '중복된 행 또는 노드에 고유 ID를 지정하세요.' : '참조를 삭제하거나 목록에서 유효한 대상을 선택하세요.',
  }));
  const allAvailable = availableItems(project, new Set(index.milestones.keys()), Infinity, index);
  const graph = new Map<string, string[]>();
  for (const item of project.items) {
    const ref = { type: 'item', id: item.id } as const;
    const recipes = index.producers.get(item.id) ?? [];
    const fallbackDefaults = recipes.filter(recipe => recipe.isDefault);
    if (fallbackDefaults.length > 1 && !item.defaultRecipeId) issues.push({
      ref, location: item.name, severity: 'error', message: `기본 제작법 후보가 ${fallbackDefaults.length}개 있습니다.`, fix: '아이템 속성에서 기본 제작법을 지정하세요.',
    });
    if (item.defaultRecipeId && !recipes.some(recipe => recipe.id === item.defaultRecipeId)) issues.push({
      ref, location: item.name, severity: 'error', message: '기본 제작법이 이 아이템을 생산하지 않습니다.', fix: '출력 결과물 또는 기본 제작법을 바꾸세요.',
    });
    if (!allAvailable.has(item.id)) issues.push({
      ref, location: item.name, severity: 'error', message: '해금 이후에도 아이템을 생산하거나 획득할 수 없습니다.', fix: '직접 획득을 허용하거나 생산 가능한 제작법을 구성하세요.',
    });
    graph.set(item.id, recipes.flatMap(recipe => recipe.inputs.map(row => row.itemId)));
  }
  for (const recipe of project.recipes) {
    const ref = { type: 'recipe', id: recipe.id } as const;
    const building = recipe.buildingId ? index.buildings.get(recipe.buildingId) : undefined;
    for (const violation of slotViolations(recipe, building)) issues.push({
      ref, location: recipe.name, severity: 'error', message: violation.message,
      fix: violation.field === 'inputSlots' ? '재료 종류를 줄이거나 입력 슬롯이 더 많은 건물을 지정하세요.'
        : '출력 아이템 종류를 줄이거나 출력 슬롯이 더 많은 건물을 지정하세요.',
    });
    if (!validAmount(recipe.productionTime)) issues.push({ ref, location: recipe.name, severity: 'error', message: '제작 시간이 유효하지 않습니다.', fix: '0초보다 긴 제작 시간을 입력하세요.' });
    if (recipe.outputs.length === 0) issues.push({ ref, location: recipe.name, severity: 'warning', message: '출력 결과물이 없습니다.', fix: '최소 한 가지 출력 아이템을 연결하세요.' });
    for (const [label, list] of [['입력', recipe.inputs], ['출력', recipe.outputs]] as const) {
      if (list.some(row => !validAmount(row.amount))) issues.push({ ref, location: recipe.name, severity: 'error', message: `${label} 수량이 유효하지 않습니다.`, fix: '각 아이템의 수량을 양수로 입력하세요.' });
      if (new Set(list.map(row => row.itemId)).size !== list.length) issues.push({ ref, location: recipe.name, severity: 'warning', message: `같은 아이템이 ${label} 목록에 여러 번 있습니다.`, fix: '같은 항목을 한 행으로 합치세요.' });
    }
  }
  for (const cycle of cycles(graph)) {
    const id = cycle[0]!;
    issues.push({
      severity: 'error', ref: { type: 'item', id }, location: index.items.get(id)?.name ?? id,
      message: `순환 제작 경로 — ${cycle.map(id => index.items.get(id)?.name ?? id).join(' → ')}`,
      fix: '순환 경로의 입력을 수정하거나 순환이 없는 제작법을 선택하세요.',
    });
  }
  for (const milestone of project.milestones) {
    const ref = { type: 'milestone', id: milestone.id } as const;
    if (milestone.prerequisites.some(id => prerequisitePath(project.milestones, id, milestone.id))) {
      issues.push({ ref, location: milestone.name, severity: 'error', message: '선행 마일스톤이 순환합니다.', fix: '선행 조건을 제거하거나 올바른 순서로 연결하세요.' });
      continue;
    }
    const result = checkMilestone(project, milestone.id, attainablePrerequisites(project, milestone, index), index);
    if (!result.possible) issues.push({
      ref, location: milestone.name, severity: 'error', message: result.reasons.join('\n'),
      fix: '목표 아이템과 건물의 해금을 앞당기거나 선행 마일스톤을 수정하세요.',
    });
  }
  return issues;
}

function planGraph(project: Project, itemId: string, choices: RecipeChoices) {
  const index = indexProject(project);
  const chosen = new Map<string, Recipe | undefined>();
  const order: string[] = [];
  const path = new Set<string>();
  const done = new Set<string>();
  function visit(id: string) {
    if (path.has(id)) throw new Error(`선택한 제작 경로가 순환합니다 — ${[...path, id].map(id => index.items.get(id)?.name ?? id).join(' → ')}`);
    if (done.has(id)) return;
    const item = index.items.get(id);
    if (!item) throw new Error(`아이템 참조를 찾을 수 없습니다 (${id}).`);
    const list = index.producers.get(id) ?? [];
    const override = choices[id];
    const recipe = override ? list.find(row => row.id === override) : item.raw ? undefined : defaultRecipe(item, list);
    if (override && !recipe) throw new Error(`“${item.name}”의 선택 제작법을 찾을 수 없습니다.`);
    if (!recipe && !item.raw) throw new Error(`“${item.name}”을 획득할 수 없습니다. 제작법이나 직접 획득 설정을 확인하세요.`);
    chosen.set(id, recipe);
    path.add(id);
    if (recipe) {
      if (!validAmount(recipe.productionTime) || [...recipe.inputs, ...recipe.outputs].some(row => !validAmount(row.amount))) throw new Error(`“${recipe.name}”의 수량 또는 제작 시간이 유효하지 않습니다.`);
      if (recipe.buildingId && !index.buildings.has(recipe.buildingId)) throw new Error(`“${recipe.name}”의 제작 건물이 누락되었습니다.`);
      const slotError = recipe.buildingId ? slotViolation(recipe, index.buildings.get(recipe.buildingId)) : undefined;
      if (slotError) throw new Error(slotError);
      if (recipe.outputs.some(row => !index.items.has(row.itemId))) throw new Error(`“${recipe.name}”의 출력 아이템 참조가 누락되었습니다.`);
      for (const input of recipe.inputs) visit(input.itemId);
    }
    order.push(id);
    path.delete(id);
    done.add(id);
  }
  visit(itemId);
  return { chosen, order: order.reverse(), index };
}

const MARGIN = 1e-10;
const add = (map: Map<string, number>, id: string, increment: number) => {
  const value = (map.get(id) ?? 0) + increment;
  if (!Number.isFinite(value) || value > Number.MAX_SAFE_INTEGER) throw new Error('계산 수량이 지원 범위를 벗어났습니다.');
  map.set(id, value);
};
const entries = (values: Map<string, number>) => [...values].filter(([, amount]) => amount > 0).map(([itemId, amount]) => ({ itemId, amount }));
const yieldOf = (recipe: Recipe, id: string) => recipe.outputs.reduce((amount, row) => amount + (row.itemId === id ? row.amount : 0), 0);
// 정수에 가까운 소수 연산의 오차만 보정한다. 양수인 아주 작은 수요에도 제작 1회를 잡는다.
const roundBatch = (value: number) => Math.max(1, Math.ceil(value - Math.min(MARGIN, Math.abs(value) * Number.EPSILON * 8)));

function calculate(project: Project, target: string, amount: number, choices: RecipeChoices, batches: boolean): MaterialResult {
  if (!validAmount(amount) || amount > Number.MAX_SAFE_INTEGER) throw new Error('목표 수량은 지원 범위의 양수여야 합니다.');
  const { chosen, order, index } = planGraph(project, target, choices);
  if (!batches && [...chosen.values()].some(recipe => recipe && new Set(recipe.outputs.map(row => row.itemId)).size > 1)) {
    throw new Error('서로 다른 부산물이 나오는 제작법은 생산량 계산에서 지원하지 않습니다. 단일 출력 제작법을 선택하거나 재료 계산에서 부산물 수량을 확인하세요.');
  }
  const demand = new Map([[target, amount]]);
  const inventory = new Map<string, number>();
  const raw = new Map<string, number>();
  const intermediate = new Map<string, number>();
  const steps = new Map<string, CraftRow>();
  // 목표에서 원재료 방향으로 내려가며 여러 단계의 동일 재료 수요를 합산한 다음 제작 묶음을 올림한다.
  for (const id of order) {
    const required = demand.get(id) ?? 0;
    if (required <= 0) continue;
    const recipe = chosen.get(id);
    if (recipe && id !== target) add(intermediate, id, required);
    const stock = inventory.get(id) ?? 0;
    const net = Math.max(0, required - stock);
    inventory.set(id, Math.max(0, stock - required));
    if (net <= 0) continue;
    if (!recipe) { add(raw, id, net); continue; }
    const yieldAmount = yieldOf(recipe, id);
    const runs = batches ? roundBatch(net / yieldAmount) : net / yieldAmount;
    if (!validAmount(runs) || runs > Number.MAX_SAFE_INTEGER) throw new Error('제작 횟수가 지원 범위를 벗어났습니다.');
    const step = steps.get(recipe.id) ?? { recipeId: recipe.id, buildingId: recipe.buildingId, runs: 0, outputs: [] };
    step.runs += runs;
    steps.set(recipe.id, step);
    for (const row of recipe.inputs) add(demand, row.itemId, row.amount * runs);
    if (batches) {
      for (const row of recipe.outputs) add(inventory, row.itemId, row.amount * runs);
      inventory.set(id, Math.max(0, (inventory.get(id) ?? 0) - net));
    }
  }
  // 이미 처리한 품목의 잉여도 결과에 남겨, 부산물의 총 생산량과 잔량을 확인할 수 있게 한다.
  for (const step of steps.values()) {
    const recipe = project.recipes.find(row => row.id === step.recipeId)!;
    const yields = new Map<string, number>();
    for (const output of recipe.outputs) add(yields, output.itemId, output.amount * step.runs);
    step.outputs = entries(yields);
  }
  for (const id of raw.keys()) if (!index.items.has(id)) throw new Error(`원재료 참조 누락 (${id})`);
  return { raw: entries(raw), intermediate: entries(intermediate), surplus: entries(inventory), steps: [...steps.values()].reverse() };
}

export function materials(project: Project, target: string, amount: number, choices: RecipeChoices = {}) {
  return calculate(project, target, amount, choices, true);
}

export function production(project: Project, target: string, rate: number, utilization: number, choices: RecipeChoices = {}, capacities: Record<string, number> = {}): ProductionResult {
  if (!validAmount(utilization) || utilization > 100) throw new Error('가동률을 0%보다 크고 100% 이하로 입력하세요.');
  const result = calculate(project, target, rate, choices, false);
  const recipes = new Map(project.recipes.map(recipe => [recipe.id, recipe]));
  return {
    raw: result.raw, intermediate: result.intermediate,
    steps: result.steps.map(step => {
      const recipe = recipes.get(step.recipeId)!;
      const perBuilding = 60 / recipe.productionTime * utilization / 100;
      const exactBuildings = step.runs / perBuilding;
      if (!validAmount(exactBuildings) || exactBuildings > Number.MAX_SAFE_INTEGER) throw new Error('필요한 설비 수가 지원 범위를 벗어났습니다.');
      const buildings = roundBatch(exactBuildings);
      const installed = capacities[recipe.id] ?? buildings;
      if (!Number.isSafeInteger(installed) || installed < 0) throw new Error('보유 설비 수는 0 이상의 정수여야 합니다.');
      const capacity = installed * perBuilding;
      return { ...step, perBuilding, exactBuildings, buildings, installed, capacity, bottleneck: capacity + MARGIN < step.runs };
    }),
  };
}

export function alternativeRecipes(project: Project): { item: Item; recipes: Recipe[] }[] {
  const { producers } = indexProject(project);
  return project.items.flatMap(item => {
    const recipes = producers.get(item.id) ?? [];
    return recipes.length > 1 || (item.raw && recipes.length) ? [{ item, recipes }] : [];
  });
}
