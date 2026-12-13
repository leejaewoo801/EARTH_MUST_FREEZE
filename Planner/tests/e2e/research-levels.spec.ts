import { expect, test } from '@playwright/test';
import type { Page } from '@playwright/test';
import { readFile } from 'node:fs/promises';
import { sample } from '../../src/model/sample';
import type { Project } from '../../src/model/schema';

async function openSheet(page: Page) {
  await page.getByRole('button', { name: '시트', exact: true }).click();
  await page.locator('.content-tabs').getByRole('button', { name: /^연구/ }).click();
}

async function openProject(page: Page, data: unknown) {
  const chooser = page.waitForEvent('filechooser');
  await page.getByRole('button', { name: '프로젝트 열기', exact: true }).click();
  await (await chooser).setFiles({ name: 'levels.craftplan', mimeType: 'application/json', buffer: Buffer.from(JSON.stringify(data)) });
  await expect(page.locator('.notice')).toContainText(/열었습니다|참조 문제/);
  await openSheet(page);
}

async function download(page: Page): Promise<Project> {
  const save = page.waitForEvent('download');
  await page.locator('.topbar').getByRole('button', { name: '저장', exact: true }).click();
  return JSON.parse(await readFile(await (await save).path(), 'utf8'));
}

const milestones = [
  ...sample.milestones,
  { id: 'stage1', tier: 1, subTier: 2, parentId: 'm1', name: '압연', description: '', requirements: [], prerequisites: ['m1'] },
  { id: 'stage2', tier: 2, subTier: 1, parentId: 'm2', name: '정제', description: '', requirements: [], prerequisites: ['m2'] },
];

test('기본 효과 값이 0인 연구를 열고 편집해 다시 저장한다', async ({ page }) => {
  await page.goto('/');
  const effect = { id: 'level-limit', label: '최대 레벨', unit: 'Lv.' };
  const levels = [0, 1, 2].map(level => ({ level, unlockTierId: null, requirements: [], effects: [{ type: effect.id, value: level }] }));
  await openProject(page, { ...sample, catalog: { ...sample.catalog, researchEffects: [...sample.catalog.researchEffects, effect] },
    research: [{ id: 'unlock', code: 'R1', name: '단계 해금', description: '', levels }] });
  await page.getByRole('button', { name: '단계 해금 레벨별 설정' }).click();
  const dialog = page.getByRole('dialog');
  await dialog.getByRole('button', { name: 'Lv.0', exact: true }).click();
  const input = dialog.getByLabel('최대 레벨', { exact: true });
  await expect(input).toHaveValue('0');
  await input.clear();
  const save = dialog.getByRole('button', { name: '연구 저장' });
  await save.click();
  await expect(dialog.getByRole('alert')).toContainText('Lv.0의 최대 레벨 값을 입력하세요');
  await input.fill('0');
  await save.click();
  await expect(dialog).toHaveCount(0);
  const data = await download(page);
  expect(data.research[0]?.levels).toEqual(levels);
  await openProject(page, data);
  await page.getByRole('button', { name: '단계 해금 레벨별 설정' }).click();
  await dialog.getByRole('button', { name: 'Lv.0', exact: true }).click();
  await expect(input).toHaveValue('0');
});

test('레벨별 비용, 담당 건물과 복수의 효과를 편집하고 파일에서 다시 연다', async ({ page }) => {
  await page.goto('/');
  await openProject(page, { ...sample, milestones });
  const sheet = page.locator('.data-table');
  await expect(sheet.locator('thead button')).toHaveText(['이름', '아이디', '담당 연구 건물', '최대 레벨', '연구 효과', '레벨별 설정']);
  await page.getByRole('button', { name: '연구 추가', exact: true }).click();
  const dialog = page.getByRole('dialog');
  const add = dialog.getByRole('button', { name: '레벨 추가' });
  const remove = dialog.getByRole('button', { name: '최고 레벨 삭제' });
  const effect = dialog.getByLabel('연구 효과 추가');
  const items = dialog.getByLabel('요구 아이템 추가');
  const tier = dialog.getByLabel('연구 가능 티어');
  await dialog.getByLabel('새 연구 이름').fill('정제 효율');
  await dialog.getByLabel('새 연구 아이디').fill('LAB-012');
  await dialog.getByLabel('설명').fill('복합 실험');
  await dialog.getByLabel('담당 연구 건물').selectOption('press');
  await dialog.getByLabel('적용 대상 건물 추가').selectOption('smelter');
  await dialog.getByLabel('적용 대상 건물 추가').selectOption('assembler');
  await expect(remove).toBeDisabled();
  await expect(items).toHaveCount(0);
  await expect(tier).toHaveCount(0);
  await effect.selectOption('ProductionSpeed');
  await dialog.getByLabel('생산 속도', { exact: true }).fill('100');
  await expect(effect.locator('option[value="ProductionSpeed"]')).toHaveCount(0);
  await expect(dialog.getByRole('columnheader', { name: '운송량' })).toHaveCount(0);
  await add.click();
  await expect(dialog.getByLabel('생산 속도', { exact: true })).toHaveValue('100');
  await dialog.getByLabel('생산 속도', { exact: true }).fill('125');
  await effect.selectOption('ProductionYield');
  await dialog.getByLabel('생산 수율', { exact: true }).fill('115');
  await tier.selectOption('stage1');
  await dialog.getByLabel('요구 아이템 검색').fill('철판');
  await expect(items.locator('option')).toHaveCount(2);
  await items.selectOption('plate');
  await expect(items.locator('option[value="plate"]')).toHaveCount(0);
  await items.selectOption('wire');
  await dialog.getByLabel('요구 아이템 수량').first().fill('20');
  await dialog.getByLabel('요구 아이템 수량').last().fill('6');
  await add.click();
  await expect(tier).toHaveValue('');
  await expect(dialog.getByLabel('요구 아이템 수량')).toHaveCount(0);
  await expect(dialog.getByLabel('생산 수율', { exact: true })).toHaveValue('115');
  await tier.selectOption('stage2');
  await dialog.getByLabel('생산 속도', { exact: true }).fill('150');
  await effect.selectOption('TransportCapacity');
  await dialog.getByLabel('운송량', { exact: true }).fill('120.5');
  await dialog.getByRole('button', { name: '연구 만들기' }).click();
  await expect(dialog.getByRole('alert')).toContainText('양의 정수');
  await dialog.getByLabel('운송량', { exact: true }).fill('120');
  await add.click();
  await expect(dialog.getByText('최대 Lv.3')).toBeVisible();
  await remove.click();
  await expect(dialog.getByText('최대 Lv.2')).toBeVisible();
  await expect(dialog.getByRole('row').filter({ hasText: 'Lv.1' })).toContainText('125%');
  await expect(dialog.getByRole('row').filter({ hasText: 'Lv.2' })).toContainText('120개/min');
  await dialog.getByRole('button', { name: '연구 만들기' }).click();
  await expect(sheet.getByText('생산 속도, 생산 수율, 운송량')).toBeVisible();
  await expect(sheet.getByText('Lv.2')).toBeVisible();
  await expect(sheet.getByRole('button', { name: '정제 효율 레벨별 설정' })).toBeInViewport({ ratio: 1 });
  const project = await download(page);
  const research = project.research[0]!;
  expect(research).toMatchObject({ code: 'LAB-012', description: '복합 실험', researchBuildingId: 'press', targetBuildingIds: ['smelter', 'assembler'] });
  expect(research.levels[1]?.effects).toEqual([{ type: 'ProductionSpeed', value: 1.25 }, { type: 'ProductionYield', value: 1.15 }]);
  expect(research.levels[2]?.effects.map(row => row.value)).toEqual([1.5, 1.15, 120]);
  expect(project.edges).toEqual(sample.edges);
  await openProject(page, project);
  await sheet.getByRole('button', { name: '정제 효율 레벨별 설정' }).click();
  await expect(tier).toHaveValue('stage1');
  await expect(dialog.getByLabel('요구 아이템 수량').last()).toHaveValue('6');
  await dialog.getByRole('button', { name: '요구 아이템 삭제' }).last().click();
  await dialog.getByLabel('요구 아이템 수량').fill('30');
  await dialog.getByRole('button', { name: 'Lv.2', exact: true }).click();
  await expect(tier).toHaveValue('stage2');
  await dialog.getByRole('button', { name: '조건 해제' }).click();
  await dialog.getByRole('button', { name: '운송량 삭제' }).click();
  await dialog.getByRole('button', { name: '조립기 적용 대상 삭제' }).click();
  await dialog.getByLabel('담당 연구 건물').selectOption('assembler');
  await dialog.getByRole('button', { name: '연구 저장' }).click();
  await expect(sheet.getByText('생산 속도, 생산 수율', { exact: true })).toBeVisible();
  const changed = (await download(page)).research[0]!;
  expect(changed.levels[1]?.requirements).toEqual([{ itemId: 'plate', amount: 30 }]);
  expect(changed.levels[2]?.unlockTierId).toBeNull();
  expect(changed.targetBuildingIds).toEqual(['smelter']);
  expect(changed.researchBuildingId).toBe('assembler');
  await page.getByRole('button', { name: '실행 취소', exact: true }).click();
  await expect(sheet.getByText('생산 속도, 생산 수율, 운송량')).toBeVisible();
});

test('기존 파일에서 이전된 연구를 검색, 정렬, 필터, 복사하고 아이디와 담당 건물을 바꾼다', async ({ page }) => {
  await page.goto('/');
  const legacy = { id: 'existing', code: 'DEV-2', name: '기존 연구', category: '기계', description: '다단계 복원',
    unlockTierId: 'stage1', requirements: [{ itemId: 'plate', amount: 20 }], effects: [{ type: 'ProductionSpeed', value: 1.25 }] };
  await openProject(page, { ...sample, schemaVersion: 6, milestones, research: [legacy] });
  await page.getByRole('button', { name: '행 추가', exact: true }).click();
  const dialog = page.getByRole('dialog');
  await dialog.getByLabel('새 연구 이름').fill('신규 연구');
  await dialog.getByLabel('새 연구 아이디').fill('DEV-10');
  await dialog.getByRole('button', { name: '연구 만들기' }).click();
  const sheet = page.locator('.data-table');
  const rows = sheet.locator('tbody tr');
  const old = sheet.locator('[data-row-id="existing"]');
  await expect(rows.first()).toHaveAttribute('data-row-id', 'existing');
  await old.getByLabel('담당 연구 건물').selectOption('press');
  await expect(sheet.getByLabel('분류', { exact: true })).toHaveCount(0);
  for (const query of ['생산 속도', '가공기', '철판', '다단계 복원', 'T1-2', 'DEV-2', '기계']) {
    await page.getByLabel('시트 검색').fill(query);
    await expect(rows).toHaveCount(1);
    await expect(old).toBeVisible();
  }
  await page.getByLabel('시트 검색').clear();
  await page.getByRole('button', { name: '열 필터' }).click();
  await page.getByLabel('연구 효과 필터').fill('속도');
  await expect(rows).toHaveCount(1);
  await page.getByLabel('연구 효과 필터').clear();
  await expect(rows).toHaveCount(2);
  await sheet.getByRole('button', { name: '최대 레벨' }).click();
  const first = await rows.first().getAttribute('data-row-id');
  await sheet.getByRole('button', { name: '최대 레벨' }).click();
  await expect(rows.first()).not.toHaveAttribute('data-row-id', first!);
  await old.getByLabel('연구 아이디').fill('DEV-30');
  await old.getByLabel('연구 아이디').press('Enter');
  await old.getByRole('button', { name: /레벨별 설정/ }).click();
  await expect(dialog.getByLabel('연구 아이디')).toHaveValue('DEV-30');
  await expect(dialog.getByLabel('요구 아이템 수량')).toHaveValue('20');
  await expect(dialog.getByLabel('연구 가능 티어')).toHaveValue('stage1');
  await dialog.getByRole('button', { name: '최고 레벨 삭제' }).click();
  await dialog.getByRole('button', { name: '취소' }).click();
  await expect(old.getByText('Lv.1')).toBeVisible();
  await page.locator('.sheet-scroll').evaluate(element => {
    const clipboardData = new DataTransfer();
    for (const action of ['copy', 'paste']) element.dispatchEvent(new ClipboardEvent(action, { clipboardData, bubbles: true, cancelable: true }));
  });
  await expect(rows).toHaveCount(3);
  const data = await download(page);
  expect(data.research[2]?.levels).toEqual(data.research[0]?.levels);
  expect(data.research[2]?.researchBuildingId).toBe('press');
  expect(data.research[2]?.category).toBe('기계');
  expect(data.research[2]?.id).not.toBe(legacy.id);
  await old.getByLabel('기존 연구 행 선택').check();
  await page.locator('.delete-rows').click();
  await expect(rows).toHaveCount(2);
  await expect(old).toHaveCount(0);
});

test('소수 비용이 있는 구형 파일을 그대로 열고 누락 건물과 수량을 고쳐 저장한다', async ({ page }) => {
  await page.goto('/');
  const legacy = { id: 'test', code: 'T-1', name: '이전 원가', category: '공학', description: '',
    researchBuildingId: 'gone', targetBuildingIds: ['missing'], unlockTierId: 'stage1', requirements: [{ itemId: 'plate', amount: 1.5 }] };
  await openProject(page, { ...sample, schemaVersion: 6, milestones, research: [legacy] });
  await page.setViewportSize({ width: 1040, height: 720 });
  const settings = page.locator('.data-table').getByRole('button', { name: /이전 원가 레벨별 설정/ });
  await expect(settings).toBeInViewport({ ratio: 1 });
  await settings.click();
  const dialog = page.getByRole('dialog');
  await expect(dialog.getByLabel('요구 아이템 수량')).toHaveValue('1.5');
  await dialog.getByRole('button', { name: '연구 저장' }).click();
  await expect(dialog.getByRole('alert')).toContainText('양의 정수');
  await dialog.getByLabel('요구 아이템 수량').fill('2');
  await dialog.getByLabel('담당 연구 건물').selectOption('smelter');
  await dialog.getByRole('button', { name: /누락.*적용 대상 삭제/ }).click();
  await dialog.getByRole('button', { name: '연구 저장' }).click();
  await expect(dialog).toHaveCount(0);
  const updated = (await download(page)).research[0]!;
  expect(updated.researchBuildingId).toBe('smelter');
  expect(updated.targetBuildingIds).toEqual([]);
  expect(updated.levels[1]?.requirements).toEqual([{ itemId: 'plate', amount: 2 }]);
});
