import { expect, test } from '@playwright/test';

test('아이디 형식을 저장하고 다시 열면 새 시트 행에 사용하며 중복 번호를 건너뛴다', async ({ page }) => {
  await page.goto('/');
  const toolbar = page.locator('.topbar');
  await toolbar.getByRole('button', { name: '설정', exact: true }).click();
  const preferences = page.getByRole('dialog', { name: '설정' });
  await expect(preferences.getByText(/버전/)).toBeVisible();
  const itemFormat = preferences.getByLabel('아이템 아이디 형식');
  await itemFormat.fill('자재');
  await preferences.getByRole('button', { name: '설정 저장' }).click();
  await expect(preferences.getByRole('alert')).toContainText('{n}');
  await itemFormat.fill('자재-{n}');
  await preferences.getByLabel('건물 아이디 형식').fill('설비-{n}');
  await preferences.getByLabel('제작법 아이디 형식').fill('제조-{n}');
  await preferences.getByLabel('시작 탭').selectOption('sheet');
  await preferences.getByRole('button', { name: '설정 저장' }).click();
  await expect(page.locator('.notice')).toContainText('설정을 저장했습니다');
  await expect(page.locator('.statusbar')).toContainText('편집 준비');
  await page.reload();
  await expect(page.getByRole('heading', { name: '데이터 시트' })).toBeVisible();

  const createItem = page.getByRole('dialog', { name: '새 아이템' });
  const createItemCode = createItem.getByLabel('새 아이템 아이디');
  await page.getByRole('button', { name: '행 추가' }).click();
  await expect(createItemCode).toHaveValue('자재-1');
  await createItem.getByLabel('새 아이템 이름').fill('맞춤 자재');
  await createItem.getByRole('button', { name: '아이템 만들기' }).click();
  await page.getByRole('button', { name: '행 추가' }).click();
  await expect(createItemCode).toHaveValue('자재-2');
  await createItem.getByRole('button', { name: '취소' }).click();
  await expect(page.locator('.data-table input[value="자재-2"]')).toHaveCount(0);

  await page.locator('.content-tabs').getByRole('button', { name: /^건물/ }).click();
  await page.getByRole('button', { name: '건물 추가' }).click();
  await expect(page.getByLabel('새 건물 아이디')).toHaveValue('설비-1');
  await page.keyboard.press('Escape');
  await expect(page.getByRole('dialog')).toHaveCount(0);
  await page.locator('.content-tabs').getByRole('button', { name: /^제작법/ }).click();
  await page.getByRole('button', { name: '행 추가' }).click();
  await expect(page.getByLabel('새 제작법 아이디')).toHaveValue('제조-1');
  await page.keyboard.press('Escape');

  await toolbar.getByRole('button', { name: '설정', exact: true }).click();
  await preferences.getByRole('button', { name: '기본값 복원' }).click();
  await expect(itemFormat).toHaveValue('item-{n}');
  await preferences.getByRole('button', { name: '취소' }).click();
  await toolbar.getByRole('button', { name: '설정', exact: true }).click();
  await expect(itemFormat).toHaveValue('자재-{n}');
  await preferences.getByRole('button', { name: '기본값 복원' }).click();
  await preferences.getByRole('button', { name: '설정 저장' }).click();
  await page.getByRole('button', { name: '행 추가' }).click();
  await expect(page.getByLabel('새 제작법 아이디')).toHaveValue('recipe-1');
});

test('새 아이템을 등록하고 선택 목록에서 해금 재료와 선행 조건을 설정한다', async ({ page }) => {
  await page.goto('/');
  await page.getByRole('textbox', { name: '프로젝트 검색' }).fill('철광석');
  await page.getByRole('button', { name: '새 아이템', exact: true }).click();
  const item = page.getByRole('dialog', { name: '새 아이템' });
  await item.getByLabel('새 아이템 이름').fill('실험 재료');
  await item.getByLabel('새 아이템 아이디').fill('coal');
  await item.getByLabel('분류').selectOption('부품');
  await expect(item.getByLabel('해금 티어')).toBeDisabled();
  await expect(item.getByLabel('해금 티어')).toHaveAttribute('title', /소규모 마일스톤을 추가/);
  await item.getByLabel('태그').fill('실험, 기초');
  await item.getByLabel('직접 획득 가능').uncheck();
  await item.getByLabel('설명').fill('재료 설명');
  await item.getByRole('button', { name: '아이템 만들기' }).click();
  await expect(item.getByRole('alert')).toContainText('이미 사용 중인 아이디');
  await item.getByLabel('새 아이템 아이디').fill('lab-item');
  await item.getByRole('button', { name: '아이템 만들기' }).click();
  await expect(page.getByRole('textbox', { name: '프로젝트 검색' })).toHaveValue('');
  const itemRow = page.locator('.data-table tr').filter({ has: page.locator('input[value="lab-item"]') });
  await expect(itemRow.getByLabel('분류')).toHaveValue('부품');
  await expect(itemRow.getByLabel('해금 티어')).toHaveValue('');
  await expect(page.locator('.data-table').getByRole('columnheader', { name: '태그' })).toHaveCount(0);
  await expect(itemRow.getByLabel('태그')).toHaveCount(0);
  await expect(page.locator('.properties').getByLabel('태그')).toHaveValue('실험, 기초');
  await expect(itemRow.getByLabel('직접 획득')).not.toBeChecked();
  await expect(itemRow.getByLabel('설명')).toHaveValue('재료 설명');

  await page.getByRole('button', { name: '선택 목록', exact: true }).click();
  await page.locator('.content-tabs').getByRole('button', { name: '해금 티어' }).click();
  await page.getByLabel('새 해금 티어 이름').fill('실험 완료');
  await page.getByLabel('새 해금 티어 번호').fill('3');
  await page.getByLabel('필요 아이템 추가').selectOption({ label: '실험 재료' });
  await page.getByLabel('필요 아이템 수량').fill('4');
  await page.getByRole('button', { name: '티어 추가' }).click();
  await page.getByRole('button', { name: '실험 완료', exact: true }).click();
  const props = page.locator('.properties');
  await expect(props.getByLabel('티어', { exact: true })).toHaveValue('3');
  await expect(props.getByLabel('목표 아이템 수량')).toHaveValue('4');
  await props.getByLabel('선행 마일스톤 추가').selectOption('m1');
  await expect(props.locator('.reference-row')).toContainText('기초 자동화');
  await props.getByLabel('티어', { exact: true }).fill('4');
  await props.getByLabel('티어', { exact: true }).press('Enter');
  await expect(page.locator('.tier-table tr[aria-current=true]')).toContainText('T4');
  await expect(page.locator('.tier-table tr[aria-current=true]')).toContainText('실험 재료 × 4');
});

test('이름을 비운 제작법은 첫 출력 아이템 이름으로 만들고 이후 이름을 편집한다', async ({ page }) => {
  await page.goto('/');
  await page.getByRole('button', { name: '시트', exact: true }).click();
  await page.locator('.content-tabs').getByRole('button', { name: /^제작법/ }).click();
  await page.getByRole('button', { name: '행 추가' }).click();
  const recipe = page.getByRole('dialog', { name: '새 제작법' });
  const submit = recipe.getByRole('button', { name: '제작법 만들기' });
  await submit.click();
  await expect(recipe.getByRole('alert')).toContainText('출력 결과물을 추가하세요');
  await recipe.getByLabel('제작 시간 (초)').fill('2.5');
  await recipe.getByLabel('제작 건물').selectOption('smelter');
  await recipe.getByLabel('입력 재료 추가').selectOption('iron-ore');
  await recipe.getByLabel('입력 재료 수량').fill('3');
  await recipe.getByLabel('출력 결과물 추가').selectOption('iron');
  await recipe.getByLabel('출력 결과물 추가').selectOption('coal');
  await expect(recipe.getByLabel('새 제작법 이름')).toHaveAttribute('placeholder', '철 주괴');
  await submit.click();
  const row = page.locator('.data-table tr').filter({ has: page.locator('input[value="recipe-1"]') });
  const name = row.getByLabel('제작법 이름');
  await expect(name).toHaveValue('철 주괴');
  await expect(row.getByLabel('입력 재료')).toHaveValue('철광석 × 3');
  await expect(row.getByLabel('출력 결과물')).toHaveValue('철 주괴 × 1 | 석탄 × 1');
  await expect(row.getByLabel('제작 시간(초)')).toHaveValue('2.5');
  await name.fill('시험용 제련');
  await name.press('Enter');
  await expect(name).toHaveValue('시험용 제련');

  await page.getByRole('button', { name: '행 추가' }).click();
  await recipe.getByLabel('새 제작법 이름').fill('별도 이름');
  await recipe.getByLabel('출력 결과물 추가').selectOption('iron');
  await submit.click();
  await expect(page.locator('.data-table input[value="별도 이름"]')).toBeVisible();

  await page.locator('.sheet-scroll').evaluate(element => {
    const clipboardData = new DataTransfer();
    clipboardData.setData('text/plain', '이름\t출력 결과물\n\tcopper × 1');
    element.dispatchEvent(new ClipboardEvent('paste', { clipboardData, bubbles: true, cancelable: true }));
  });
  const pasted = page.locator('.data-table tr').filter({ has: page.locator('input[value="recipe-3"]') });
  await expect(pasted.getByLabel('제작법 이름')).toHaveValue('구리 주괴');
});

test('성공과 오류 알림이 각각 표시된 시점부터 5초 후에 닫힌다', async ({ page }) => {
  await page.clock.install();
  await page.goto('/');
  await page.clock.pauseAt(new Date(Date.now() + 1000));
  await page.getByText('파일', { exact: true }).click();
  await page.getByRole('button', { name: '샘플 프로젝트 열기' }).click();
  const notice = page.locator('.notice');
  await expect(notice).toContainText('샘플 프로젝트를 열었습니다');
  await page.clock.fastForward(4999);
  await expect(notice).toBeVisible();
  await page.clock.fastForward(1);
  await expect(notice).toHaveCount(0);

  await page.getByRole('button', { name: '시트', exact: true }).click();
  const code = page.locator('[data-row-id="iron"]').getByLabel('아이템 아이디');
  await code.fill('coal');
  await code.press('Enter');
  await expect(notice).toContainText('이미 사용 중인 아이디');
  await page.clock.fastForward(4999);
  await expect(notice).toBeVisible();
  await page.clock.fastForward(1);
  await expect(notice).toHaveCount(0);
});
