import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { ReactFlowProvider } from '@xyflow/react';
import { getCurrentWindow } from '@tauri-apps/api/window';
import { Activity, AlertTriangle, ArrowDownToLine, ArrowUpFromLine, BookOpen, ChartNoAxesCombined, Check, ChevronDown, CircleAlert, FilePlus2, FolderOpen, GitFork, Grid2X2, HardDrive, History, ListFilter, PanelLeft, PanelRight, Plus, Redo2, Save, Search, Settings, Snowflake, Undo2, X } from 'lucide-react';
import { entities, normalizeProject, saveEntity } from '../model/editor';
import { categoryOptions } from '../model/catalog';
import { compareNames } from '../model/entityOptions';
import { themeAreas, themeSurface } from '../model/preferences';
import type { AppPreferences, Theme } from '../model/preferences';
import { getTier, tierDisplay, tierFilterOptions, tierModes } from '../model/filters';
import type { TierMode } from '../model/filters';
import { csvTables, exportCsv, importCsv, referenceIssues } from '../model/interchange';
import type { SheetKey } from '../model/interchange';
import { deserialize, emptyProject, labels, serialize } from '../model/schema';
import type { CategoryType, Entities, Project, Ref, SheetType } from '../model/schema';
import { sample } from '../model/sample';
import type { DiagramClipboard } from '../model/diagramClipboard';
import type { ItemClipboard } from '../model/itemClipboard';
import { basename, confirmAction, native, pickFiles, readPath, readPreferences, readRecovery, recentProjects, recordProject, writeFile, writePreferences, writeRecovery } from '../platform';
import type { LocalFile } from '../platform';
import { Diagram } from './Diagram';
import type { DiagramRequest } from './Diagram';
import { Inspector } from './Inspector';
import { Sheet } from './Sheet';
import { MainGoalDialog } from './MainGoalDialog';
import { SubGoalDialog } from './SubGoalDialog';
import { updateRewards } from '../model/subGoals';
import { ResearchDialog } from './ResearchDialog';
import { CatalogView } from './CatalogView';
import { InventoryEntityList, InventoryList } from './InventoryList';
import { PreferencesDialog } from './PreferencesDialog';
import { editable, entityIcon, errorText, IconButton, safeName, TextEdit, useEditor } from './common';
import { AnalysisView, useValidation } from './AnalysisView';

type View = 'diagram' | 'sheet' | 'catalog' | 'analysis';
const tabs = { diagram: ['다이어그램', GitFork], sheet: ['시트', Grid2X2], catalog: ['선택 목록', ListFilter], analysis: ['분석', ChartNoAxesCombined] } as const;
const viewLabels = { diagram: tabs.diagram[0], sheet: tabs.sheet[0], catalog: tabs.catalog[0], analysis: tabs.analysis[0] };
type SortItems = 'id' | 'name' | 'tier' | 'kind';
const inventoryTypes = ['item', 'recipe', 'building'] as const;
type InventoryType = typeof inventoryTypes[number];
const csvNames: Record<SheetKey, string> = { items: '아이템', recipes: '제작법', buildings: '건물', milestones: '마일스톤', research: '연구', mainGoals: '메인 목표', subGoals: '서브 목표' };

export function App() {
  const project = useEditor(state => state.project);
  const dirty = useEditor(state => state.project !== state.saved);
  const canUndo = useEditor(state => state.past.length > 0);
  const canRedo = useEditor(state => state.future.length > 0);
  const update = useEditor(state => state.update);
  const [preferences, setPreferences] = useState(readPreferences);
  const snapNodes = preferences.snapNodes ?? project.settings.snap;
  const [startupView] = useState(preferences.initialView);
  const [view, setView] = useState<View>(startupView);
  const [settingsOpen, setSettingsOpen] = useState(false);
  const [previewTheme, setPreviewTheme] = useState<Theme>();
  const theme = previewTheme ?? preferences.theme;
  const themeStyle = useMemo(() => Object.fromEntries(themeAreas.map(([area]) =>
    [`--theme-${area}`, themeSurface(theme[area])])), [theme]);
  const closeSettings = () => { setPreviewTheme(undefined); setSettingsOpen(false); };
  const [creating, setCreating] = useState(false);
  const [levelRef, editLevels] = useState<Ref>();
  const editingResearch = levelRef?.type === 'research' && project.research.find(row => row.id === levelRef.id);
  const editingChapter = levelRef?.type === 'mainGoal' && project.mainGoals.find(row => row.id === levelRef.id);
  const editingGoal = levelRef?.type === 'subGoal' && project.subGoals.find(row => row.id === levelRef.id);
  const [sheet, setSheet] = useState<SheetType>('item');
  const [selected, setSelected] = useState<{ ref: Ref | null; nodeId: string | null }>({ ref: { type: 'item', id: 'iron' }, nodeId: null });
  const selectedNode = view === 'diagram' && selected.nodeId ? project.nodes.find(node => node.id === selected.nodeId) : undefined;
  const selection = selectedNode && (selectedNode.referencedEntityId !== selected.ref?.id || selectedNode.entityType !== selected.ref?.type)
    ? { type: selectedNode.entityType, id: selectedNode.referencedEntityId } : selected.ref;
  const select = useCallback((ref: Ref | null, nodeId: string | null = null) => setSelected({ ref, nodeId }), []);
  const [diagramRequest, setDiagramRequest] = useState<DiagramRequest | null>(null);
  const [session, setSession] = useState(0);
  const [path, setPath] = useState<string | null>(null);
  const [query, setQuery] = useState('');
  const [categoryFilters, setCategoryFilters] = useState<Partial<Record<CategoryType, string>>>({});
  const [inventoryType, setInventoryType] = useState<InventoryType>('item');
  const [sorts, setSorts] = useState<Record<InventoryType, SortItems>>({ item: 'id', building: 'id', recipe: 'id' });
  const [mode, setMode] = useState<TierMode>('all');
  const [tierFilter, setTier] = useState(0);
  const [leftWidth, setLeftWidth] = useState(244);
  const [rightWidth, setRightWidth] = useState(285);
  const [leftOpen, setLeftOpen] = useState(true);
  const [rightOpen, setRightOpen] = useState(true);
  const [fileMenu, setFileMenu] = useState(false);
  const [busy, setBusy] = useState(false);
  const [recent, setRecent] = useState(recentProjects);
  const [startupPath] = useState(() => native && preferences.reopenLastProject ? recent[0] : undefined);
  const [startupPending, setStartupPending] = useState(Boolean(startupPath));
  const [recovery, setRecovery] = useState(false);
  const [notice, setNotice] = useState<{ message: string; error?: boolean }>();
  const search = useRef<HTMLInputElement>(null);
  const diagramClipboard = useRef<DiagramClipboard>(null);
  const itemClipboard = useRef<ItemClipboard>(null);
  const viewport = useRef(project.settings.viewport);
  const timer = useRef<ReturnType<typeof setTimeout>>(undefined);
  const operations = useRef(false);
  const recoveryQueue = useRef(Promise.resolve());
  const fileMenuElement = useRef<HTMLDetailsElement>(null);
  const issues = useValidation(project);
  const errors = issues.filter(issue => issue.severity === 'error').length;
  const warnings = issues.length - errors;

  const report = useCallback((message: string, error = false) => {
    setNotice({ message, error });
    clearTimeout(timer.current);
    timer.current = setTimeout(() => setNotice(undefined), 5000);
  }, []);
  useEffect(() => () => clearTimeout(timer.current), []);

  const savePreferences = (next: AppPreferences) => {
    writePreferences(next);
    setPreferences(next);
  };

  const rememberViewport = useCallback((next: Project['settings']['viewport']) => { viewport.current = next; }, []);
  const snapshot = useCallback((source: Project): Project => ({ ...source, settings: { ...source.settings, viewport: viewport.current } }), []);
  const queueRecovery = useCallback((project: Project | null) => {
    const next = recoveryQueue.current.catch(() => undefined).then(() => writeRecovery(project));
    recoveryQueue.current = next;
    return next;
  }, []);

  useEffect(() => { void readRecovery().then(saved => setRecovery(Boolean(saved))).catch(error => report(errorText(error), true)); }, [report]);
  useEffect(() => {
    if (!dirty) return;
    const timeout = setTimeout(() => {
      void queueRecovery(snapshot(project)).then(() => setRecovery(true)).catch(error => report(`자동 저장 실패 — ${errorText(error)}`, true));
    }, 850);
    return () => clearTimeout(timeout);
  }, [project, dirty, snapshot, queueRecovery, report]);

  useEffect(() => {
    if (native || !dirty) return;
    const warn = (event: BeforeUnloadEvent) => {
      try { localStorage.setItem('planner.recovery.v1', serialize(snapshot(useEditor.getState().project))); } catch { /* 브라우저 종료 확인은 유지한다. */ }
      event.preventDefault();
      event.returnValue = '';
    };
    window.addEventListener('beforeunload', warn);
    return () => window.removeEventListener('beforeunload', warn);
  }, [dirty, snapshot]);

  useEffect(() => {
    if (!native) return;
    const window = getCurrentWindow();
    let cancelled = false;
    let unregister: (() => void) | undefined;
    let closing = false;
    void window.onCloseRequested(async event => {
      const state = useEditor.getState();
      if (state.project === state.saved && !operations.current) return;
      event.preventDefault();
      if (operations.current || closing) return;
      closing = true;
      try {
        if (await confirmAction('저장하지 않은 변경 사항이 있습니다. 자동 복구본을 남기고 종료할까요?')) {
          await queueRecovery(snapshot(useEditor.getState().project));
          await window.destroy();
        }
      } catch (error) { report(errorText(error), true); }
      finally { closing = false; }
    }).then(unlisten => { if (cancelled) unlisten(); else unregister = unlisten; }).catch(error => report(errorText(error), true));
    return () => { cancelled = true; unregister?.(); };
  }, [queueRecovery, report, snapshot]);

  const run = useCallback(async (action: () => Promise<void>) => {
    if (startupPending || operations.current) return;
    operations.current = true;
    setBusy(true);
    setFileMenu(false);
    try { await action(); }
    catch (error) { report(errorText(error), true); }
    finally { operations.current = false; setBusy(false); }
  }, [report, startupPending]);

  const saveProject = useCallback((asNew = false) => run(async () => {
    const state = useEditor.getState();
    const data = snapshot(state.project);
    const result = await writeFile(serialize(data), `${data.name.replace(/[<>:"/\\|?*]/g, '_')}.craftplan`, 'project', asNew ? null : path);
    if (!result.done) return;
    setPath(result.path);
    state.markSaved(state.project);
    if (result.path) { recordProject(result.path); setRecent(recentProjects()); }
    if (useEditor.getState().project === state.project) {
      await queueRecovery(null);
      setRecovery(false);
    }
    report('프로젝트를 저장했습니다.');
  }), [path, queueRecovery, report, run, snapshot]);

  useEffect(() => {
    const handler = (event: KeyboardEvent) => {
      if (event.isComposing || !(event.ctrlKey || event.metaKey) || document.querySelector('dialog[open]')) return;
      const key = event.key.toLocaleLowerCase();
      if (key === 's') { event.preventDefault(); (document.activeElement as HTMLElement | null)?.blur(); void saveProject(event.shiftKey); }
      if (key === 'f') { event.preventDefault(); search.current?.focus(); }
      if (editable(event.target)) return;
      if (key === 'z') { event.preventDefault(); event.shiftKey ? useEditor.getState().redo() : useEditor.getState().undo(); }
      if (key === 'y') { event.preventDefault(); useEditor.getState().redo(); }
    };
    window.addEventListener('keydown', handler);
    return () => window.removeEventListener('keydown', handler);
  }, [saveProject]);
  useEffect(() => {
    if (!fileMenu) return;
    const dismiss = (event: PointerEvent) => { if (event.target instanceof Node && !fileMenuElement.current?.contains(event.target)) setFileMenu(false); };
    const escape = (event: KeyboardEvent) => { if (event.key === 'Escape') setFileMenu(false); };
    window.addEventListener('pointerdown', dismiss);
    window.addEventListener('keydown', escape);
    return () => { window.removeEventListener('pointerdown', dismiss); window.removeEventListener('keydown', escape); };
  }, [fileMenu]);

  const showProject = useCallback((next: Project, filename: string | null, edited = false) => {
    useEditor.getState().replace(next, edited);
    diagramClipboard.current = null;
    itemClipboard.current = null;
    viewport.current = next.settings.viewport;
    select(null);
    setDiagramRequest(null);
    setSession(current => current + 1);
    setQuery('');
    setCategoryFilters({});
    setTier(0);
    setMode('all');
    setPath(filename);
    setCreating(false);
    editLevels(undefined);
    setView('diagram');
  }, [select]);
  const loadProject = useCallback((file: LocalFile, format: 'project' | 'json') => {
    const next = deserialize(file.contents);
    const found = referenceIssues(next);
    const duplicates = found.filter(issue => issue.duplicate);
    if (duplicates.length) throw new Error(`프로젝트에 중복 ID가 있습니다.\n${duplicates.slice(0, 8).map(issue => issue.message).join('\n')}`);
    const imported = format === 'json' || Boolean(file.path?.toLowerCase().endsWith('.bak'));
    const filename = imported ? null : file.path;
    showProject(next, filename, imported);
    report(found.length ? `데이터 또는 참조 문제 ${found.length}건을 발견했습니다. 분석에서 확인하세요.` : `“${next.name}” 프로젝트를 열었습니다.`, found.length > 0);
    return filename;
  }, [report, showProject]);

  useEffect(() => {
    if (!startupPath) return;
    let cancelled = false;
    void readPath(startupPath).then(contents => {
      if (!cancelled) {
        loadProject({ path: startupPath, contents }, 'project');
        setView(startupView);
      }
    }).catch(error => {
      if (!cancelled) report(`마지막 프로젝트 “${basename(startupPath)}”을(를) 열 수 없어 샘플 프로젝트를 표시합니다.\n${errorText(error)}`, true);
    }).finally(() => {
      if (!cancelled) setStartupPending(false);
    });
    return () => { cancelled = true; };
  }, [loadProject, report, startupPath, startupView]);
  const canReplace = () => useEditor.getState().project === useEditor.getState().saved
    ? Promise.resolve(true) : confirmAction('현재 프로젝트에 저장하지 않은 변경 사항이 있습니다. 다른 프로젝트를 열까요?');
  const replaceWith = (next: Project, message: string) => run(async () => {
    if (!(await canReplace())) return;
    showProject(next, null);
    report(message);
  });
  const openProject = (filename?: string, format: 'project' | 'json' = 'project') => run(async () => {
    if (!(await canReplace())) return;
    const file = filename ? { path: filename, contents: await readPath(filename) } : (await pickFiles(format))[0];
    if (!file) return;
    const opened = loadProject(file, format);
    if (opened) { recordProject(opened); setRecent(recentProjects()); }
  });
  const recover = () => run(async () => {
    if (!(await canReplace())) return;
    const recovered = await readRecovery();
    if (!recovered) { setRecovery(false); report('복구할 자동 저장본이 없습니다.'); return; }
    showProject(recovered, null, true);
    report('자동 저장본을 복구했습니다. 저장하여 프로젝트 파일을 만드세요.');
  });
  const csvImport = () => run(async () => {
    const files = await pickFiles('csv', true);
    if (!files.length) return;
    const merged = normalizeProject(importCsv(useEditor.getState().project, files.map(file => file.contents)));
    update(() => merged);
    report(`CSV 파일 ${files.length}개를 가져왔습니다.`);
  });
  const focus = useCallback((ref: Ref, action: DiagramRequest['action'] = 'locate', nodeId?: string) => {
    select(ref, nodeId);
    setView('diagram');
    setMode('all');
    setDiagramRequest({ action, ref, nodeId, token: performance.now() });
  }, [select]);
  const showEntity = useCallback((ref: Ref) => {
    select(ref);
    setMode('all');
    setQuery('');
    if (ref.type === 'milestone') {
      setRightOpen(true);
      setView('catalog');
      return;
    }
    setSheet(ref.type);
    setView('sheet');
  }, [select]);
  const selectedTier = selection?.type === 'milestone' ? project.milestones.find(row => row.id === selection.id) : undefined;
  const categories = useMemo(() => categoryOptions(project, inventoryType), [project, inventoryType]);
  const category = categoryFilters[inventoryType] ?? '';
  const activeCategory = categories.includes(category) ? category : '';
  const sort = sorts[inventoryType];
  const tierChoices = useMemo(() => tierFilterOptions(project), [project.milestones, project.catalog.initialTierName]);
  const tier = tierChoices.some(option => option.tier === tierFilter) ? tierFilter : 0;
  const inventory = useMemo(() => {
    const needle = query.trim().toLocaleLowerCase();
    const visible = <T extends Entities[CategoryType]>(rows: readonly T[]) => rows.filter(row =>
      (!activeCategory || row.category === activeCategory) && tierDisplay(getTier(project, row), tier, mode) !== 'hide' &&
      (!needle || [row.name, row.code, row.category, ...('tags' in row ? row.tags : [])].some(text => text.toLocaleLowerCase().includes(needle)))
    ).sort((a, b) => {
      if (sort === 'id') return compareNames(a.code, b.code);
      if (sort === 'tier') return getTier(project, a) - getTier(project, b) || compareNames(a.name, b.name);
      if (sort === 'kind') return Number(!a.category) - Number(!b.category) || compareNames(a.category, b.category) || compareNames(a.name, b.name);
      return compareNames(a.name, b.name);
    });
    return inventoryType === 'item'
      ? { type: inventoryType, rows: visible(project.items) }
      : { type: inventoryType, rows: visible(entities(project, inventoryType)) };
  }, [inventoryType, project, activeCategory, query, tier, mode, sort]);
  const inventoryRows = inventory.rows;
  const inventoryCount = entities(project, inventoryType).length;
  const InventoryIcon = entityIcon[inventoryType];
  const inventoryLabel = labels[inventoryType];
  const openInventoryEntry = (ref: Ref) => { if (ref.type === 'recipe') showEntity(ref); else focus(ref); };
  const chooseTab = (target: View) => { setView(target); setDiagramRequest(null); };
  const resize = (event: React.PointerEvent<HTMLDivElement>, side: 'left' | 'right') => {
    event.preventDefault();
    const initial = event.clientX;
    const size = side === 'left' ? leftWidth : rightWidth;
    const element = event.currentTarget;
    element.setPointerCapture(event.pointerId);
    const move = (event: PointerEvent) => {
      const next = Math.min(side === 'left' ? 360 : 415, Math.max(185, size + (event.clientX - initial) * (side === 'left' ? 1 : -1)));
      (side === 'left' ? setLeftWidth : setRightWidth)(next);
    };
    const stop = () => { element.removeEventListener('pointermove', move); };
    element.addEventListener('pointermove', move);
    element.addEventListener('lostpointercapture', stop, { once: true });
  };
  const addInventoryEntry = () => {
    setSheet(inventoryType);
    chooseTab('sheet');
    setCreating(true);
  };
  if (startupPending && startupPath) return <main className="startup" role="status">
    <h1>마지막 프로젝트를 여는 중</h1><p>{basename(startupPath)}</p>
  </main>;

  const preventFileDrop = (event: React.DragEvent) => { if (event.dataTransfer.types.includes('Files')) event.preventDefault(); };
  return <div className="app" style={themeStyle} onDragOver={preventFileDrop} onDrop={preventFileDrop}>
    <header className="topbar">
      <div className="brand"><div className="brand-icon"><Snowflake size={21} strokeWidth={1.7} /></div>
        <div><strong>제작 의존성 플래너</strong><div className="project-name">
          <TextEdit label="프로젝트 이름" value={project.name} commit={value => {
            try { const name = safeName(value); update(current => ({ ...current, name })); } catch (error) { report(errorText(error), true); }
          }} /><i className={dirty ? 'dirty' : ''} title={dirty ? '편집됨' : '변경 없음'} />
        </div></div>
      </div>
      <div className="file-tools">
        <details ref={fileMenuElement} className="file-menu" open={fileMenu}>
          <summary onClick={event => { event.preventDefault(); setFileMenu(!fileMenu); }}><BookOpen size={15} /> 파일 <ChevronDown size={13} /></summary>
          <div className="popover file-popover">
            <button onClick={() => void replaceWith(emptyProject(), '새 프로젝트를 만들었습니다.')}><FilePlus2 size={15} /> 새 프로젝트</button>
            <button onClick={() => void openProject()}><FolderOpen size={15} /> 프로젝트 열기</button>
            <button onClick={() => void saveProject(true)}><Save size={15} /> 다른 이름으로 저장</button>
            <button onClick={() => void replaceWith(sample, '샘플 프로젝트를 열었습니다.')}><BookOpen size={15} /> 샘플 프로젝트 열기</button>
            <button onClick={() => void recover()} disabled={!recovery}><History size={15} /> 자동 저장본 복구</button>
            <hr />
            <button onClick={() => void openProject(undefined, 'json')}><ArrowUpFromLine size={15} /> JSON 가져오기</button>
            <button onClick={() => void run(async () => {
              const current = snapshot(useEditor.getState().project);
              if ((await writeFile(serialize(current), `${current.name}.json`, 'json')).done) report('JSON을 내보냈습니다.');
            })}><ArrowDownToLine size={15} /> JSON 내보내기</button>
            <button onClick={() => void csvImport()}><ArrowUpFromLine size={15} /> CSV 가져오기</button>
            {csvTables.map(key => <button key={key} onClick={() => void run(async () => {
              if ((await writeFile(exportCsv(useEditor.getState().project, key), `${key}.csv`, 'csv')).done) report(`${csvNames[key]} CSV를 내보냈습니다.`);
            })}><ArrowDownToLine size={15} /> {csvNames[key]} CSV 내보내기</button>)}
            {recent.length > 0 && <><hr /><div className="small-label">최근 프로젝트</div>
              {recent.map(filename => <button key={filename} title={filename} onClick={() => void openProject(filename)}><History size={14} /> {basename(filename)}</button>)}</>}
          </div>
        </details>
        <IconButton label="프로젝트 열기" disabled={busy} onClick={() => void openProject()}><FolderOpen size={17} /></IconButton>
        <button className="secondary save-button" onClick={() => void saveProject()} disabled={busy}><Save size={15} /> 저장</button>
        <div className="tool-divider" />
        <IconButton label="실행 취소" disabled={!canUndo} onClick={useEditor.getState().undo}><Undo2 size={17} /></IconButton>
        <IconButton label="다시 실행" disabled={!canRedo} onClick={useEditor.getState().redo}><Redo2 size={17} /></IconButton>
        <IconButton label="설정" onClick={() => { setFileMenu(false); setSettingsOpen(true); }}><Settings size={17} /></IconButton>
      </div>
      <label className="search-box main-search"><Search size={16} /><input ref={search} value={query} onChange={event => setQuery(event.target.value)}
        placeholder="프로젝트 검색" aria-label="프로젝트 검색" onKeyDown={event => {
          if (event.key === 'Enter' && !event.nativeEvent.isComposing && event.keyCode !== 229 && query.trim() && inventoryRows[0]) {
            openInventoryEntry({ type: inventoryType, id: inventoryRows[0].id });
          }
          if (event.key === 'Escape') setQuery('');
        }} />{query ? <button onClick={() => setQuery('')} aria-label="검색 지우기"><X size={14} /></button> : <kbd>Ctrl F</kbd>}</label>
    </header>
    <nav className="navigation">
      <div className="top-tabs">{(Object.keys(tabs) as View[]).map(key => {
        const [label, Icon] = tabs[key];
        return <button key={key} onClick={() => chooseTab(key)} className={view === key ? 'active' : ''}><Icon size={16} /> {label}</button>;
      })}</div>
      <div className="navigation-actions">
        <IconButton label="아이템 패널 표시" active={leftOpen} onClick={() => setLeftOpen(!leftOpen)}><PanelLeft size={16} /></IconButton>
        <IconButton label="속성 패널 표시" active={rightOpen} onClick={() => setRightOpen(!rightOpen)}><PanelRight size={16} /></IconButton>
      </div>
    </nav>
    <main className="layout" style={{ '--left-width': `${leftOpen ? leftWidth : 0}px`, '--right-width': `${rightOpen ? rightWidth : 0}px` } as React.CSSProperties}>
      {leftOpen && <aside className="sidebar">
        <header className="panel-heading"><InventoryIcon size={16} /> {inventoryLabel} <span className="counter">{inventoryCount}</span>
          <div className="heading-tail"><IconButton label={`새 ${inventoryLabel}`} onClick={addInventoryEntry}><Plus size={17} /></IconButton></div></header>
        <div className="inventory-tabs" role="group" aria-label="왼쪽 목록 종류">
          {inventoryTypes.map(type => <button type="button" key={type} aria-pressed={type === inventoryType}
            onClick={() => setInventoryType(type)}>{labels[type]}</button>)}
        </div>
        <div className="filters">
          <label className="filter-field"><span>분류</span><select aria-label="분류 필터" value={activeCategory}
            onChange={event => setCategoryFilters({ ...categoryFilters, [inventoryType]: event.target.value })}>
            <option value="">모든 분류</option>{categories.map(value => <option key={value}>{value}</option>)}
          </select></label>
          <label className="filter-field"><span>티어</span><select aria-label="티어 필터 모드" value={mode} onChange={event => setMode(event.target.value as TierMode)}>
            {Object.entries(tierModes).sort(([, a], [, b]) => compareNames(a, b)).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
          </select></label>
          {mode !== 'all' && <select aria-label="필터 티어" value={tier} onChange={event => setTier(Number(event.target.value))}>
            {tierChoices.map(option => <option key={option.tier} value={option.tier}>{option.label}</option>)}
          </select>}
          <label className="filter-field"><span>정렬</span><select aria-label={`${inventoryLabel} 정렬`} value={sort}
            onChange={event => setSorts({ ...sorts, [inventoryType]: event.target.value as SortItems })}>
            <option value="id">아이디 순</option><option value="name">이름 순</option><option value="kind">종류 순</option><option value="tier">티어 순</option>
          </select></label>
        </div>
        <div className="inventory-title">이름 <span>티어</span></div>
        {inventory.type === 'item' ? <InventoryList key={session} items={inventory.rows} project={project} selection={selection} select={select} locate={focus}
          mode={mode} tier={tier} clipboard={itemClipboard} report={report} canDrag={view === 'diagram'} />
          : <InventoryEntityList key={inventory.type} rows={inventory.rows} type={inventory.type} project={project} selection={selection} select={select}
            open={openInventoryEntry} mode={mode} tier={tier} canDrag={view === 'diagram'} />}
        <div className="inventory-footer"><span>{inventoryRows.length}개 표시</span><button onClick={addInventoryEntry}><Plus size={13} /> {inventoryLabel} 추가</button></div>
        <div className="resize-handle left" role="separator" aria-label="아이템 패널 너비" onPointerDown={event => resize(event, 'left')} />
      </aside>}
      <div className="workspace">
        {view === 'diagram' && <ReactFlowProvider key={session}><Diagram selection={selection} selectedNodeId={selectedNode?.id} select={select} request={diagramRequest} query={query} tier={tier} mode={mode} report={report} rememberViewport={rememberViewport} initialViewport={viewport.current} clipboard={diagramClipboard}
          templates={preferences.codeTemplates} snapNodes={snapNodes} onSnapChange={value => {
            try { savePreferences({ ...preferences, snapNodes: value }); }
            catch (error) { report(errorText(error), true); }
          }} /></ReactFlowProvider>}
        {view === 'sheet' && <Sheet key={sheet} type={sheet} setType={setSheet} select={select} selection={selection} tier={tier} mode={mode} globalQuery={query} report={report}
          creating={creating} setCreating={setCreating} templates={preferences.codeTemplates} onCreated={showEntity} editLevels={editLevels} />}
        {view === 'catalog' && <CatalogView key={session} project={project} report={report} selectedTier={selectedTier}
          selectTier={id => { select({ type: 'milestone', id }); setRightOpen(true); }}
          onCategoryRenamed={(type, previous, next) => setCategoryFilters(current =>
            current[type] === previous ? { ...current, [type]: next } : current)} />}
        {view === 'analysis' && <AnalysisView project={project} issues={issues} navigate={showEntity} />}
      </div>
      {rightOpen && <aside className="properties"><div className="resize-handle right" role="separator" aria-label="속성 패널 너비" onPointerDown={event => resize(event, 'right')} />
        <Inspector selection={selection?.type === 'milestone' && !selectedTier && !selectedNode ? null : selection} node={selectedNode} select={select} editLevels={editLevels} locate={(ref, nodeId) => focus(ref, 'locate', nodeId)} place={ref => focus(ref, 'place')} report={report} snapNodes={snapNodes} /></aside>}
    </main>
    <footer className="statusbar">
      <span><HardDrive size={13} /> {path ? basename(path) : '로컬 프로젝트'}</span>
      <button onClick={() => chooseTab('analysis')}><CircleAlert size={13} className={errors ? 'error' : ''} /> 오류 {errors}</button>
      <button onClick={() => chooseTab('analysis')}><AlertTriangle size={13} className={warnings ? 'warning' : ''} /> 경고 {warnings}</button>
      <div className="status-spacer" />
      <span>{busy ? <Activity size={13} /> : dirty ? <span className="dirty-dot" /> : <Check size={13} className="success" />}
        {busy ? '파일 처리 중' : dirty ? '저장하지 않은 변경 사항' : path ? '저장됨' : '편집 준비'}</span>
    </footer>
    {editingResearch && <ResearchDialog project={project} editing={editingResearch} close={() => editLevels(undefined)}
      save={row => update(current => saveEntity(current, 'research', row))} />}
    {editingChapter && <MainGoalDialog project={project} editing={editingChapter} close={() => editLevels(undefined)}
      save={row => update(current => saveEntity(current, 'mainGoal', row))} />}
    {editingGoal && <SubGoalDialog project={project} editing={editingGoal} close={() => editLevels(undefined)}
      save={row => update(current => saveEntity(current, 'subGoal', row))} />}
    {settingsOpen && <PreferencesDialog preferences={preferences} rewards={project.catalog.subGoalRewards} viewLabels={viewLabels} projectSnap={project.settings.snap}
      preview={setPreviewTheme} close={closeSettings} save={(next, rewards) => {
        const updated = updateRewards(project, rewards);
        savePreferences(next);
        if (updated !== project) update(() => updated);
        closeSettings();
        report('설정을 저장했습니다.');
      }} />}
    {notice && <div className={`notice${notice.error ? ' error-notice' : ''}`} role={notice.error ? 'alert' : 'status'}>
      {notice.error ? <CircleAlert size={17} /> : <Check size={17} />}<span>{notice.message}</span>
      <IconButton label="알림 닫기" onClick={() => { clearTimeout(timer.current); setNotice(undefined); }}><X size={15} /></IconButton>
    </div>}
  </div>;
}
