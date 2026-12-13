import { expect, test } from '@playwright/test';
import { sample } from '../../src/model/sample';

test.beforeEach(async ({ page }) => {
  await page.goto('/');
  await page.getByRole('button', { name: '선택 목록', exact: true }).click();
  await page.locator('.content-tabs').getByRole('button', { name: '해금 티어' }).click();
});

test('이름과 필요 아이템 여러 개를 지정해 티어를 만들고 우측 속성에서 확인한다', async ({ page }) => {
  const form = page.locator('.tier-form');
  await form.getByLabel('새 해금 티어 이름').fill('건설 자동화');
  const add = form.getByLabel('필요 아이템 추가');
  await add.selectOption('iron');
  await expect(add.locator('option[value="iron"]')).toHaveCount(0);
  await add.selectOption('copper');
  const amounts = form.getByLabel('필요 아이템 수량');
  await amounts.first().fill('16');
  await amounts.last().fill('0');
  await form.getByRole('button', { name: '티어 추가' }).click();
  await expect(form.getByRole('alert')).toContainText('0보다 큰 수');
  const row = page.getByRole('row').filter({ hasText: '건설 자동화' });
  await expect(row).toHaveCount(0);
  await amounts.last().fill('3.5');
  await form.getByRole('button', { name: '티어 추가' }).click();
  await expect(row).toContainText('T3');
  await expect(row).toContainText('철 주괴 × 16');
  await expect(row).toContainText('구리 주괴 × 3.5');
  await expect(amounts).toHaveCount(0);
  await page.getByRole('button', { name: '속성 패널 표시' }).click();
  await row.getByRole('button', { name: '건설 자동화', exact: true }).click();
  const milestone = page.locator('.properties');
  await expect(milestone.getByLabel('속성 이름')).toHaveValue('건설 자동화');
  await expect(milestone.getByLabel('목표 아이템 수량').first()).toHaveValue('16');
  await expect(milestone.getByLabel('목표 아이템 수량').last()).toHaveValue('3.5');
});

test('기존 티어를 편집하고 취소, 실행 취소, 선택 목록과 분석 연동을 확인한다', async ({ page }) => {
  const edit = page.getByRole('button', { name: 'T1 · 기초 자동화 편집' });
  const dialog = page.getByRole('dialog', { name: 'T1 해금 티어 편집' });
  await edit.click();
  const name = dialog.getByLabel('해금 티어 이름');
  await expect(name).toHaveValue('기초 자동화');
  await name.fill('임시 이름');
  await dialog.getByRole('button', { name: '취소' }).click();
  await edit.click();
  await expect(name).toHaveValue('기초 자동화');
  await name.fill('기초 제조');
  const amounts = dialog.getByLabel('필요 아이템 수량');
  await expect(amounts.first()).toHaveValue('12');
  await dialog.getByRole('button', { name: '필요 아이템 삭제' }).last().click();
  await amounts.first().fill('24');
  await dialog.getByLabel('필요 아이템 추가').selectOption('iron');
  await amounts.last().fill('7');
  await dialog.getByRole('button', { name: '해금 티어 저장' }).click();
  const row = page.getByRole('row').filter({ hasText: '기초 제조' });
  await expect(row).toContainText('철판 × 24');
  await expect(row).toContainText('철 주괴 × 7');
  await expect(row).not.toContainText('구리선');
  await page.getByRole('button', { name: '실행 취소' }).click();
  await expect(page.getByRole('row').filter({ hasText: '기초 자동화' })).toContainText('구리선 × 20');
  await page.getByRole('button', { name: '다시 실행' }).click();
  await expect(row).toBeVisible();
  await page.getByRole('button', { name: '시트', exact: true }).click();
  const unlock = page.locator('[data-row-id="steel"]').getByLabel('해금 티어');
  await expect(unlock).toHaveValue('m1');
  await expect(unlock.locator('option:checked')).toHaveText('T1 · 기초 제조');
  await page.getByRole('button', { name: '분석', exact: true }).click();
  await page.getByLabel('목표 마일스톤').selectOption({ label: 'T1 · 기초 제조' });
  await page.getByRole('button', { name: '검사', exact: true }).click();
  await expect(page.locator('.calculation-details tbody tr')).toHaveText([/철판.*24.*가능/, /철 주괴.*7.*가능/]);
});

test('T0의 이름을 바꾸면 해금 선택란과 필터에도 표시한다', async ({ page }) => {
  await page.getByRole('button', { name: 'T0 · 초기 해금 편집' }).click();
  const dialog = page.getByRole('dialog', { name: 'T0 해금 티어 편집' });
  await expect(dialog.getByLabel('필요 아이템 추가')).toHaveCount(0);
  await dialog.getByLabel('해금 티어 이름').fill('착륙 직후');
  await dialog.getByRole('button', { name: '해금 티어 저장' }).click();
  await expect(page.locator('.properties').getByLabel('해금 티어').locator('option:checked')).toHaveText('착륙 직후 · T0');
  await page.getByLabel('티어 필터 모드').selectOption('through');
  await expect(page.getByLabel('필터 티어').locator('option:checked')).toHaveText('T0 · 착륙 직후');
});

test('분석의 마일스톤 오류를 열면 선택 목록에서 해당 하위 티어를 펼쳐 편집한다', async ({ page }) => {
  await page.getByRole('button', { name: '초기 해금', exact: true }).click();
  await page.getByRole('button', { name: '소규모 마일스톤 추가' }).click();
  const form = page.getByRole('dialog');
  await form.getByLabel('소규모 마일스톤 이름').fill('조기 강철 가공');
  await form.getByLabel('필요 아이템 추가').selectOption('steel');
  await form.getByRole('button', { name: '마일스톤 추가' }).click();
  await page.getByRole('button', { name: '분석', exact: true }).click();
  await page.locator('.validation-issue').filter({ hasText: '조기 강철 가공' }).getByRole('button', { name: '열기' }).click();
  const current = page.locator('.tier-table tr[aria-current=true]');
  await expect(current).toContainText('조기 강철 가공');
  const props = page.locator('.properties');
  await expect(props.getByLabel('속성 이름')).toHaveValue('조기 강철 가공');
  await props.getByRole('button', { name: '목표 아이템 삭제' }).click();
  await expect(current).toContainText('티어 진입 시 자동 해금');
  await page.getByRole('button', { name: '초기 해금', exact: true }).click();
  await expect(current).toHaveCount(0);
  await page.getByRole('button', { name: '시트', exact: true }).click();
  await expect(page.locator('.content-tabs').getByRole('button', { name: /^마일스톤/ })).toHaveCount(0);
  await expect(page.locator('.data-table').getByLabel('아이템 이름').first()).toBeVisible();
});

test('기존 상위 티어 지정은 보존하고 모든 해금 목록에는 하위 티어만 번호순으로 표시한다', async ({ page }) => {
  const project = structuredClone(sample);
  const base = { description: '', requirements: [], prerequisites: [] };
  project.milestones.push(
    { ...base, id: 'm10', tier: 10, name: '마지막 단계' },
    { ...base, id: 's10', tier: 10, parentId: 'm10', prerequisites: ['m10'], subTier: 1, name: '가공' },
    { ...base, id: 's110', tier: 1, parentId: 'm1', prerequisites: ['m1'], subTier: 10, name: '나무' },
    { ...base, id: 's2', tier: 2, parentId: 'm2', prerequisites: ['m2'], subTier: 1, name: '강철' },
    { ...base, id: 's0', tier: 0, subTier: 1, name: '첫걸음' },
    { ...base, id: 's12', tier: 1, parentId: 'm1', prerequisites: ['m1'], subTier: 2, name: '자동화' },
  );
  const chooser = page.waitForEvent('filechooser');
  await page.getByRole('button', { name: '프로젝트 열기', exact: true }).click();
  await (await chooser).setFiles({
    name: 'subtiers.craftplan', mimeType: 'application/json', buffer: Buffer.from(JSON.stringify(project)),
  });
  await expect(page.locator('.notice')).toContainText('열었습니다');
  await page.getByRole('button', { name: '시트', exact: true }).click();
  const expected = ['T0-1 · 첫걸음', 'T1-2 · 자동화', 'T1-10 · 나무', 'T2-1 · 강철', 'T10-1 · 가공'];
  const steel = page.locator('[data-row-id="steel"]').getByLabel('해금 티어');
  await expect(steel).toHaveValue('m1');
  await expect(steel.locator('option:checked')).toHaveAttribute('hidden', '');
  await expect(steel.locator('option:not([hidden])')).toHaveText(expected);
  await steel.selectOption('s12');
  await expect(steel.locator('option')).toHaveText(expected);
  await page.locator('[data-row-id="steel"]').getByLabel('아이템 이름').click();
  const props = page.locator('.properties').getByLabel('해금 티어');
  await expect(props).toHaveValue('s12');
  await expect(props.locator('option')).toHaveText(expected);
  await props.selectOption('s0');
  await expect(steel).toHaveValue('s0');
  await page.getByRole('button', { name: '행 추가' }).click();
  const form = page.getByRole('dialog', { name: '새 아이템' });
  await expect(form.getByLabel('해금 티어').locator('option:not([hidden])')).toHaveText(expected);
  await form.getByLabel('해금 티어').selectOption('s110');
  await form.getByLabel('새 아이템 이름').fill('하위 티어 재료');
  await form.getByRole('button', { name: '아이템 만들기' }).click();
  await expect(page.locator('.data-table tr.active').getByLabel('해금 티어')).toHaveValue('s110');
  for (const name of [/^제작법/, /^건물/]) {
    await page.locator('.content-tabs').getByRole('button', { name }).click();
    await expect(page.locator('.data-table').getByLabel('해금 티어').first().locator('option:not([hidden])')).toHaveText(expected);
  }
});
