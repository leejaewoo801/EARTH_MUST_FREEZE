import { expect, test } from '@playwright/test';
import type { Page } from '@playwright/test';
import { sample } from '../../src/model/sample';

async function setupNativeFiles(page: Page, recent: string[], files: Record<string, string>) {
  await page.addInitScript(({ recent, files }) => {
    const recentKey = 'planner.recent.v1';
    if (localStorage.getItem(recentKey) === null) localStorage.setItem(recentKey, JSON.stringify(recent));
    Object.defineProperties(window, {
      isTauri: { value: true },
      __TAURI_INTERNALS__: { value: {
        metadata: { currentWindow: { label: 'main' } },
        transformCallback: () => 1,
        invoke: async (command: string, args: { path?: string } = {}) => {
          if (command === 'read_local') {
            const contents = files[args.path ?? ''];
            if (contents === undefined) throw new Error('파일이 없습니다.');
            return contents;
          }
          if (command === 'recovery') return null;
          if (command === 'plugin:event|listen') return 1;
          throw new Error(`예상하지 못한 요청 (${command})`);
        },
      } },
    });
  }, { recent, files });
}

test('시작할 때 최근 파일을 열고 이후에 연 파일을 다음 시작에 이어서 연다', async ({ page }) => {
  const first = String.raw`C:\파일\처음.craftplan`;
  const second = String.raw`C:\파일\다음.craftplan`;
  await setupNativeFiles(page, [first, second], {
    [first]: JSON.stringify({ ...sample, name: '처음 작업' }),
    [second]: JSON.stringify({ ...sample, name: '다음 작업' }),
  });
  await page.goto('/');
  const name = page.getByRole('textbox', { name: '프로젝트 이름' });
  await expect(name).toHaveValue('처음 작업');
  await expect(page.locator('.statusbar')).toContainText('처음.craftplan');
  await page.getByText('파일', { exact: true }).click();
  await page.getByRole('button', { name: '다음.craftplan', exact: true }).click();
  await expect(name).toHaveValue('다음 작업');
  await page.reload();
  await expect(name).toHaveValue('다음 작업');
  await expect(page.locator('.statusbar')).toContainText('다음.craftplan');
  await expect(page.getByRole('button', { name: '실행 취소' })).toBeDisabled();
});

test('마지막 파일을 읽을 수 없으면 이유를 알리고 샘플에서 편집을 시작한다', async ({ page }) => {
  await setupNativeFiles(page, [String.raw`C:\파일\이동한 프로젝트.craftplan`], {});
  await page.goto('/');
  await expect(page.getByRole('textbox', { name: '프로젝트 이름' })).toHaveValue(sample.name);
  await expect(page.getByRole('alert')).toContainText('이동한 프로젝트.craftplan');
  await expect(page.getByRole('alert')).toContainText('파일이 없습니다.');
  await expect(page.getByRole('button', { name: '프로젝트 열기', exact: true })).toBeEnabled();
});

test('설정한 시작 탭에서 최근 파일을 열고 자동 열기를 끄면 샘플을 표시한다', async ({ page }) => {
  const last = String.raw`C:\파일\최근.craftplan`;
  await setupNativeFiles(page, [last], { [last]: JSON.stringify({ ...sample, name: '최근 작업' }) });
  await page.goto('/');
  const name = page.getByRole('textbox', { name: '프로젝트 이름' });
  await expect(name).toHaveValue('최근 작업');
  await page.getByRole('button', { name: '설정', exact: true }).click();
  await page.getByLabel('시작 탭').selectOption('sheet');
  await page.getByRole('button', { name: '설정 저장' }).click();
  await page.reload();
  await expect(name).toHaveValue('최근 작업');
  await expect(page.getByRole('heading', { name: '데이터 시트' })).toBeVisible();
  await page.getByRole('button', { name: '설정', exact: true }).click();
  await page.getByLabel('시작할 때 마지막 프로젝트 열기').uncheck();
  await page.getByRole('button', { name: '설정 저장' }).click();
  await page.reload();
  await expect(name).toHaveValue(sample.name);
  await expect(page.getByRole('heading', { name: '데이터 시트' })).toBeVisible();
});
