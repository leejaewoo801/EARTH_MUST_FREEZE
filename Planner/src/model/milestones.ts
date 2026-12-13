import type { Milestone } from './schema';

export function tierCode(row: Pick<Milestone, 'tier' | 'subTier'>) {
  return row.subTier ? `T${row.tier}-${row.subTier}` : `T${row.tier}`;
}

export function unlockTierOptions(rows: readonly Milestone[]) {
  // T0의 하위 단계는 parentId가 없으므로 하위 번호로 구분한다.
  return rows.filter(row => row.subTier !== undefined)
    .sort((a, b) => a.tier - b.tier || a.subTier! - b.subTier!);
}

export function nextSubTier(rows: readonly Milestone[], tier: number) {
  return rows.reduce((max, row) => row.tier === tier ? Math.max(max, row.subTier ?? 0) : max, 0) + 1;
}

export function checkTierHierarchy(rows: readonly Milestone[]) {
  const parents = new Map(rows.filter(row => !row.subTier).map(row => [row.id, row.tier]));
  const numbers = new Set<string>();
  for (const row of rows) {
    if (row.subTier === undefined) {
      if (row.tier < 1 || row.parentId) throw new Error('상위 티어 번호는 1 이상이어야 합니다.');
      continue;
    }
    // T0은 별도 마일스톤 ID 없이 시작하므로 T0의 하위 단계에는 상위 참조가 없다.
    if (row.tier === 0 ? row.parentId !== undefined
      : !row.parentId || parents.get(row.parentId) !== row.tier || !row.prerequisites.includes(row.parentId)) {
      throw new Error(`${tierCode(row)}의 상위 티어와 선행 조건을 확인하세요.`);
    }
    const code = tierCode(row);
    if (numbers.has(code)) throw new Error(`이미 사용 중인 소규모 티어 번호입니다 (${code}).`);
    numbers.add(code);
  }
}

export function prerequisitePath(milestones: readonly Milestone[], start: string, target: string): string[] | undefined {
  const rows = new Map(milestones.map(milestone => [milestone.id, milestone]));
  const predecessors = new Map<string, string | null>([[start, null]]);
  const queue = [start];
  for (const current of queue) {
    if (current === target) {
      const path: string[] = [];
      let cursor: string | null = current;
      while (cursor !== null) { path.push(cursor); cursor = predecessors.get(cursor) ?? null; }
      return path.reverse();
    }
    for (const adjacent of rows.get(current)?.prerequisites ?? []) {
      if (predecessors.has(adjacent)) continue;
      predecessors.set(adjacent, current);
      queue.push(adjacent);
    }
  }
}

export function checkMilestoneEdit(milestones: readonly Milestone[], next: Milestone) {
  const old = milestones.find(row => row.id === next.id);
  for (const prerequisite of next.prerequisites) {
    if (old?.prerequisites.includes(prerequisite)) continue;
    const linked = prerequisitePath(milestones, prerequisite, next.id);
    if (linked) {
      const names = linked.map(id => milestones.find(row => row.id === id)?.name ?? next.name);
      throw new Error(`선행 마일스톤이 순환합니다 — ${[next.name, ...names].join(' → ')}`);
    }
  }
}
