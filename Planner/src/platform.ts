import { invoke, isTauri } from '@tauri-apps/api/core';
import { ask, open, save } from '@tauri-apps/plugin-dialog';
import { deserialize, serialize } from './model/schema';
import type { Project } from './model/schema';
import { defaultPreferences, parsePreferences } from './model/preferences';
import type { AppPreferences } from './model/preferences';

export const native = isTauri();
const recentKey = 'planner.recent.v1';
const recoveryKey = 'planner.recovery.v1';
const preferencesKey = 'planner.preferences.v1';
const extensions = { project: ['craftplan', 'json', 'bak'], csv: ['csv'], json: ['json'] };
const fileLabels = { project: '플래너 프로젝트', csv: 'CSV', json: 'JSON' };
type Format = keyof typeof extensions;
export type LocalFile = { path: string | null; contents: string };

export function readPreferences(): AppPreferences {
  try { return parsePreferences(JSON.parse(localStorage.getItem(preferencesKey) ?? 'null')); }
  catch { return defaultPreferences; }
}

export function writePreferences(preferences: AppPreferences) {
  localStorage.setItem(preferencesKey, JSON.stringify(preferences));
}

export function recentProjects(): string[] {
  try {
    const stored: unknown = JSON.parse(localStorage.getItem(recentKey) ?? '[]');
    return Array.isArray(stored) ? stored.filter(path => typeof path === 'string').slice(0, 8) : [];
  } catch { return []; }
}

export function recordProject(path: string) {
  localStorage.setItem(recentKey, JSON.stringify([path, ...recentProjects().filter(previous => previous !== path)].slice(0, 8)));
}

export const basename = (path: string) => path.split(/[\\/]/).at(-1) ?? path;
export const readPath = (path: string) => invoke<string>('read_local', { path });

export async function pickFiles(format: Format, multiple = false): Promise<LocalFile[]> {
  if (native) {
    const result = await open({ multiple, filters: [{ name: fileLabels[format], extensions: extensions[format] }] });
    if (!result) return [];
    const paths = Array.isArray(result) ? result : [result];
    return Promise.all(paths.map(async path => ({ path, contents: await readPath(path) })));
  }
  return new Promise((resolve, reject) => {
    const input = document.createElement('input');
    input.type = 'file';
    input.multiple = multiple;
    input.accept = extensions[format].map(extension => `.${extension}`).join(',');
    input.onchange = () => Promise.all(Array.from(input.files ?? [], async file => ({ path: null, contents: await file.text() }))).then(resolve, reject);
    input.oncancel = () => resolve([]);
    input.click();
  });
}

export async function writeFile(contents: string, name: string, format: Format, existing: string | null = null) {
  if (native) {
    const path = existing ?? await save({ defaultPath: name, filters: [{ name: fileLabels[format], extensions: [extensions[format][0]!] }] });
    if (!path) return { done: false, path: null };
    await invoke('write_local', { path, contents, backup: format === 'project' });
    return { done: true, path };
  }
  const url = URL.createObjectURL(new Blob([contents], { type: format === 'csv' ? 'text/csv;charset=utf-8' : 'application/json' }));
  const link = document.createElement('a');
  link.href = url;
  link.download = name;
  link.click();
  setTimeout(() => URL.revokeObjectURL(url), 1500);
  return { done: true, path: null };
}

export function confirmAction(question: string): Promise<boolean> {
  return native ? ask(question, { title: '제작 의존성 플래너', kind: 'warning' }) : Promise.resolve(window.confirm(question));
}

export async function writeRecovery(project: Project | null) {
  if (native) await invoke('recovery', { contents: project ? serialize(project) : null, clear: !project });
  else if (project) localStorage.setItem(recoveryKey, serialize(project));
  else localStorage.removeItem(recoveryKey);
}

export async function readRecovery() {
  const contents = native ? await invoke<string | null>('recovery', { contents: null, clear: false }) : localStorage.getItem(recoveryKey);
  return contents ? deserialize(contents) : null;
}
