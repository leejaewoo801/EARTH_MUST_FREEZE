import { effectDisplayValue, effectStoredValue, findEffect } from './research';
import type { ResearchEffect, ResearchLevel } from './schema';

// 입력 중인 소수점과 빈 칸을 그대로 유지하고 확인할 때만 저장 단위로 바꾼다.
export type LevelDraft = {
  level: number;
  unlockTierId: string | null;
  requirements: { itemId: string; amount: string }[];
  effects: { type: string; value: string }[];
};

export function draftLevel(row: ResearchLevel, definitions: ResearchEffect[]): LevelDraft {
  return {
    ...row, requirements: row.requirements.map(item => ({ ...item, amount: String(item.amount) })),
    effects: row.effects.map(({ type, value }) => ({ type, value: String(effectDisplayValue(findEffect(definitions, type).unit, value)) })),
  };
}

// 해금 조건과 비용은 새로 정하고 효과만 직전 단계의 최종값으로 채운다.
export function appendLevel(levels: LevelDraft[]): LevelDraft[] {
  const effects = levels.at(-1)!.effects.map(effect => ({ ...effect }));
  return [...levels, { level: levels.length, unlockTierId: null, requirements: [], effects }];
}

export function removeLastLevel(levels: LevelDraft[]) {
  return levels.length > 1 ? levels.slice(0, -1) : levels;
}

export function readLevel(row: LevelDraft, definitions: ResearchEffect[]): ResearchLevel {
  const requirements = row.requirements.map(({ itemId, amount }) => {
    const quantity = Number(amount);
    if (!Number.isSafeInteger(quantity) || quantity <= 0) throw new Error(`Lv.${row.level}의 요구 아이템 수량은 양의 정수로 입력하세요.`);
    return { itemId, amount: quantity };
  });
  const effects = row.effects.map(({ type, value }) => {
    const definition = findEffect(definitions, type);
    // Number('')가 실제로 입력한 0과 구분되지 않으므로 변환 전에 빈칸을 확인한다.
    if (!value.trim()) throw new Error(`Lv.${row.level}의 ${definition.label} 값을 입력하세요.`);
    return { type, value: effectStoredValue(definition.unit, value) };
  });
  return { ...row, requirements, effects };
}

export function draftEffectText(row: LevelDraft, definition: ResearchEffect) {
  const value = row.effects.find(effect => effect.type === definition.id)?.value;
  if (value === undefined) return '—';
  return value.trim() ? value + definition.unit : '값 입력';
}
