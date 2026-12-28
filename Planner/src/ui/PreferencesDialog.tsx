import { useState } from 'react';
import { version } from '../../package.json';
import { appViews, codedTypes, codeTemplateSchema, defaultPreferences, defaultTheme, themeAreas } from '../model/preferences';
import type { AppPreferences, Theme } from '../model/preferences';
import { defaultSettings, labels } from '../model/schema';
import type { Reward } from '../model/schema';
import { newId } from '../model/editor';
import { Plus, X } from 'lucide-react';
import { errorText, Field, IconButton, Modal } from './common';

export function PreferencesDialog({ preferences, viewLabels, projectSnap, preview, save, close, rewards }: {
  preferences: AppPreferences; viewLabels: Record<AppPreferences['initialView'], string>; projectSnap: boolean;
  preview: (theme: Theme) => void; save: (preferences: AppPreferences, rewards: Reward[]) => void; close: () => void; rewards: Reward[];
}) {
  const [draft, setDraft] = useState(preferences);
  const [rewardDraft, setRewardDraft] = useState(rewards);
  const [error, setError] = useState('');
  const setTheme = (theme: Theme) => { setDraft({ ...draft, theme }); preview(theme); };
  return <Modal title="설정" close={close}>
    <form onSubmit={event => {
      event.preventDefault();
      const codeTemplates = { ...draft.codeTemplates };
      for (const type of codedTypes) {
        const result = codeTemplateSchema.safeParse(codeTemplates[type]);
        if (!result.success) { setError(`${labels[type]} 아이디 형식에 {n}을 한 번 넣으세요.`); return; }
        codeTemplates[type] = result.data;
      }
      try { save({ ...draft, codeTemplates }, rewardDraft); }
      catch (error) { setError(errorText(error)); }
    }}>
      <div className="modal-content">
        <section className="preferences-section">
          <h3>일반</h3>
          <label className="check-field"><input data-initial-focus type="checkbox" checked={draft.reopenLastProject}
            onChange={event => setDraft({ ...draft, reopenLastProject: event.target.checked })} /> 시작할 때 마지막 프로젝트 열기</label>
          <Field label="시작 탭"><select value={draft.initialView}
            onChange={event => setDraft({ ...draft, initialView: event.target.value as AppPreferences['initialView'] })}>
            {appViews.map(view => <option key={view} value={view}>{viewLabels[view]}</option>)}
          </select></Field>
        </section>
        <section className="preferences-section">
          <h3>다이어그램</h3>
          <Field label="다이어그램 노드 배치"><select value={(draft.snapNodes ?? projectSnap) ? 'snap' : 'free'}
            onChange={event => setDraft({ ...draft, snapNodes: event.target.value === 'snap' })}>
            <option value="free">자유 배치</option>
            <option value="snap">배경 점에 스냅</option>
          </select></Field>
          <p className="muted">스냅 배치에서는 노드의 왼쪽 위 모서리를 배경 점에 맞춥니다.</p>
        </section>
        <section className="preferences-section">
          <h3>새 시트 행 아이디</h3>
          <p className="muted">{`{n}은 1부터 시작하는 번호입니다. 이미 사용 중인 아이디는 건너뜁니다.`}</p>
          <div className="modal-grid">
            {codedTypes.map(type => <div key={type}>
              <Field label={`${labels[type]} 아이디 형식`}><input value={draft.codeTemplates[type]} onChange={event => {
                setError('');
                setDraft({ ...draft, codeTemplates: { ...draft.codeTemplates, [type]: event.target.value } });
              }} /></Field>
              <small className="muted">예시 {draft.codeTemplates[type].includes('{n}') ? draft.codeTemplates[type].replace('{n}', type === 'mainGoal' || type === 'subGoal' ? '0001' : '1') : '—'}</small>
            </div>)}
          </div>
        </section>
        <section className="preferences-section" aria-label="서브 목표 보상 종류">
          <div className="theme-heading"><h3>서브 목표 보상 종류</h3>
            <button type="button" className="secondary" onClick={() => setRewardDraft([...rewardDraft, { id: newId(), name: '' }])}>
              <Plus size={14} />보상 종류 추가</button>
          </div>
          <p className="muted">현재 프로젝트에 저장됩니다. 이름을 바꾸면 연결된 서브 목표에도 반영됩니다. 보상 단위는 %입니다.</p>
          {rewardDraft.map((reward, index) => <div key={reward.id} className="reward-option">
            <input aria-label={`보상 종류 이름 ${index + 1}`} placeholder="새 보상 종류 이름" value={reward.name}
              onChange={event => {
                setError('');
                setRewardDraft(rewardDraft.map(item => item.id === reward.id ? { ...item, name: event.target.value } : item));
              }} />
            {index >= rewards.length && <IconButton label="새 보상 취소" onClick={() => setRewardDraft(rewardDraft.filter(item => item.id !== reward.id))}><X size={14} /></IconButton>}
          </div>)}
        </section>
        <section className="preferences-section">
          <div className="theme-heading"><h3>영역별 테마 색상</h3>
            <button type="button" className="secondary" onClick={() => setTheme(defaultTheme)}>색상만 초기화</button>
          </div>
          <div className="theme-grid">
            {themeAreas.map(([area, label]) => <label key={area}>
              <input type="color" aria-label={`${label} 색상`} value={draft.theme[area]}
                onChange={event => setTheme({ ...draft.theme, [area]: event.target.value })} />
              <span>{label}<small>{draft.theme[area].toUpperCase()}</small></span>
            </label>)}
          </div>
          <p className="muted">색상을 선택하면 바로 미리 볼 수 있습니다. 밝은 색은 글자가 잘 보이도록 어둡게 조정합니다.</p>
        </section>
        <section className="preferences-section"><h3>프로그램 정보</h3><p className="muted">제작 의존성 플래너 · 버전 {version}</p></section>
      </div>
      <footer className="modal-actions">
        {error && <p role="alert" className="modal-error">{error}</p>}
        <button className="secondary reset-button" type="button" onClick={() => { setDraft({ ...defaultPreferences, snapNodes: defaultSettings.snap }); preview(defaultTheme); setError(''); }}>기본값 복원</button>
        <button className="secondary" type="button" onClick={close}>취소</button>
        <button className="primary" type="submit">설정 저장</button>
      </footer>
    </form>
  </Modal>;
}
