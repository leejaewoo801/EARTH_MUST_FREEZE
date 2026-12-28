import { useEffect, useId, useLayoutEffect, useRef, useState } from 'react';
import type { ReactNode } from 'react';
import { BookOpen, Box, Boxes, Factory, Flag, FlaskConical, GitFork, Layers3, Target, X } from 'lucide-react';
import { createEditor } from '../model/editor';
import { sample } from '../model/sample';
import type { Entities, EntityType, Project } from '../model/schema';
import { entityTierCode } from '../model/filters';

export const useEditor = createEditor(sample);
export const entityIcon = { item: Box, recipe: GitFork, building: Factory, milestone: Flag, research: FlaskConical, mainGoal: BookOpen, subGoal: Target };
export const colors: Record<string, string> = {
  '원재료': 'amber', '정제 재료': 'teal', '부품': 'blue', '조립품': 'violet', '부산물': 'rose',
};

export function KindIcon({ type, category = '', icon }: { type: EntityType; category?: string; icon?: string }) {
  const Icon = type === 'item' && category === '원재료' ? Layers3 : type === 'item' && category === '조립품' ? Boxes : entityIcon[type];
  const color = type === 'item' ? colors[category] ?? 'blue' : type === 'recipe' ? 'violet' : type === 'research' ? 'amber' : 'teal';
  return <span className={`kind-icon ${color}`}>{icon ? <span>{icon.slice(0, 4)}</span> : <Icon size={16} strokeWidth={1.7} />}</span>;
}

export function TierBadge({ project, entity }: { project: Project; entity: Entities[EntityType] }) {
  return <span className="tier-badge">{entityTierCode(project, entity)}</span>;
}

export function IconButton({ label, children, onClick, disabled, active = false }: {
  label: string; children: ReactNode; onClick: () => void; disabled?: boolean; active?: boolean;
}) {
  return <button type="button" className={`icon-button${active ? ' active' : ''}`} title={label} aria-label={label} onClick={onClick} disabled={disabled}>{children}</button>;
}

export function TextEdit({ value, commit, label, multiline = false, numeric = false, className }: {
  value: string | number; commit: (value: string) => void; label: string; multiline?: boolean; numeric?: boolean; className?: string;
}) {
  const [draft, setDraft] = useState(String(value));
  useEffect(() => setDraft(String(value)), [value]);
  const props = {
    'aria-label': label, value: draft, className,
    onChange: (event: React.ChangeEvent<HTMLInputElement | HTMLTextAreaElement>) => setDraft(event.target.value),
    onBlur: () => { if (draft !== String(value)) { commit(draft); setDraft(String(value)); } },
    onKeyDown: (event: React.KeyboardEvent<HTMLInputElement | HTMLTextAreaElement>) => {
      if (event.nativeEvent.isComposing || event.keyCode === 229) return;
      if (event.key === 'Enter' && !multiline) { event.preventDefault(); event.currentTarget.blur(); }
      if (event.key === 'Escape') {
        event.stopPropagation();
        setDraft(String(value));
      }
    },
  };
  return multiline ? <textarea {...props} rows={3} /> : <input {...props} inputMode={numeric ? 'decimal' : undefined} />;
}

export function Field({ label, children }: { label: string; children: ReactNode }) {
  return <label className="field"><span>{label}</span>{children}</label>;
}

export function Modal({ title, close, children }: { title: string; close: () => void; children: ReactNode }) {
  const dialog = useRef<HTMLDialogElement>(null);
  const titleId = useId();
  useLayoutEffect(() => {
    const element = dialog.current!;
    element.showModal();
    element.querySelector<HTMLElement>('[data-initial-focus]')?.focus();
    return () => element.close();
  }, []);
  return <dialog className="modal" ref={dialog} aria-labelledby={titleId} onCancel={event => { event.preventDefault(); close(); }}>
    <header className="modal-header"><h2 id={titleId}>{title}</h2><IconButton label="창 닫기" onClick={close}><X size={17} /></IconButton></header>
    {children}
  </dialog>;
}

export function safeNumber(value: string, integer = false) {
  const number = Number(value);
  if (!Number.isFinite(number) || number <= 0 || (integer && !Number.isInteger(number))) {
    throw new Error(integer ? '1 이상의 정수를 입력하세요.' : '0보다 큰 수를 입력하세요.');
  }
  return number;
}
export function safeName(value: string) {
  if (!value.trim()) throw new Error('이름을 입력하세요.');
  return value.trim();
}
export type Report = (message: string, error?: boolean) => void;
export const errorText = (error: unknown) => error instanceof Error ? error.message : String(error);
export function editable(target: EventTarget | null) {
  return target instanceof HTMLElement && Boolean(target.closest('input,textarea,select,[contenteditable=true]'));
}
