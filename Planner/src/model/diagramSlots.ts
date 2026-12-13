import type { Building } from './schema';

export const SLOT_PAGE_SIZE = 8;

export function slotPageCount(building: Building) {
  return Math.max(1, Math.ceil(Math.max(building.inputSlots, building.outputSlots) / SLOT_PAGE_SIZE));
}

export function visibleSlots(count: number, connected: Iterable<number>, page: number): number[] {
  const start = Math.min(page, Math.max(0, Math.ceil(count / SLOT_PAGE_SIZE) - 1)) * SLOT_PAGE_SIZE;
  // 슬롯 수와 관계없이 현재 페이지와 연결된 슬롯만 만들고 실제 슬롯 번호를 유지한다.
  const slots = new Set(connected);
  const length = Math.min(SLOT_PAGE_SIZE, count - start);
  for (let i = 0; i < length; i++) slots.add(start + i);
  return [...slots].sort((a, b) => a - b);
}
