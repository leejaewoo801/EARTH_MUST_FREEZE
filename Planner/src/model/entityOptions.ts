import { z } from 'zod';
import { codeTemplateSchema, defaultCodeTemplates } from './preferences';
import type { Building, Quantity, Recipe } from './schema';

export const compareNames = new Intl.Collator('ko', { numeric: true }).compare;
export const slotCountSchema = z.int().nonnegative();
export const invalidSlotCount = '슬롯 수는 0 이상의 정수로 입력하세요.';
export const buildingSizeSchema = z.int().positive();
export const invalidBuildingSize = '건물 크기 X와 Z는 각각 1 이상의 정수로 입력하세요.';

export function readBuildingSize(value: string) {
  const text = value.trim();
  return /^\d+$/.test(text) ? buildingSizeSchema.safeParse(Number(text)).data : undefined;
}

export function parseBuildingSize(value: string) {
  const size = readBuildingSize(value);
  if (size === undefined) throw new Error(invalidBuildingSize);
  return size;
}

// 점유 칸 수는 두 축에서 계산하고 파일에는 중복 저장하지 않는다.
export function buildingArea(sizeX: number, sizeZ: number) {
  return BigInt(sizeX) * BigInt(sizeZ);
}

export function byName<T extends { name: string; id: string }>(rows: readonly T[]): T[] {
  return [...rows].sort((a, b) => compareNames(a.name, b.name) || compareNames(a.id, b.id));
}

export function recipesUsingItem(recipes: readonly Recipe[], itemId: string) {
  return byName(recipes.flatMap(({ id, name, inputs }) => {
    const amount = inputs.reduce((sum, input) => input.itemId === itemId ? sum + input.amount : sum, 0);
    return amount > 0 ? [{ id, name, amount }] : [];
  }));
}

export function buildingsUsingItem(buildings: readonly Building[], itemId: string) {
  return byName(buildings.flatMap(({ id, name, requirements }) => {
    const material = requirements.find(row => row.itemId === itemId);
    return material ? [{ id, name, amount: material.amount }] : [];
  }));
}

export function nextCode(type: keyof typeof defaultCodeTemplates, taken: Set<string>, template = defaultCodeTemplates[type]): string {
  const format = codeTemplateSchema.safeParse(template).data ?? defaultCodeTemplates[type];
  let number = 1;
  const formatCode = (n: number) => format.replace('{n}', String(n).padStart(type === 'mainGoal' || type === 'subGoal' ? 4 : 1, '0'));
  let code = formatCode(number);
  while (taken.has(code)) code = formatCode(++number);
  taken.add(code);
  return code;
}

export function offsetCodeNumber(code: string, delta: -1 | 1, template: string): string {
  const [prefix = '', suffix = ''] = template.split('{n}');
  let start = prefix.length;
  let digits = code.startsWith(prefix) && code.endsWith(suffix) ? code.slice(start, code.length - suffix.length) : '';
  let minus = '-';
  if (!/^-?\d+$/.test(digits)) {
    // 사용자 지정 아이디는 마지막 숫자 묶음을 일련번호로 사용한다.
    const last = /(?:^-|(?<=-)-|−)?\d+(?=\D*$)/.exec(code);
    if (!last) throw new Error(`이동할 숫자가 없는 아이디입니다 (${code}).`);
    start = last.index;
    digits = last[0];
    // 기존 하이픈 구분자와 구별이 필요한 위치에는 수학용 마이너스 기호를 쓴다.
    if (start > 0 && code[start - 1] !== '-') minus = '−';
  }
  const shifted = BigInt(digits.replace('−', '-')) + BigInt(delta);
  const magnitude = digits.replace(/^[-−]/, '');
  const value = String(shifted < 0n ? -shifted : shifted).padStart(magnitude.startsWith('0') ? magnitude.length : 0, '0');
  return `${code.slice(0, start)}${shifted < 0n ? minus : ''}${value}${code.slice(start + digits.length)}`;
}

export function parseSlots(value: string) {
  const text = value.trim();
  const result = slotCountSchema.safeParse(/^\d+$/.test(text) ? Number(text) : undefined);
  if (!result.success) throw new Error(invalidSlotCount);
  return result.data;
}

export const quantityKinds = (rows: readonly Quantity[]) => new Set(rows.map(row => row.itemId)).size;

export function slotViolations(recipe: Recipe, building?: Building) {
  if (!building) return [];
  const slots = [
    { field: 'inputSlots', rows: recipe.inputs, items: '입력 재료', label: '입력 슬롯' },
    { field: 'outputSlots', rows: recipe.outputs, items: '출력 결과물', label: '출력 슬롯' },
  ] as const;
  return slots.flatMap(({ field, rows, items, label }) => {
    const count = quantityKinds(rows);
    const excess = count - building[field];
    return excess > 0 ? [{ field, excess, message: `“${recipe.name}”의 ${items} ${count}종이 “${building.name}”의 ${label} ${building[field]}개를 초과합니다.` }] : [];
  });
}

export function slotViolation(recipe: Recipe, building?: Building): string | undefined {
  return slotViolations(recipe, building)[0]?.message;
}
