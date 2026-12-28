import type { Project, Reward, SubGoal, SubGoalLevel } from './schema';

export const facilityCategory = '문명 재건 시설';

export function initialGoalLevel(): SubGoalLevel {
  return { level: 0, name: '초기 상태', description: '', unlockTierId: null, requirements: [], rewardPercent: 0 };
}

// 이름을 바꿔도 각 서브 목표의 보상 참조는 유지한다.
export function updateRewards(project: Project, draft: Reward[]): Project {
  const rewards = draft.map(row => ({ ...row, name: row.name.trim() }));
  if (!rewards.length || rewards.some(row => !row.name)) throw new Error('서브 목표 보상 이름을 입력하세요.');
  if (new Set(rewards.map(row => row.name)).size !== rewards.length) throw new Error('서브 목표 보상 이름이 중복됩니다.');
  const ids = new Set(rewards.map(row => row.id));
  if (ids.size !== rewards.length || ids.has('')) throw new Error('보상 아이디가 올바르지 않습니다.');
  const before = project.catalog.subGoalRewards;
  if (before.some(entry => !ids.has(entry.id))) throw new Error('기존 보상 종류를 유지하세요.');
  if (before.length === rewards.length && before.every((row, index) => row.name === rewards[index]?.name && row.id === rewards[index]?.id)) return project;
  return { ...project, catalog: { ...project.catalog, subGoalRewards: rewards } };
}

export function goalStructureError(row: SubGoal) {
  if (!row.levels.length) return 'Lv.0 초기 상태가 필요합니다.';
  for (const [index, level] of row.levels.entries()) {
    if (level.level !== index) return `Lv.${index}부터 단계 번호가 연속적이지 않습니다.`;
    if (!level.name.trim()) return `Lv.${index}의 단계별 목표 이름을 입력하세요.`;
    if (index === 0 && (level.requirements.length || level.unlockTierId !== null || level.rewardPercent !== 0)) {
      return 'Lv.0은 해금 조건과 요구 아이템 없이 누적 보상 0%로 시작합니다.';
    }
    if (!Number.isFinite(level.rewardPercent) || level.rewardPercent < 0) return `Lv.${index}의 누적 보상은 0 이상의 숫자로 입력하세요.`;
    if (index && level.rewardPercent < row.levels[index - 1]!.rewardPercent) return `Lv.${index}의 누적 보상은 이전 단계보다 작을 수 없습니다.`;
    const items = new Set<string>();
    for (const item of level.requirements) {
      if (!Number.isSafeInteger(item.amount) || item.amount <= 0) return `Lv.${index}의 요구 아이템 수량은 양의 정수로 입력하세요.`;
      if (items.has(item.itemId)) return `Lv.${index}에 같은 아이템은 한 번만 지정하세요.`;
      items.add(item.itemId);
    }
  }
}

export function goalIssues(project: Project, row: SubGoal): string[] {
  const issues: string[] = [];
  const error = goalStructureError(row);
  if (error) issues.push(error);
  if (row.facilityId !== null && !project.buildings.some(b => b.id === row.facilityId && b.category === facilityCategory)) {
    issues.push('담당 건물을 문명 재건 시설에서 선택하거나 미지정으로 변경하세요.');
  }
  if (!project.catalog.subGoalRewards.some(reward => reward.id === row.rewardId)) issues.push('등록된 보상 종류를 선택하세요.');
  for (const level of row.levels) {
    if (level.unlockTierId !== null && !project.milestones.some(m => m.id === level.unlockTierId)) issues.push(`Lv.${level.level}의 해금 티어를 찾을 수 없습니다.`);
    for (const item of level.requirements) {
      if (!project.items.some(entry => entry.id === item.itemId)) issues.push(`Lv.${level.level}의 요구 아이템을 찾을 수 없습니다 (${item.itemId}).`);
    }
  }
  return issues;
}

export function clearGoalFacilities(project: Project, ids: ReadonlySet<string>): Project {
  if (!project.subGoals.some(goal => goal.facilityId && ids.has(goal.facilityId))) return project;
  return { ...project, subGoals: project.subGoals.map(goal => goal.facilityId && ids.has(goal.facilityId) ? { ...goal, facilityId: null } : goal) };
}

export type GoalLevelDraft = Omit<SubGoalLevel, 'requirements' | 'rewardPercent'> & {
  requirements: { itemId: string; amount: string }[]; rewardPercent: string;
};

export function draftGoalLevel(level: SubGoalLevel): GoalLevelDraft {
  return { ...level, rewardPercent: String(level.rewardPercent),
    requirements: level.requirements.map(row => ({ ...row, amount: String(row.amount) })) };
}

export function readGoalLevel(level: GoalLevelDraft): SubGoalLevel {
  if (!level.rewardPercent.trim()) throw new Error(`Lv.${level.level}의 누적 보상을 입력하세요.`);
  return { ...level, name: level.name.trim(), rewardPercent: Number(level.rewardPercent),
    requirements: level.requirements.map(row => ({ ...row, amount: Number(row.amount) })) };
}
