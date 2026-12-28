import { collectionKeys, entities, makeEntity, newId, normalizeProject, saveEntity } from './editor';
import { compareNames } from './entityOptions';
import { nextSubTier } from './milestones';
import { effectDisplayValue, effectStoredValue, effectValueError } from './research';
import { clearGoalFacilities, facilityCategory } from './subGoals';
import { categoryKeys, defaultCategory } from './schema';
import type { BuildingRule, CategoryType, Project, Quantity } from './schema';

function categoryNames(project: Project, type: CategoryType) {
  return new Set([...project.catalog[categoryKeys[type]], ...entities(project, type).map(row => row.category)].filter(Boolean));
}

export function categoryOptions(project: Project, type: CategoryType = 'item'): string[] {
  const names = categoryNames(project, type);
  const first = defaultCategory(project, type);
  names.delete(first);
  const sorted = [...names].sort(compareNames);
  return first ? [first, ...sorted] : sorted;
}

function categoryName(name: string, taken: Set<string>) {
  const label = name.trim();
  if (!label) throw new Error('분류 이름을 입력하세요.');
  if (taken.has(label)) throw new Error('이미 등록된 분류입니다.');
  return label;
}

export function addCategory(project: Project, name: string, type: CategoryType = 'item'): Project {
  const label = categoryName(name, categoryNames(project, type));
  const key = categoryKeys[type];
  return { ...project, catalog: { ...project.catalog, [key]: [...project.catalog[key], label] } };
}

export function renameCategory(project: Project, previous: string, name: string, type: CategoryType = 'item'): Project {
  const names = categoryNames(project, type);
  if (!names.has(previous)) throw new Error('수정할 분류를 찾을 수 없습니다.');
  if (name.trim() === previous) return project;
  const next = categoryName(name, names);
  const categories = project.catalog[categoryKeys[type]];
  // 이전 프로젝트나 CSV에서 행에만 기록된 분류도 이름을 바꾸면 선택 목록에 등록한다.
  const renamed = categories.includes(previous)
    ? categories.map(label => label === previous ? next : label) : [...categories, next];
  return replaceCategory(project, type, previous, next, renamed);
}

export function removeCategory(project: Project, label: string, type: CategoryType = 'item'): Project {
  const fallback = defaultCategory(project, type);
  if (label === fallback) throw new Error('기본 분류는 삭제할 수 없습니다.');
  const remaining = project.catalog[categoryKeys[type]].filter(category => category !== label);
  return replaceCategory(project, type, label, fallback, remaining);
}

function replaceCategory(project: Project, type: CategoryType, previous: string, next: string, categories: string[]): Project {
  const catalog = { ...project.catalog, [categoryKeys[type]]: categories };
  if (type === 'building') {
    if (previous === facilityCategory) {
      project = clearGoalFacilities(project, new Set(project.buildings.filter(row => row.category === previous).map(row => row.id)));
    }
    // 이름 변경 시 설정을 옮기고 삭제 시에는 기본 분류의 설정을 유지한다.
    catalog.buildingCategoryRules = next === defaultCategory(project, type)
      ? catalog.buildingCategoryRules.filter(rule => rule.category !== previous)
      : catalog.buildingCategoryRules.map(rule => rule.category === previous ? { ...rule, category: next } : rule);
  }
  return {
    ...project, catalog,
    [collectionKeys[type]]: entities(project, type).map(row => row.category === previous ? { ...row, category: next } : row),
  };
}

export function buildingRule(project: Project, category: string): BuildingRule {
  return project.catalog.buildingCategoryRules.find(rule => rule.category === category) ??
    { category, limitNewConstruction: false, penalizeExistingFacilities: false };
}

export function setBuildingRule(project: Project, category: string, key: Exclude<keyof BuildingRule, 'category'>, checked: boolean): Project {
  if (!categoryNames(project, 'building').has(category)) throw new Error('건물 분류를 찾을 수 없습니다.');
  const current = buildingRule(project, category);
  if (current[key] === checked) return project;
  const catalog = project.catalog;
  const buildingCategories = catalog.buildingCategories.includes(category) ? catalog.buildingCategories : [...catalog.buildingCategories, category];
  const rules = catalog.buildingCategoryRules.filter(rule => rule.category !== category);
  return { ...project, catalog: { ...catalog, buildingCategories, buildingCategoryRules: [...rules, { ...current, [key]: checked }] } };
}

export function saveResearchEffect(project: Project, name: string, unitText: string, id?: string): Project {
  const definitions = project.catalog.researchEffects;
  const previous = definitions.find(effect => effect.id === id);
  if (id && !previous) throw new Error('수정할 연구 효과를 찾을 수 없습니다.');
  const label = name.trim();
  const unit = unitText.trim();
  if (!label) throw new Error('연구 효과 이름을 입력하세요.');
  if (definitions.some(effect => effect.id !== id && effect.label === label)) throw new Error('이미 등록된 연구 효과 이름입니다.');
  if (previous && previous.label === label && previous.unit === unit) return project;
  const next = { id: id ?? newId(), label, unit };
  const researchEffects = previous ? definitions.map(effect => effect === previous ? next : effect) : [...definitions, next];
  let research = project.research;
  if (previous && previous.unit !== unit) {
    // 단위를 바꿔도 화면의 숫자는 유지한다. 변환이 불가능하면 변경 전체를 취소한다.
    research = research.map(row => ({ ...row, levels: row.levels.map(level => ({
      ...level, effects: level.effects.map(effect => {
        if (effect.type !== id) return effect;
        const display = effectDisplayValue(previous.unit, effect.value);
        const value = effectStoredValue(unit, display);
        const error = effectValueError(next, value, level.level);
        if (error) throw new Error(`“${row.name}” Lv.${level.level}의 ${error}`);
        return { ...effect, value };
      }),
    })) }));
  }
  return { ...project, research, catalog: { ...project.catalog, researchEffects } };
}

export function removeResearchEffect(project: Project, id: string): Project {
  const researchEffects = project.catalog.researchEffects.filter(effect => effect.id !== id);
  if (researchEffects.length === project.catalog.researchEffects.length) return project;
  const research = project.research.map(row => ({ ...row, levels: row.levels.map(level => ({
    ...level, effects: level.effects.filter(effect => effect.type !== id),
  })) }));
  return { ...project, research, catalog: { ...project.catalog, researchEffects } };
}

export function defaultRecipeOptions(project: Project, itemId?: string) {
  const excluded = new Set(project.catalog.excludedDefaultRecipeIds);
  return project.recipes.filter(recipe => !excluded.has(recipe.id) &&
    (itemId ? recipe.outputs.some(row => row.itemId === itemId) : recipe.outputs.length > 0));
}

export function setDefaultRecipeOption(project: Project, id: string, enabled: boolean): Project {
  if (!project.recipes.some(recipe => recipe.id === id)) return project;
  const ids = project.catalog.excludedDefaultRecipeIds.filter(value => value !== id);
  return normalizeProject({
    ...project, catalog: { ...project.catalog, excludedDefaultRecipeIds: enabled ? ids : [...ids, id] },
  });
}

function tierValues(name: string, requirements: Quantity[]) {
  if (!name.trim()) throw new Error('해금 티어 이름을 입력하세요.');
  return { name: name.trim(), requirements };
}

export function addUnlockTier(project: Project, name: string, tier: number, requirements: Quantity[] = []): Project {
  if (!Number.isSafeInteger(tier) || tier < 1) throw new Error('티어 번호는 1 이상의 정수로 입력하세요.');
  return saveEntity(project, 'milestone', {
    id: newId(), description: '', tier, prerequisites: [], ...tierValues(name, requirements),
  });
}

export function addSubTier(project: Project, parentId: string | null, name: string, requirements: Quantity[]) {
  const parent = project.milestones.find(row => row.id === parentId);
  if (parentId !== null && (!parent || parent.subTier)) throw new Error('상위 해금 티어를 선택하세요.');
  const tier = parent?.tier ?? 0;
  return saveEntity(project, 'milestone', {
    id: newId(), description: '', tier, subTier: nextSubTier(project.milestones, tier),
    ...(parentId && { parentId }), prerequisites: parentId ? [parentId] : [], ...tierValues(name, requirements),
  });
}

export function editUnlockTier(project: Project, id: string | null, name: string, requirements: Quantity[]): Project {
  const values = tierValues(name, requirements);
  // T0은 마일스톤 참조가 없는 상태이므로 프로젝트별 표시 이름만 저장한다.
  if (id === null) {
    if (requirements.length) throw new Error('T0은 시작할 때 자동으로 해금됩니다.');
    if (project.catalog.initialTierName === values.name) return project;
    return { ...project, catalog: { ...project.catalog, initialTierName: values.name } };
  }
  const current = project.milestones.find(row => row.id === id);
  if (!current) throw new Error('수정할 해금 티어를 찾을 수 없습니다.');
  if (current.name === values.name && current.requirements.length === requirements.length &&
    current.requirements.every(({ itemId, amount }, i) => itemId === requirements[i]?.itemId && amount === requirements[i]?.amount)) return project;
  return saveEntity(project, 'milestone', { ...current, ...values });
}

export function addDefaultRecipeOption(project: Project, name: string, itemId: string, category = defaultCategory(project, 'recipe')): Project {
  if (!project.items.some(item => item.id === itemId)) throw new Error('결과 아이템을 선택하세요.');
  return saveEntity(project, 'recipe', {
    ...makeEntity(project, 'recipe', name), category, outputs: [{ itemId, amount: 1 }],
  });
}
