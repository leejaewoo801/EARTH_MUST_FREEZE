import type { DiagramEdge, Entities, EntityType, Project } from './schema';
import { byName } from './entityOptions';
import { tierCode } from './milestones';

export type TierMode = 'all' | 'exact' | 'through' | 'dim' | 'accent';
export const tierModes: Record<TierMode, string> = {
  all: '전체 티어', exact: '해당 티어만', through: '이전 티어 포함', dim: '미해금 흐리게', accent: '신규 해금 강조',
};

function initialTier(project: Project, entity: Entities[EntityType]) {
  if ('objectives' in entity) return undefined;
  if ('tier' in entity) return entity;
  const id = 'levels' in entity ? entity.levels[1]?.unlockTierId : entity.unlockTierId;
  return project.milestones.find(row => row.id === id);
}

export function getTier(project: Project, entity: Entities[EntityType]): number {
  return initialTier(project, entity)?.tier ?? 0;
}

export function entityTierCode(project: Project, entity: Entities[EntityType]) {
  const tier = initialTier(project, entity);
  return tier ? tierCode(tier) : 'T0';
}

// 연구와 서브 목표는 필터에 해당하는 단계가 하나라도 있으면 표시한다.
export function sheetTierDisplay(project: Project, row: Entities[EntityType], tier: number, mode: TierMode) {
  if ('objectives' in row) return 'normal';
  if (!('levels' in row) || row.levels.length < 2 || mode === 'all') return tierDisplay(getTier(project, row), tier, mode);
  const choices = row.levels.slice(1).map(level => project.milestones.find(m => m.id === level.unlockTierId)?.tier ?? 0);
  const match = choices.find(value => value === tier);
  return tierDisplay(match ?? choices.reduce((a, b) => Math.min(a, b)), tier, mode);
}

export function tierFilterOptions(project: Project) {
  // 같은 번호에 여러 마일스톤이 있으면 한 필터에 이름을 모두 표시한다.
  const names = new Map<number, string[]>([[0, [project.catalog.initialTierName]]]);
  for (const { tier, name } of byName(project.milestones.filter(row => !row.subTier))) {
    const group = names.get(tier);
    if (group) group.push(name);
    else names.set(tier, [name]);
  }
  return [...names].sort(([a], [b]) => a - b).map(([tier, group]) => ({ tier, label: `T${tier} · ${group.join(', ')}` }));
}

export function tierDisplay(value: number, tier: number, mode: TierMode): 'hide' | 'normal' | 'dim' | 'accent' {
  if ((mode === 'exact' && value !== tier) || (mode === 'through' && value > tier)) return 'hide';
  if (mode === 'dim' && value > tier) return 'dim';
  return mode === 'accent' && value === tier ? 'accent' : 'normal';
}

export function matchingEntities<T extends { id: string; name: string }>(rows: readonly T[], query: string, limit?: number) {
  const needle = query.trim().toLocaleLowerCase();
  if (!needle) return byName(rows).slice(0, limit);
  const matches = rows.filter(item => item.name.toLocaleLowerCase().includes(needle)).sort((a, b) => {
    const score = (name: string) => name.toLocaleLowerCase() === needle ? -1 : name.toLocaleLowerCase().indexOf(needle);
    return score(a.name) - score(b.name) || a.name.length - b.name.length || a.name.localeCompare(b.name, 'ko');
  }).slice(0, limit);
  return byName(matches);
}

export function dependencyPath(edges: DiagramEdge[], roots: string[], maxDepth = Infinity) {
  const upstream = new Map<string, DiagramEdge[]>();
  const downstream = new Map<string, DiagramEdge[]>();
  for (const edge of edges) {
    if (edge.edgeType === 'reference') continue;
    for (const [index, id] of [[upstream, edge.targetNodeId], [downstream, edge.sourceNodeId]] as const) {
      const list = index.get(id) ?? [];
      list.push(edge);
      index.set(id, list);
    }
  }
  const nodeIds = new Set(roots);
  const edgeIds = new Set<string>();
  // 상류와 하류를 따로 탐색해 같은 재료를 사용하는 다른 가지로 넘어가지 않는다.
  for (const index of [upstream, downstream]) {
    const seen = new Set(roots);
    const queue = roots.map(id => ({ id, depth: 0 }));
    for (const { id, depth } of queue) {
      if (depth >= maxDepth) continue;
      for (const edge of index.get(id) ?? []) {
        const next = index === upstream ? edge.sourceNodeId : edge.targetNodeId;
        nodeIds.add(next);
        edgeIds.add(edge.id);
        if (!seen.has(next)) {
          seen.add(next);
          queue.push({ id: next, depth: depth + 1 });
        }
      }
    }
  }
  return { nodeIds, edgeIds };
}
