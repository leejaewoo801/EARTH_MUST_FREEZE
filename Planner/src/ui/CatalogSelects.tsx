import { defaultRecipeOptions } from '../model/catalog';
import { byName } from '../model/entityOptions';
import { tierCode, unlockTierOptions } from '../model/milestones';
import type { CategoryType, Item, Milestone, Project } from '../model/schema';

export function CategorySelect({ options, value, change, type }: {
  options: string[]; value: string; change: (value: string) => void; type: CategoryType;
}) {
  return <select aria-label="분류" value={value} onChange={event => change(event.target.value)}>
    {type === 'item' && <option value="">미분류</option>}
    {options.map(category => <option key={category} value={category}>{category}</option>)}
  </select>;
}

export function UnlockSelect({ project, value, change, label = '해금 티어', options = unlockTierOptions(project.milestones), creating }: {
  project: Project; value: string | null; change: (value: string) => void; label?: string; options?: Milestone[]; creating?: boolean;
}) {
  const current = project.milestones.find(row => row.id === value);
  const emptyHint = '선택 목록 → 해금 티어에서 소규모 마일스톤을 추가하세요.';
  // 이전에 지정된 상위 티어는 현재 값으로만 표시하고 펼친 목록에서는 제외한다.
  const currentLabel = current ? `${tierCode(current)} · ${current.name}` : value ? `누락된 참조 · ${value}`
    : creating ? (options.length ? '하위 티어 선택' : '등록된 하위 티어 없음') : `${project.catalog.initialTierName} · T0`;
  return <select aria-label={label} value={value ?? ''} disabled={!options.length}
    title={!options.length ? emptyHint : undefined} onChange={event => change(event.target.value)}>
    {!current?.subTier && <option value={value ?? ''} disabled hidden>{currentLabel}</option>}
    {options.map(row =>
      <option key={row.id} value={row.id}>{tierCode(row)} · {row.name}</option>)}
  </select>;
}

export function DefaultRecipeSelect({ project, item, change }: { project: Project; item: Item; change: (value: string | null) => void }) {
  const options = byName(defaultRecipeOptions(project, item.id));
  return <select aria-label="기본 제작법" value={item.defaultRecipeId ?? ''} onChange={event => change(event.target.value || null)}>
    <option value="">자동 선택</option>
    {item.defaultRecipeId && !options.some(row => row.id === item.defaultRecipeId) &&
      <option value={item.defaultRecipeId} disabled>이용할 수 없는 제작법</option>}
    {options.map(row => <option key={row.id} value={row.id}>{row.name}</option>)}
  </select>;
}

