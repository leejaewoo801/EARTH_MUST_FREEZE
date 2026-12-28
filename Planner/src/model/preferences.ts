import { z } from 'zod';
import type { EntityType } from './schema';

export const appViews = ['diagram', 'sheet', 'catalog', 'analysis'] as const;
export const codedTypes = ['item', 'building', 'recipe', 'research', 'mainGoal', 'subGoal'] as const satisfies readonly EntityType[];
export type CodeTemplates = Record<typeof codedTypes[number], string>;

export const defaultCodeTemplates: CodeTemplates = { item: 'item-{n}', building: 'building-{n}', recipe: 'recipe-{n}', research: 'research-{n}', mainGoal: 'MAIN-{n}', subGoal: 'SUB-{n}' };
export const defaultTheme = { toolbar: '#151e28', left: '#161e28', right: '#161e28', workspace: '#272940' };
export type Theme = typeof defaultTheme;
export const themeAreas = [
  ['toolbar', '상단 툴바'], ['left', '왼쪽 목록'], ['workspace', '가운데 작업 영역'], ['right', '오른쪽 속성'],
] as const;

export function themeSurface(value: string) {
  // 밝은 색은 색상 비율을 유지한 채 명도만 낮춰 밝은 글자가 배경에 묻히지 않게 한다.
  const rgb = [1, 3, 5].map(start => parseInt(value.slice(start, start + 2), 16));
  const brightness = Math.hypot(rgb[0]! * .46, rgb[1]! * .85, rgb[2]! * .27);
  if (brightness <= 62) return value;
  return '#' + rgb.map(channel => Math.round(channel * 62 / brightness).toString(16).padStart(2, '0')).join('');
}
const color = z.string().regex(/^#[0-9a-f]{6}$/i);
const themeSchema = z.object({
  toolbar: color.catch(defaultTheme.toolbar), left: color.catch(defaultTheme.left),
  right: color.catch(defaultTheme.right), workspace: color.catch(defaultTheme.workspace),
});
export const codeTemplateSchema = z.string().trim().refine(value => value.split('{n}').length === 2);
const preferencesSchema = z.object({
  reopenLastProject: z.boolean().catch(true),
  initialView: z.enum(appViews).catch('diagram'),
  snapNodes: z.boolean().optional().catch(undefined),
  theme: themeSchema.catch(defaultTheme),
  codeTemplates: z.object({
    item: codeTemplateSchema.catch(defaultCodeTemplates.item),
    building: codeTemplateSchema.catch(defaultCodeTemplates.building),
    recipe: codeTemplateSchema.catch(defaultCodeTemplates.recipe),
    research: codeTemplateSchema.catch(defaultCodeTemplates.research),
    mainGoal: codeTemplateSchema.catch(defaultCodeTemplates.mainGoal),
    subGoal: codeTemplateSchema.catch(defaultCodeTemplates.subGoal),
  }).catch(defaultCodeTemplates),
});

export type AppPreferences = z.infer<typeof preferencesSchema>;
export const defaultPreferences: AppPreferences = { reopenLastProject: true, initialView: 'diagram', codeTemplates: defaultCodeTemplates, theme: defaultTheme };

export function parsePreferences(value: unknown): AppPreferences {
  const result = preferencesSchema.safeParse(value);
  return result.success ? result.data : defaultPreferences;
}
