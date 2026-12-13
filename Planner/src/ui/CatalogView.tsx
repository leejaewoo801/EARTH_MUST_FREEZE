import { useState } from 'react';
import { Check, Flag, GitFork, Pencil, Plus, Tags, Trash2, X } from 'lucide-react';
import { addCategory, addDefaultRecipeOption, buildingRule, categoryOptions, defaultRecipeOptions, removeCategory, renameCategory, setBuildingRule, setDefaultRecipeOption } from '../model/catalog';
import { entities } from '../model/editor';
import { byName } from '../model/entityOptions';
import { categoryTypes, defaultCategory, labels } from '../model/schema';
import type { CategoryType, Milestone, Project } from '../model/schema';
import { confirmAction } from '../platform';
import { CategorySelect } from './CatalogSelects';
import { entityIcon, errorText, Field, IconButton, safeName, useEditor } from './common';
import type { Report } from './common';
import { TierCatalog } from './TierCatalog';
import { ResearchEffectCatalog } from './ResearchEffectCatalog';

const tabs = { categories: ['분류', Tags], tiers: ['해금 티어', Flag], recipes: ['기본 제작법', GitFork], effects: ['연구 효과', entityIcon.research] } as const;
const ruleFields = [
  ['limitNewConstruction', '신규 건설 위험도 제한'],
  ['penalizeExistingFacilities', '기존 시설 작동 페널티'],
] as const;
type Tab = keyof typeof tabs;

export function CatalogView({ project, report, onCategoryRenamed, selectedTier, selectTier }: {
  project: Project; report: Report; onCategoryRenamed: (type: CategoryType, previous: string, next: string) => void;
  selectedTier?: Milestone; selectTier: (id: string) => void;
}) {
  const update = useEditor(state => state.update);
  const [tab, setTab] = useState<Tab>(selectedTier ? 'tiers' : 'categories');
  const [categoryType, setCategoryType] = useState<CategoryType>('item');
  const [category, setCategory] = useState('');
  const [editing, setEditing] = useState<{ label: string; name: string } | null>(null);
  const [recipeName, setRecipeName] = useState('');
  const [recipeCategory, setRecipeCategory] = useState('');
  const [outputId, setOutputId] = useState('');
  const [recipeToRestore, setRecipeToRestore] = useState('');
  const excluded = new Set(project.catalog.excludedDefaultRecipeIds);
  const available = project.recipes.filter(recipe => excluded.has(recipe.id) && recipe.outputs.length > 0);
  const listedRecipes = defaultRecipeOptions(project);
  const categoryOwner = labels[categoryType];
  const fallback = defaultCategory(project, categoryType);
  const recipeCategories = tab === 'recipes' ? categoryOptions(project, 'recipe') : [];
  const activeRecipeCategory = recipeCategories.includes(recipeCategory) ? recipeCategory : defaultCategory(project, 'recipe');
  const counts = new Map<string, number>();
  if (tab === 'categories') {
    for (const { category } of entities(project, categoryType)) counts.set(category, (counts.get(category) ?? 0) + 1);
  }

  const apply = (change: (project: Project) => Project, done: () => void) => {
    try { update(change); done(); }
    catch (error) { report(errorText(error), true); }
  };
  const saveCategory = () => {
    if (!editing) return;
    const next = editing.name.trim();
    apply(current => renameCategory(current, editing.label, next, categoryType), () => {
      onCategoryRenamed(categoryType, editing.label, next);
      if (categoryType === 'recipe' && recipeCategory === editing.label) setRecipeCategory(next);
      setEditing(null);
    });
  };
  const remove = async (change: (project: Project) => Project, question?: string) => {
    try { if (!question || await confirmAction(question)) update(change); }
    catch (error) { report(errorText(error), true); }
  };

  return <section className="catalog-view">
    <div className="workspace-heading"><div><h1>선택 목록</h1><span>시트와 속성 패널에 표시되는 옵션을 관리합니다.</span></div></div>
    <div className="content-tabs">{(Object.keys(tabs) as Tab[]).map(key => {
      const [label, Icon] = tabs[key];
      return <button className={tab === key ? 'active' : ''} key={key} onClick={() => { setEditing(null); setTab(key); }}><Icon size={15} />{label}</button>;
    })}</div>
    <div className="analysis-scroll">
      {tab === 'categories' && <section className="analysis-card">
        <div className="category-types" role="group" aria-label="분류 대상">
          {categoryTypes.filter(type => type !== 'research').map(type => {
            const Icon = entityIcon[type];
            return <button key={type} type="button" aria-pressed={categoryType === type}
              onClick={() => {
                if (type === categoryType) return;
                setEditing(null);
                setCategory('');
                setCategoryType(type);
              }}><Icon size={15} />{labels[type]} 분류</button>;
          })}
        </div>
        <form className="analysis-form" onSubmit={event => {
          event.preventDefault();
          apply(current => addCategory(current, category, categoryType), () => setCategory(''));
        }}>
          <Field label="새 분류 이름"><input aria-label="새 분류 이름" value={category} onChange={event => setCategory(event.target.value)} /></Field>
          <button className="primary" type="submit" disabled={!category.trim()}><Plus size={15} /> 분류 추가</button>
        </form>
        <div className="catalog-table-scroll"><table className="results-table category-table" aria-label={`${categoryOwner} 분류`}>
          <thead><tr><th>이름</th><th>{categoryOwner} 수</th>
            {categoryType === 'building' && ruleFields.map(([key, title]) => <th key={key} className="rule-column">{title}</th>)}
            <th>편집</th></tr></thead>
          <tbody>{categoryOptions(project, categoryType).map(label => {
            const count = counts.get(label) ?? 0;
            const draft = editing?.label === label ? editing : null;
            const rule = categoryType === 'building' ? buildingRule(project, label) : null;
            return <tr key={label}>
              <td>{draft ? <input autoFocus aria-label="분류 이름 수정" value={draft.name}
                onFocus={event => event.currentTarget.select()}
                onChange={event => setEditing({ label, name: event.target.value })}
                onKeyDown={event => {
                  if (event.nativeEvent.isComposing || event.keyCode === 229) return;
                  if (event.key === 'Enter') { event.preventDefault(); saveCategory(); }
                  if (event.key === 'Escape') { event.stopPropagation(); setEditing(null); }
                }} /> : <>{label}{label === fallback && <span className="label-tag">기본값</span>}</>}</td>
              <td className="metric">{count}</td>
              {rule && ruleFields.map(([key, title]) => <td key={key} className="rule-column">
                <input type="checkbox" aria-label={`${label} ${title}`} checked={rule[key]} onChange={event => {
                  const checked = event.target.checked;
                  update(current => setBuildingRule(current, label, key, checked));
                }} />
              </td>)}
              <td>{draft ? <>
                <IconButton label="분류 이름 저장" onClick={saveCategory}><Check size={16} /></IconButton>
                <IconButton label="분류 이름 변경 취소" onClick={() => setEditing(null)}><X size={16} /></IconButton>
              </> : <>
                <IconButton label={`${label} 분류 이름 변경`} onClick={() => setEditing({ label, name: label })}><Pencil size={15} /></IconButton>
                {label !== fallback && <IconButton label={`${label} 분류 삭제`}
                  onClick={() => void remove(current => removeCategory(current, label, categoryType),
                    count ? `“${label}” 분류를 삭제할까요? 연결된 ${categoryOwner} ${count}개의 분류가 “${fallback || '미분류'}”(으)로 변경됩니다.` : undefined)}>
                  <Trash2 size={15} /></IconButton>}
              </>}</td>
            </tr>;
          })}</tbody></table></div>
      </section>}
      {tab === 'effects' && <ResearchEffectCatalog project={project} report={report} />}
      {tab === 'tiers' && <TierCatalog project={project} remove={remove} selectedTier={selectedTier} selectTier={selectTier} />}
      {tab === 'recipes' && <section className="analysis-card"><h2>기본 제작법 선택 목록</h2>
        <p className="muted">제작법은 결과로 나오는 아이템의 기본 제작법 목록에 표시됩니다.</p>
        <form className="analysis-form" onSubmit={event => {
          event.preventDefault();
          apply(current => addDefaultRecipeOption(current, safeName(recipeName), outputId, activeRecipeCategory),
            () => { setRecipeName(''); setOutputId(''); setRecipeCategory(''); });
        }}>
          <Field label="새 제작법 이름"><input aria-label="새 기본 제작법 이름" value={recipeName} onChange={event => setRecipeName(event.target.value)} /></Field>
          <Field label="분류"><CategorySelect type="recipe" options={recipeCategories} value={activeRecipeCategory} change={setRecipeCategory} /></Field>
          <Field label="결과 아이템"><select aria-label="기본 제작법 결과 아이템" value={outputId} onChange={event => setOutputId(event.target.value)}>
            <option value="">아이템 선택</option>{byName(project.items).map(item => <option key={item.id} value={item.id}>{item.name}</option>)}
          </select></Field>
          <button className="primary" type="submit" disabled={!recipeName.trim() || !outputId}><Plus size={15} /> 제작법 추가</button>
        </form>
        {available.length > 0 && <form className="analysis-form" onSubmit={event => {
          event.preventDefault();
          apply(current => setDefaultRecipeOption(current, recipeToRestore, true), () => setRecipeToRestore(''));
        }}>
          <Field label="기존 제작법 다시 추가"><select aria-label="다시 추가할 제작법" value={recipeToRestore} onChange={event => setRecipeToRestore(event.target.value)}>
            <option value="">제작법 선택</option>{byName(available).map(recipe => <option key={recipe.id} value={recipe.id}>{recipe.name}</option>)}
          </select></Field>
          <button className="secondary" type="submit" disabled={!recipeToRestore}>목록에 다시 추가</button>
        </form>}
        <table className="results-table"><thead><tr><th>제작법</th><th>분류</th><th>결과 아이템</th><th>편집</th></tr></thead>
          <tbody>{listedRecipes.map(recipe => <tr key={recipe.id}>
            <td>{recipe.name}</td><td>{recipe.category}</td><td>{recipe.outputs.map(output => project.items.find(item => item.id === output.itemId)?.name ?? output.itemId).join(', ')}</td>
            <td><IconButton label={`${recipe.name} 기본 제작법 목록에서 삭제`} onClick={() => void remove(current => setDefaultRecipeOption(current, recipe.id, false))}>
              <Trash2 size={15} /></IconButton></td>
          </tr>)}</tbody></table>
      </section>}
    </div>
  </section>;
}
