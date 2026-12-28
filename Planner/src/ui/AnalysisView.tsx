import { useEffect, useMemo, useState } from 'react';
import { AlertTriangle, ArrowRight, Boxes, CheckCircle2, CircleAlert, Factory, FlaskConical, Gauge, ListChecks } from 'lucide-react';
import type { AnalysisRequest, AnalysisResponse } from '../analysis.worker';
import { alternativeRecipes } from '../model/analysis';
import { tierCode } from '../model/milestones';
import type { Issue, RecipeChoices } from '../model/analysis';
import type { Project, Quantity, Ref } from '../model/schema';
import { byName } from '../model/entityOptions';
import { Field, TextEdit } from './common';

function startAnalysis(request: AnalysisRequest, receive: (response: AnalysisResponse) => void) {
  let worker: Worker | undefined;
  try {
    worker = new Worker(new URL('../analysis.worker.ts', import.meta.url), { type: 'module' });
    worker.onmessage = (message: MessageEvent<AnalysisResponse>) => receive(message.data);
    worker.onerror = () => receive({ type: 'error', message: '분석 작업을 시작하지 못했습니다.' });
    worker.postMessage(request);
  } catch (error) { receive({ type: 'error', message: error instanceof Error ? error.message : String(error) }); }
  return () => worker?.terminate();
}

export function useValidation(project: Project): Issue[] {
  const [issues, setIssues] = useState<Issue[]>([]);
  const { items, recipes, buildings, milestones, research, nodes, edges, groups } = project;
  useEffect(() => {
    let cancel: (() => void) | undefined;
    const timeout = setTimeout(() => { cancel = startAnalysis({ type: 'validate', project }, reply => {
      if (reply.type === 'validate') setIssues(reply.issues);
      if (reply.type === 'error') setIssues([{ severity: 'error', location: '분석', message: reply.message, fix: '프로젝트를 다시 열고 확인하세요.' }]);
    }); }, 130);
    return () => { clearTimeout(timeout); cancel?.(); };
  }, [items, recipes, buildings, milestones, research, project.catalog.researchEffects, project.mainGoals, project.subGoals, project.catalog.subGoalRewards, nodes, edges, groups]);
  return issues;
}

const pretty = new Intl.NumberFormat('ko-KR', { maximumFractionDigits: 4 });
const format = (value: number) => pretty.format(value);

function QuantityTable({ title, rows, project, unit = '' }: { title: string; rows: Quantity[]; project: Project; unit?: string }) {
  const top = Math.max(0, ...rows.map(row => row.amount));
  return <section className="analysis-card">
    <h2>{title}</h2>
    {rows.length ? <table className="results-table">
      <thead><tr><th>아이템</th><th>수량{unit}</th><th>상대 수량</th></tr></thead>
      <tbody>{rows.map(row => <tr key={row.itemId}><td>{project.items.find(item => item.id === row.itemId)?.name ?? row.itemId}</td>
        <td className="metric">{format(row.amount)}</td><td><meter min={0} max={top} value={row.amount}>{format(row.amount)}</meter></td></tr>)}</tbody>
    </table> : <p className="muted">해당 항목이 없습니다.</p>}
  </section>;
}

const tabs = { validation: ['검증', ListChecks], materials: ['필요 재료', Boxes], production: ['생산량', Gauge] } as const;
type Tab = keyof typeof tabs;

export function AnalysisView({ project, issues, navigate }: { project: Project; issues: Issue[]; navigate: (ref: Ref) => void }) {
  const [tab, setTab] = useState<Tab>('validation');
  const [milestone, setMilestone] = useState('');
  const [completed, setCompleted] = useState<string[]>([]);
  const [target, setTarget] = useState('');
  const [amount, setAmount] = useState('10');
  const [utilization, setUtilization] = useState('100');
  const [choices, setChoices] = useState<RecipeChoices>({});
  const [capacities, setCapacities] = useState<Record<string, number>>({});
  const [request, setRequest] = useState<AnalysisRequest>();
  const [response, setResponse] = useState<AnalysisResponse>();
  const [running, setRunning] = useState(false);
  const alternatives = useMemo(() => alternativeRecipes(project), [project.items, project.recipes]);
  const pickedMilestone = project.milestones.some(row => row.id === milestone) ? milestone : project.milestones[0]?.id ?? '';
  const pickedItem = project.items.some(row => row.id === target) ? target : project.items[0]?.id ?? '';
  const rows = response?.type === 'materials' || response?.type === 'production' ? response.result : null;
  const canShow = response?.type === tab || (tab === 'validation' && response?.type === 'milestone') || response?.type === 'error';

  useEffect(() => {
    if (!request) return;
    return startAnalysis(request, reply => {
      setResponse(reply);
      setRunning(false);
    });
  }, [request]);
  useEffect(() => {
    setRequest(undefined);
    setResponse(undefined);
    setRunning(false);
  }, [project, tab]);

  const run = (request: AnalysisRequest) => {
    setResponse(undefined);
    setRunning(true);
    setRequest(request);
  };
  const calculate = (installed = capacities) => {
    if (tab === 'materials') run({ type: 'materials', project, itemId: pickedItem, amount: Number(amount), choices });
    if (tab === 'production') run({ type: 'production', project, itemId: pickedItem, amount: Number(amount), choices, utilization: Number(utilization), capacities: installed });
  };
  return <section className="analysis-view">
    <div className="workspace-heading"><div><h1>프로젝트 분석</h1><span>{project.name}</span></div></div>
    <div className="content-tabs">
      {(Object.keys(tabs) as Tab[]).map(key => {
        const [label, Icon] = tabs[key];
        return <button key={key} className={tab === key ? 'active' : ''} onClick={() => setTab(key)}><Icon size={16} /> {label}</button>;
      })}
    </div>
    <div className="analysis-scroll">
      {tab === 'validation' ? <>
        <section className="analysis-card"><h2>데이터 검증 <span className="label-tag">{issues.length}건</span></h2>
          {issues.length ? <div className="validation-list">
            {issues.map((issue, index) => <div className="validation-issue" key={index}>
              {issue.severity === 'error' ? <CircleAlert size={16} className="error" /> : <AlertTriangle size={16} className="warning" />}
              <div><strong>{issue.location}</strong> <span className={issue.severity}>{issue.severity === 'error' ? '오류' : '경고'}</span>
                <p>{issue.message}</p><small>{issue.fix}</small></div>
              {issue.ref && <button className="secondary" onClick={() => issue.ref && navigate(issue.ref)}>열기 <ArrowRight size={13} /></button>}
            </div>)}
          </div> : <p className="success result-message"><CheckCircle2 size={17} /> 데이터 오류와 경고가 없습니다.</p>}
        </section>
        <section className="analysis-card">
          <h2>마일스톤 달성 가능 여부</h2>
          {pickedMilestone ? <>
            <div className="analysis-form"><Field label="목표 마일스톤"><select aria-label="목표 마일스톤" value={pickedMilestone} onChange={event => setMilestone(event.target.value)}>
              {byName(project.milestones).map(row => <option key={row.id} value={row.id}>{tierCode(row)} · {row.name}</option>)}
            </select></Field>
              <button className="primary" disabled={running} onClick={() => run({ type: 'milestone', project, id: pickedMilestone, completed })}><FlaskConical size={15} /> 검사</button>
            </div>
            <div className="small-label">이미 완료한 마일스톤</div>
            <div className="checks">{project.milestones.filter(row => row.id !== pickedMilestone).map(row => <label key={row.id} className="check-field">
              <input type="checkbox" checked={completed.includes(row.id)} onChange={event => setCompleted(event.target.checked ? [...completed, row.id] : completed.filter(id => id !== row.id))} /> {tierCode(row)} · {row.name}
            </label>)}</div>
            {response?.type === 'milestone' && <div className="calculation-details">
              <p className={response.result.possible ? 'success result-message' : 'warning result-message'}>{response.result.possible ? <CheckCircle2 size={17} /> : <AlertTriangle size={17} />}
                {response.result.possible ? '현재 조건으로 달성할 수 있습니다.' : '현재 조건으로 달성할 수 없습니다.'}</p>
              {response.result.reasons.length > 0 && <ul>{response.result.reasons.map(reason => <li key={reason}>{reason}</li>)}</ul>}
              <table className="results-table"><thead><tr><th>목표 아이템</th><th>수량</th><th>획득 가능</th></tr></thead>
                <tbody>{response.result.requirements.map((row, index) => <tr key={`${row.itemId}:${index}`}><td>{project.items.find(item => item.id === row.itemId)?.name ?? row.itemId}</td>
                  <td className="metric">{format(row.amount)}</td><td className={row.available ? 'success' : 'warning'}>{row.available ? '가능' : '불가'}</td></tr>)}</tbody>
              </table>
            </div>}
          </> : <p className="muted">시트에서 마일스톤을 추가하세요.</p>}
        </section>
      </> : <>
        <section className="analysis-card"><h2>{tab === 'materials' ? '필요 재료 계산' : '생산량 및 설비 계산'}</h2>
          <div className="analysis-form">
            <Field label="목표 아이템"><select aria-label="목표 아이템" value={pickedItem} onChange={event => setTarget(event.target.value)}>
              <option value="" disabled>아이템 선택</option>
              {byName(project.items).map(item => <option key={item.id} value={item.id}>{item.name}</option>)}
            </select></Field>
            <Field label={tab === 'materials' ? '목표 수량' : '목표 분당 생산량'}><input inputMode="decimal" aria-label={tab === 'materials' ? '목표 수량' : '목표 분당 생산량'} value={amount} onChange={event => setAmount(event.target.value)} /></Field>
            {tab === 'production' && <Field label="설비 가동률 (%)"><input inputMode="decimal" aria-label="설비 가동률" value={utilization} onChange={event => setUtilization(event.target.value)} /></Field>}
            <button className="primary" disabled={!pickedItem || running} onClick={() => calculate()}><FlaskConical size={15} /> 계산</button>
          </div>
          {alternatives.length > 0 && <details className="alternate-recipe-list"><summary>계산용 제작법 선택 <span className="label-tag">{alternatives.length}</span></summary>
            {alternatives.map(({ item, recipes }) => <Field key={item.id} label={item.name}>
              <select aria-label={`${item.name} 계산용 제작법`} value={choices[item.id] ?? ''} onChange={event => {
                setChoices({ ...choices, [item.id]: event.target.value });
              }}>
                <option value="">{item.raw ? '직접 획득' : '아이템 기본 제작법'}</option>
                {byName(recipes).map(recipe => <option key={recipe.id} value={recipe.id}>{recipe.name}</option>)}
              </select>
            </Field>)}
          </details>}
          <p className="muted">{tab === 'materials'
            ? '제작은 묶음 단위로 올림합니다. 계산 중 발생한 부산물을 이후 단계의 수요에 사용하고 남은 양을 표시합니다.'
            : '연속 가동에 필요한 분당 제작 횟수를 역산합니다. 각 제작법에 설비를 전용으로 배정하며, 복수 출력 제작법이 포함된 경로는 계산을 중단합니다.'}</p>
        </section>
        {canShow && rows && <>
          <div className="quantity-tables"><QuantityTable project={project} title="원재료" rows={rows.raw} unit={tab === 'production' ? ' / 분' : ''} />
            <QuantityTable project={project} title="중간 제작품" rows={rows.intermediate} unit={tab === 'production' ? ' / 분' : ''} />
            {response?.type === 'materials' && <QuantityTable project={project} title="잉여 생산량" rows={response.result.surplus} />}</div>
          <section className="analysis-card"><h2><Factory size={17} /> 제작 단계</h2>
            {rows.steps.length ? <div className="analysis-table-wrap"><table className="results-table recipe-results">
              <thead><tr><th>제작법</th><th>건물</th><th>{tab === 'production' ? '제작 횟수 / 분' : '제작 횟수'}</th>
                {tab === 'production' ? <><th>계산 필요량</th><th>권장 설비</th><th>보유 설비</th><th>설비당 횟수 / 분</th><th>총 용량 / 분</th><th>병목</th></> : <th>총 생산량</th>}</tr></thead>
              <tbody>{rows.steps.map(step => <tr key={step.recipeId} className={'bottleneck' in step && step.bottleneck ? 'bottleneck' : ''}>
                <td><button onClick={() => navigate({ type: 'recipe', id: step.recipeId })}>{project.recipes.find(row => row.id === step.recipeId)?.name ?? step.recipeId}</button></td>
                <td>{project.buildings.find(row => row.id === step.buildingId)?.name ?? '수작업'}</td>
                <td className="metric">{format(step.runs)}</td>
                {'bottleneck' in step ? <>
                  <td className="metric">{format(step.exactBuildings)}</td><td className="metric">{format(step.buildings)}</td>
                  <td><TextEdit label="보유 설비" numeric value={step.installed} commit={value => {
                    const next = { ...capacities, [step.recipeId]: value.trim() ? Number(value) : step.buildings };
                    setCapacities(next);
                    calculate(next);
                  }} /></td><td className="metric">{format(step.perBuilding)}</td><td className="metric">{format(step.capacity)}</td>
                  <td className={step.bottleneck ? 'warning' : 'success'}>{step.bottleneck ? '부족' : '충분'}</td>
                </> : <td>{step.outputs.map(row => `${project.items.find(item => item.id === row.itemId)?.name ?? row.itemId} × ${format(row.amount)}`).join(', ')}</td>}
              </tr>)}</tbody>
            </table></div> : <p className="muted">직접 획득하는 아이템입니다.</p>}
          </section>
        </>}
      </>}
      {running && <p className="result-message muted" role="status">계산 중…</p>}
      {response?.type === 'error' && <p className="result-message error" role="alert"><CircleAlert size={16} /> {response.message}</p>}
    </div>
  </section>;
}
