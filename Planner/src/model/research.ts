import type { Project, Research, ResearchEffect, ResearchLevel } from './schema';

export function baseLevel(): ResearchLevel {
  return { level: 0, unlockTierId: null, requirements: [], effects: [] };
}

// 구형 연구만 변환한다. 이미 레벨이 있으면 다시 불러와도 Lv.1이 추가되지 않는다.
export function migrateResearch(value: unknown) {
  if (!value || typeof value !== 'object' || 'levels' in value) return value;
  const row = value as Record<string, unknown>;
  const effects = row.effects ?? [];
  return { ...row, levels: [baseLevel(), {
    level: 1, unlockTierId: row.unlockMilestoneId ?? row.unlockTierId ?? null,
    requirements: row.requirements ?? row.requiredItems ?? [],
    effects: Array.isArray(effects) ? effects : Object.entries(effects).map(([type, value]) => ({ type, value })),
  }] };
}

export function usedEffects(research: Research, definitions: ResearchEffect[]) {
  const used = new Set(research.levels.flatMap(row => row.effects.map(effect => effect.type)));
  return definitions.filter(effect => used.has(effect.id));
}

export function effectSummary(research: Research, definitions: ResearchEffect[]) {
  return usedEffects(research, definitions).map(effect => effect.label).join(', ');
}

export function findEffect(definitions: ResearchEffect[], id: string) {
  const effect = definitions.find(entry => entry.id === id);
  if (!effect) throw new Error(`등록되지 않은 연구 효과입니다 (${id}).`);
  return effect;
}

// 백분율은 소수점을 옮겨 표시한다. 이전 레벨에 곱하지 않으며 1.15도 115로 표시한다.
function shiftDecimal(value: number, places: number) {
  const [digits, exponent = '0'] = String(value).split('e');
  return Number(`${digits}e${Number(exponent) + places}`);
}
export function effectDisplayValue(unit: string, value: number) {
  return unit === '%' ? shiftDecimal(value, 2) : value;
}
export function effectStoredValue(unit: string, display: string | number) {
  const value = Number(display);
  return unit === '%' ? shiftDecimal(value, -2) : value;
}

export function effectValueError({ label, unit }: ResearchEffect, value: number, level: number) {
  if (unit === '개/min' && (!Number.isSafeInteger(value) || value <= 0)) return `${label}은 양의 정수로 입력하세요.`;
  // 연구 전에는 아직 해금되지 않은 단계 등의 기본값이 0일 수 있다.
  if (level === 0 && unit !== '%' && unit !== '개/min') {
    if (!Number.isFinite(value) || value < 0) return `${label} 항목에 0 이상의 값을 입력하세요.`;
    return;
  }
  if (!Number.isFinite(effectDisplayValue(unit, value)) || value <= 0) {
    return `${label} 항목에 0보다 큰 ${unit === '%' ? '백분율을' : '값을'} 입력하세요.`;
  }
}

// 레벨 번호가 곧 배열 위치이며, 바로 앞 레벨까지 완료해야 다음 단계가 열린다.
export function canStartLevel(research: Research, level: number, completedLevel: number, unlocked: ReadonlySet<string>) {
  const row = research.levels[level];
  return !!row && level > 0 && completedLevel === level - 1 && (!row.unlockTierId || unlocked.has(row.unlockTierId));
}

export function researchStructureError(research: Research, definitions: ResearchEffect[]) {
  if (!research.levels.length || research.levels[0]?.level !== 0) return '기본 단계인 Lv.0이 필요합니다.';
  if (new Set(research.targetBuildingIds).size !== research.targetBuildingIds.length) return '적용 대상 건물은 한 번만 지정하세요.';
  for (const [index, row] of research.levels.entries()) {
    if (row.level !== index) return `Lv.${index}부터 연구 레벨 번호가 연속적이지 않습니다.`;
    if (!index && (row.unlockTierId !== null || row.requirements.length)) return 'Lv.0에는 해금 조건이나 요구 아이템을 지정할 수 없습니다.';
    if (new Set(row.requirements.map(item => item.itemId)).size !== row.requirements.length) return `Lv.${index}에 같은 아이템은 한 번만 지정하세요.`;
    const types = new Set<string>();
    for (const { type, value } of row.effects) {
      const definition = definitions.find(entry => entry.id === type);
      if (!definition) return `Lv.${index}에 등록되지 않은 연구 효과가 있습니다 (${type}).`;
      if (types.has(type)) return `Lv.${index}의 ${definition.label} 효과는 한 번만 지정하세요.`;
      types.add(type);
      const error = effectValueError(definition, value, row.level);
      if (error) return `Lv.${index}의 ${error}`;
    }
  }
}

// 이전 버전에서 허용했던 소수 수량이나 끊어진 참조는 파일을 열어 직접 수정할 수 있게 보고한다.
export function researchIssues(row: Research, ids: Record<'item' | 'milestone' | 'building', ReadonlySet<string>>, definitions: ResearchEffect[]) {
  const issues: string[] = [];
  const structure = researchStructureError(row, definitions);
  if (structure) issues.push(structure);
  if (row.researchBuildingId !== null && !ids.building.has(row.researchBuildingId)) issues.push(`담당 연구 건물을 찾을 수 없습니다 (${row.researchBuildingId}).`);
  for (const id of row.targetBuildingIds) if (!ids.building.has(id)) issues.push(`적용 대상 건물을 찾을 수 없습니다 (${id}).`);
  for (const { level, unlockTierId, requirements } of row.levels) {
    if (unlockTierId !== null && !ids.milestone.has(unlockTierId)) issues.push(`Lv.${level}의 해금 마일스톤을 찾을 수 없습니다 (${unlockTierId}).`);
    for (const { itemId, amount } of requirements) {
      if (!ids.item.has(itemId)) issues.push(`Lv.${level}의 요구 아이템을 찾을 수 없습니다 (${itemId}).`);
      if (!Number.isSafeInteger(amount) || amount <= 0) issues.push(`Lv.${level}의 요구 아이템 수량은 양의 정수로 입력하세요 (${itemId}).`);
    }
  }
  return issues;
}

export function validateResearch(project: Project, row: Research) {
  const error = researchIssues(row, {
    building: new Set(project.buildings.map(entry => entry.id)), milestone: new Set(project.milestones.map(entry => entry.id)),
    item: new Set(project.items.map(entry => entry.id)),
  }, project.catalog.researchEffects)[0];
  if (error) throw new Error(error);
}
