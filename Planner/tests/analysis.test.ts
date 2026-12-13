import { describe, expect, it } from 'vitest';
import { checkMilestone, materials, production, validateProject } from '../src/model/analysis';
import { sample } from '../src/model/sample';

describe('제작 경로 및 마일스톤 검증', () => {
  it('입력 슬롯을 초과한 제작법을 진단하고 계산에 사용하지 않는다', () => {
    const project = structuredClone(sample);
    project.buildings.find(building => building.id === 'smelter')!.inputSlots = 0;
    expect(validateProject(project).find(issue => issue.ref?.id === 'smelt-iron')?.message).toContain('입력 슬롯 0개를 초과');
    expect(() => materials(project, 'iron', 2)).toThrow('입력 슬롯 0개를 초과');
    expect(checkMilestone(project, 'm1', []).possible).toBe(false);
  });

  it('출력 슬롯 초과는 분석에서 안내하고 계산과 제작 가능성에 반영한다', () => {
    const project = structuredClone(sample);
    project.buildings.find(building => building.id === 'smelter')!.outputSlots = 0;
    const issue = validateProject(project).find(issue => issue.ref?.id === 'smelt-iron');
    expect(issue?.message).toContain('출력 슬롯 0개를 초과');
    expect(issue?.fix).toContain('출력 아이템 종류');
    expect(() => materials(project, 'iron', 2)).toThrow('출력 슬롯 0개를 초과');
    expect(() => production(project, 'iron', 2, 100)).toThrow('출력 슬롯 0개를 초과');
    expect(checkMilestone(project, 'm1', []).possible).toBe(false);
  });

  it('선행 조건과 해금 건물을 확인한다', () => {
    expect(checkMilestone(sample, 'm1', []).possible).toBe(true);
    expect(checkMilestone(sample, 'm2', []).reasons.join(' ')).toContain('기초 자동화');
    expect(checkMilestone(sample, 'm2', ['m1']).possible).toBe(true);
    const project = structuredClone(sample);
    project.buildings.find(building => building.id === 'assembler')!.unlockTierId = 'm2';
    expect(checkMilestone(project, 'm2', ['m1']).reasons.join(' ')).toContain('조립기 건물');
    expect(validateProject(project).some(issue => issue.ref?.id === 'm2' && issue.severity === 'error')).toBe(true);
  });

  it('기본 제작법이 막혀도 해금된 대체 제작법으로 제작 가능성을 판정한다', () => {
    const project = structuredClone(sample);
    project.recipes.find(recipe => recipe.id === 'smelt-iron')!.unlockTierId = 'm2';
    project.recipes.find(recipe => recipe.id === 'recycle')!.unlockTierId = null;
    project.items.find(item => item.id === 'scrap')!.unlockTierId = null;
    expect(checkMilestone(project, 'm1', []).possible).toBe(true);
  });

  it('제작 순환과 기본 제작법 충돌을 표시한다', () => {
    const project = structuredClone(sample);
    project.recipes.find(recipe => recipe.id === 'smelt-iron')!.inputs = [{ itemId: 'plate', amount: 1 }];
    project.recipes.filter(recipe => ['smelt-iron', 'recycle'].includes(recipe.id)).forEach(recipe => { recipe.isDefault = true; });
    project.items.find(item => item.id === 'iron')!.defaultRecipeId = null;
    expect(validateProject(project).map(issue => issue.message).join('\n')).toMatch(/순환 제작 경로/);
    expect(validateProject(project).map(issue => issue.message).join('\n')).toMatch(/기본 제작법 후보/);
    expect(() => materials(project, 'plate', 5)).toThrow('순환');
  });
});

describe('재료와 생산량 계산', () => {
  it('묶음 단위로 올림하고 원재료와 잉여 수량을 구한다', () => {
    const result = materials(sample, 'rod', 10);
    expect(result.steps.find(step => step.recipeId === 'shape')?.runs).toBe(4);
    expect(result.raw).toEqual([{ itemId: 'iron-ore', amount: 8 }]);
    expect(result.intermediate).toContainEqual({ itemId: 'iron', amount: 8 });
    expect(result.surplus).toContainEqual({ itemId: 'rod', amount: 2 });
  });

  it('한 가지 대체 제작법만 계산에 사용하고 부산물은 잉여로 기록한다', () => {
    expect(materials(sample, 'rod', 10, { iron: 'recycle' }).raw).toEqual([{ itemId: 'scrap', amount: 16 }]);
    const steel = materials(sample, 'steel', 1);
    expect(steel.surplus).toEqual(expect.arrayContaining([{ itemId: 'steel', amount: 1 }, { itemId: 'slag', amount: 1 }]));
    expect(steel.steps.find(row => row.recipeId === 'smelt-steel')?.outputs).toHaveLength(2);
  });

  it('공유 중간재 수요를 합산한 다음 한 번 올림한다', () => {
    const project = structuredClone(sample);
    project.recipes.find(row => row.id === 'smelt-iron')!.outputs[0]!.amount = 5;
    const frame = materials(project, 'frame', 1);
    expect(frame.intermediate).toContainEqual({ itemId: 'iron', amount: 8 });
    expect(frame.steps.find(step => step.recipeId === 'smelt-iron')?.runs).toBe(2);
  });

  it('가동률과 설비 수로 병목을 확인하고 복수 출력은 중단한다', () => {
    const result = production(sample, 'rod', 45, 50, {}, { shape: 1 });
    expect(result.steps.find(step => step.recipeId === 'shape')).toMatchObject({ buildings: 2, capacity: 7.5, bottleneck: true });
    expect(result.raw).toContainEqual({ itemId: 'iron-ore', amount: 30 });
    expect(() => production(sample, 'steel', 10, 100)).toThrow('부산물');
  });
});
