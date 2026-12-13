import { expect, test } from '@playwright/test';
import type { Locator, Page } from '@playwright/test';
import { sample } from '../../src/model/sample';

const canvas = (page: Page) => page.locator('.react-flow__pane');
const nodes = (page: Page) => page.locator('.react-flow__node');
const node = (page: Page, id: string) => nodes(page).and(page.locator(`[data-id="${id}"]`));
const namedNodes = (page: Page, name: string) => nodes(page).filter({ has: page.getByText(name, { exact: true }) });

async function emptyPoint(page: Page) {
  return canvas(page).evaluate(pane => {
    const rect = pane.getBoundingClientRect();
    const handles = [...pane.querySelectorAll('.react-flow__handle')].map(handle => handle.getBoundingClientRect());
    for (const y of [.48, .64, .38, .76]) for (const x of [.51, .33, .68, .22, .80]) {
      const point = { x: Math.round(rect.width * x), y: Math.round(rect.height * y) };
      const screen = { x: rect.left + point.x, y: rect.top + point.y };
      if (document.elementFromPoint(screen.x, screen.y) === pane && handles.every(handle =>
        Math.hypot(screen.x - handle.left - handle.width / 2, screen.y - handle.top - handle.height / 2) > 30)) return point;
    }
    throw new Error('다이어그램에서 빈 지점을 찾을 수 없습니다.');
  });
}

async function dragOutputToBackground(page: Page, source: Locator, label = '출력 연결점') {
  const handle = await source.getByLabel(label).boundingBox();
  const board = await canvas(page).boundingBox();
  if (!handle || !board) throw new Error('출력 연결점 또는 다이어그램을 찾을 수 없습니다.');
  const point = await emptyPoint(page);
  await page.mouse.move(handle.x + handle.width / 2, handle.y + handle.height / 2);
  await page.mouse.down();
  await page.mouse.move(board.x + point.x, board.y + point.y, { steps: 12 });
  await page.mouse.up();
}

async function expectConnection(page: Page, source: string, target: Locator) {
  const id = await target.getAttribute('data-id');
  await expect(page.getByRole('group', { name: `Edge from ${source} to ${id}`, exact: true })).toBeAttached();
}

async function dragConnection(page: Page, from: Locator, to: Locator) {
  const source = (await from.boundingBox())!;
  const target = (await to.boundingBox())!;
  await page.mouse.move(source.x + source.width / 2, source.y + source.height / 2);
  await page.mouse.down();
  await page.mouse.move(target.x + target.width / 2, target.y + target.height / 2, { steps: 12 });
  await page.mouse.up();
}

test('왼쪽 목록에서 아이템과 건물을 배치하고 제작법은 시트에서 연다', async ({ page }) => {
  await page.goto('/');
  const inventoryTabs = page.getByRole('group', { name: '왼쪽 목록 종류' });
  const list = page.locator('.inventory');
  await expect(list).toHaveAccessibleName('아이템 목록');
  await list.getByRole('button', { name: '철 주괴 T0', exact: true }).dragTo(canvas(page), { targetPosition: await emptyPoint(page) });
  await expect(namedNodes(page, '철 주괴')).toHaveCount(2);
  await inventoryTabs.getByRole('button', { name: '제작법' }).click();
  const recipe = list.getByRole('button', { name: /^철 제련/ });
  await expect(recipe).toHaveAttribute('draggable', 'false');
  await recipe.dblclick();
  await expect(page.getByRole('heading', { name: '데이터 시트' })).toBeVisible();
  await page.getByRole('button', { name: '다이어그램', exact: true }).click();
  await inventoryTabs.getByRole('button', { name: '건물' }).click();
  await expect(list).toHaveAccessibleName('건물 목록');
  await list.getByRole('button', { name: /^조립기/ }).dragTo(canvas(page), { targetPosition: await emptyPoint(page) });
  await expect(namedNodes(page, '조립기')).toHaveCount(2);
  await expect(page.locator('.entity-node.recipe')).toHaveCount(0);
  await expect(page.locator('.properties').getByLabel('출력 슬롯')).toHaveValue('3');
});

test('배경 우클릭에서 기존 아이템을 배치하고 더블 클릭과 노드 추가에서 종류를 먼저 고른다', async ({ page }) => {
  await page.goto('/');
  const menu = page.getByRole('menu', { name: '다이어그램 편집 메뉴' });
  await canvas(page).click({ button: 'right', position: await emptyPoint(page) });
  await menu.getByRole('menuitem', { name: '기존 아이템 노드 추가' }).click();
  const item = page.getByRole('combobox', { name: '추가할 아이템' });
  await item.fill('기계 프레임');
  await page.getByRole('option', { name: '기계 프레임', exact: true }).click();
  await expect(namedNodes(page, '기계 프레임')).toHaveCount(1);
  await canvas(page).dblclick({ position: await emptyPoint(page) });
  const type = page.getByRole('group', { name: '추가할 노드 종류' });
  await type.getByRole('button', { name: '건물' }).click();
  const search = page.getByRole('combobox', { name: '추가할 건물' });
  await search.fill('조립');
  await search.press('Enter');
  await expect(namedNodes(page, '조립기')).toHaveCount(2);

  await page.getByRole('button', { name: '노드 추가' }).click();
  await type.getByRole('button', { name: '건물' }).click();
  await search.fill('시험 건물');
  await search.press('Enter');
  const form = page.getByRole('dialog', { name: '새 건물' });
  await expect(form.getByLabel('새 건물 이름')).toHaveValue('시험 건물');
  await form.getByLabel('새 건물 입력 슬롯').fill('0');
  await form.getByLabel('새 건물 출력 슬롯').fill('5');
  await form.getByRole('button', { name: '건물 만들기' }).click();
  const placed = namedNodes(page, '시험 건물');
  await expect(placed.locator('.react-flow__handle.target')).toHaveCount(0);
  await expect(placed.locator('.react-flow__handle.source')).toHaveCount(5);
  await expect(placed.getByLabel('출력 슬롯 1')).toHaveAttribute('aria-disabled', 'true');
});

test('입력 슬롯이 없는 건물에서 무재료 제작법의 결과를 높은 번호의 슬롯으로 연결한다', async ({ page }) => {
  const project = structuredClone(sample);
  project.name = '대형 슬롯 채굴기';
  const base = project.buildings[0]!;
  project.buildings.push(
    { ...base, id: 'extractor', code: 'extractor', name: '채굴기', inputSlots: 0, outputSlots: 1_000_000 },
    { ...base, id: 'receiver', code: 'receiver', name: '시험 반입기', inputSlots: 18, outputSlots: 0 },
  );
  project.recipes.push({ ...project.recipes[0]!, id: 'extraction', code: 'extraction', buildingId: 'extractor',
    name: '철광석 채굴', inputs: [], outputs: [{ itemId: 'iron-ore', amount: 1 }] });
  project.nodes = [
    { id: 'extractor-node', entityType: 'building', referencedEntityId: 'extractor', position: { x: 0, y: 0 }, displaySettings: {} },
    { id: 'ore-node', entityType: 'item', referencedEntityId: 'iron-ore', position: { x: 420, y: 220 }, displaySettings: {} },
    { id: 'receiver-node', entityType: 'building', referencedEntityId: 'receiver', position: { x: 800, y: 160 }, displaySettings: {} },
  ];
  project.edges = [];
  await page.goto('/');
  const chooser = page.waitForEvent('filechooser');
  await page.getByRole('button', { name: '프로젝트 열기', exact: true }).click();
  await (await chooser).setFiles({ name: 'slots.craftplan', mimeType: 'application/json', buffer: Buffer.from(JSON.stringify(project)) });

  const extractor = node(page, 'extractor-node');
  const receiver = node(page, 'receiver-node');
  const ore = node(page, 'ore-node');
  await expect(extractor.locator('.react-flow__handle.target')).toHaveCount(0);
  await expect(extractor.locator('.react-flow__handle.source')).toHaveCount(8);
  await expect(extractor.getByText('철광석 채굴')).toBeVisible();
  const pageNumber = extractor.getByLabel('슬롯 페이지 번호');
  await pageNumber.fill('125000');
  await pageNumber.press('Enter');
  const lastOutput = extractor.getByLabel('출력 슬롯 1000000', { exact: true });
  await expect(lastOutput).toHaveAttribute('aria-disabled', 'false');
  await dragConnection(page, lastOutput, ore.getByLabel('입력 연결점'));
  await expectConnection(page, 'extractor-node', ore);
  await pageNumber.fill('1');
  await pageNumber.press('Enter');
  await expect(lastOutput).toBeVisible();
  await expect(extractor.getByLabel('출력 슬롯 1', { exact: true })).toBeVisible();
  await expectConnection(page, 'extractor-node', ore);

  const receiverPage = receiver.getByLabel('슬롯 페이지 번호');
  await receiverPage.fill('3');
  await receiverPage.press('Enter');
  const lastInput = receiver.getByLabel('입력 슬롯 18', { exact: true });
  await dragConnection(page, ore.getByLabel('출력 연결점'), lastInput);
  await expectConnection(page, 'ore-node', receiver);
  await expect(lastInput).toHaveAttribute('aria-disabled', 'true');
});

test('건물의 빈 슬롯마다 같은 입력 조합에서 가능한 결과물을 독립적으로 고른다', async ({ page }) => {
  await page.goto('/');
  await expect(node(page, 'node-iron').getByLabel('출력 연결점')).toHaveCSS('width', '15px');
  await dragOutputToBackground(page, node(page, 'node-iron'));
  await page.getByRole('option', { name: '가공기', exact: true }).click();
  const placed = namedNodes(page, '가공기').and(page.locator(':not([data-id="node-roll"], [data-id="node-shape"], [data-id="node-draw"])'));
  await expect(placed).toHaveCount(1);
  await expectConnection(page, 'node-iron', placed);
  await dragOutputToBackground(page, placed, '출력 슬롯 1');
  const choices = page.getByRole('listbox', { name: '아이템 후보' });
  await expect(choices.getByRole('option')).toHaveText(['철봉', '철판']);
  await choices.getByRole('option', { name: '철봉', exact: true }).click();
  const rod = namedNodes(page, '철봉').and(page.locator(':not([data-id="node-rod"])'));
  const id = (await placed.getAttribute('data-id'))!;
  await expectConnection(page, id, rod);
  await dragOutputToBackground(page, placed, '출력 슬롯 2');
  await expect(choices.getByRole('option')).toHaveText(['철봉', '철판']);
  await choices.getByRole('option', { name: '철판', exact: true }).click();
  const plate = namedNodes(page, '철판').and(page.locator(':not([data-id="node-plate"])'));
  await expectConnection(page, id, plate);
  await expectConnection(page, id, rod);
});

test('한 건물 출력 슬롯에서 서로 다른 결과물 노드로 연결한다', async ({ page }) => {
  await page.goto('/');
  const press = node(page, 'node-roll');
  const plate = node(page, 'node-plate');
  const rod = node(page, 'node-rod');
  await expectConnection(page, 'node-roll', plate);
  await dragConnection(page, press.getByLabel('출력 슬롯 1'), rod.getByLabel('입력 연결점'));
  await expectConnection(page, 'node-roll', rod);
  await expectConnection(page, 'node-roll', plate);
});

test('건물은 슬롯 수를 지키고 두 재료가 모두 맞아야 해당 결과물만 연결한다', async ({ page }) => {
  await page.goto('/');
  await page.getByRole('group', { name: '왼쪽 목록 종류' }).getByRole('button', { name: '건물' }).click();
  await page.locator('.inventory').getByRole('button', { name: /^제련로/ }).dragTo(canvas(page), { targetPosition: await emptyPoint(page) });
  const building = namedNodes(page, '제련로').and(page.locator(':not([data-id="node-smelt-iron"], [data-id="node-smelt-copper"], [data-id="node-smelt-steel"], [data-id="node-recycle"])'));
  await expect(building.locator('.react-flow__handle.target')).toHaveCount(3);
  await expect(building.locator('.react-flow__handle.source')).toHaveCount(3);
  const id = (await building.getAttribute('data-id'))!;
  const output = building.getByLabel('출력 슬롯 1');
  await expect(output).toHaveAttribute('aria-disabled', 'true');
  await dragConnection(page, node(page, 'node-iron').getByLabel('출력 연결점'), building.getByLabel('입력 슬롯 1'));
  await expectConnection(page, 'node-iron', building);
  await expect(output).toHaveAttribute('aria-disabled', 'true');

  await dragConnection(page, node(page, 'node-coal').getByLabel('출력 연결점'), building.getByLabel('입력 슬롯 2'));
  await expect(output).toHaveAttribute('aria-disabled', 'false');
  await dragConnection(page, output, node(page, 'node-copper').getByLabel('입력 연결점'));
  await expect(page.getByRole('group', { name: 'Edge from ' + id + ' to node-copper', exact: true })).toHaveCount(0);
  await dragConnection(page, output, node(page, 'node-steel').getByLabel('입력 연결점'));
  await expectConnection(page, id, node(page, 'node-steel'));
  await expect(output).toHaveAttribute('aria-disabled', 'false');
  await dragOutputToBackground(page, building, '출력 슬롯 1');
  const choices = page.getByRole('listbox', { name: '아이템 후보' });
  await expect(choices.getByRole('option')).toHaveText(['강철 주괴', '제련 슬래그']);
  await choices.getByRole('option', { name: '강철 주괴' }).click();
  const secondSteel = namedNodes(page, '강철 주괴').and(page.locator(':not([data-id="node-steel"])'));
  await expect(secondSteel).toHaveCount(1);
  await expectConnection(page, id, secondSteel);
  await expectConnection(page, id, node(page, 'node-steel'));
  await dragConnection(page, building.getByLabel('출력 슬롯 2'), node(page, 'node-slag').getByLabel('입력 연결점'));
  await expectConnection(page, id, node(page, 'node-slag'));
  await expect(building.getByLabel('출력 슬롯 3')).toHaveAttribute('aria-disabled', 'false');
});


async function openGridProject(page: Page, snap: boolean) {
  const project = { ...sample, name: '노드 배치 시험', settings: { ...sample.settings, snap, viewport: { x: -83, y: 27, zoom: .75 } } };
  const chooser = page.waitForEvent('filechooser');
  await page.getByRole('button', { name: '프로젝트 열기', exact: true }).click();
  await (await chooser).setFiles({ name: 'grid.craftplan', mimeType: 'application/json', buffer: Buffer.from(JSON.stringify(project)) });
  await expect(page.getByLabel('프로젝트 이름')).toHaveValue(project.name);
}

async function nodePosition(node: Locator) {
  return node.evaluate(element => {
    const transform = new DOMMatrixReadOnly(getComputedStyle(element).transform);
    return { x: transform.e, y: transform.f };
  });
}

async function expectDotAlignment(node: Locator) {
  const distance = await node.evaluate(element => {
    const background = document.querySelector<SVGSVGElement>('.react-flow__background')!;
    const pattern = background.querySelector('pattern')!;
    const dot = pattern.querySelector('circle')!;
    const translate = pattern.patternTransform.baseVal.getItem(0).matrix;
    const area = background.getBoundingClientRect();
    const position = element.getBoundingClientRect();
    const x = (position.left - area.left - pattern.x.baseVal.value - translate.e - dot.cx.baseVal.value) / pattern.width.baseVal.value;
    const y = (position.top - area.top - pattern.y.baseVal.value - translate.f - dot.cy.baseVal.value) / pattern.height.baseVal.value;
    return Math.max(Math.abs(x - Math.round(x)), Math.abs(y - Math.round(y)));
  });
  expect(distance).toBeLessThan(.01);
}

async function dragNode(page: Page, node: Locator) {
  const rect = (await node.boundingBox())!;
  await page.mouse.move(rect.x + rect.width / 2, rect.y + rect.height / 2);
  await page.mouse.down();
  await page.mouse.move(rect.x + rect.width / 2 + 27, rect.y + rect.height / 2 + 32, { steps: 8 });
  await page.mouse.up();
}

test('스냅 설정을 재실행 후에도 적용하고 새 배치와 이동을 배경 점에 맞춘다', async ({ page }) => {
  await page.goto('/');
  const settings = page.getByRole('button', { name: '설정', exact: true });
  const mode = page.getByLabel('다이어그램 노드 배치');
  await settings.click();
  await expect(mode).toHaveValue('free');
  await mode.selectOption('snap');
  await page.getByRole('button', { name: '설정 저장' }).click();
  await expect(page.locator('.statusbar')).toContainText('편집 준비');
  await page.reload();
  await settings.click();
  await expect(mode).toHaveValue('snap');
  await page.keyboard.press('Escape');
  await openGridProject(page, false);

  const original = node(page, 'node-iron');
  await expect.poll(() => nodePosition(original)).toEqual({ x: 492, y: 55 });
  await dragNode(page, original);
  await expect.poll(() => nodePosition(original)).toEqual({ x: 520, y: 100 });
  await expectDotAlignment(original);

  const added = namedNodes(page, '철 주괴').and(page.locator(':not([data-id="node-iron"])'));
  await page.locator('.inventory').getByRole('button', { name: '철 주괴 T0', exact: true }).dragTo(canvas(page), { targetPosition: await emptyPoint(page) });
  await expect(added).toHaveCount(1);
  await expectDotAlignment(added);
  await page.keyboard.press('Control+d');
  await expect(added).toHaveCount(2);
  await expectDotAlignment(added.last());

  await page.getByRole('button', { name: '자동 레이아웃' }).click();
  await page.getByRole('button', { name: '전체 정렬' }).click();
  await expect.poll(() => nodes(page).evaluateAll(elements => elements.length > 0 && elements.every(element => {
    const matrix = new DOMMatrixReadOnly(getComputedStyle(element).transform);
    return matrix.e % 20 === 0 && matrix.f % 20 === 0;
  }))).toBe(true);
});

test('기존 프로젝트의 스냅 설정을 읽고 자유 배치로 바꾸면 빠른 설정도 함께 바뀐다', async ({ page }) => {
  await page.goto('/');
  await openGridProject(page, true);
  const settings = page.getByRole('button', { name: '설정', exact: true });
  await settings.click();
  const mode = page.getByLabel('다이어그램 노드 배치');
  await expect(mode).toHaveValue('snap');
  await mode.selectOption('free');
  await page.getByRole('button', { name: '설정 저장' }).click();

  const quickSettings = page.getByRole('button', { name: '다이어그램 설정' });
  await quickSettings.click();
  const quickSnap = page.getByLabel('격자에 맞추기');
  await expect(quickSnap).not.toBeChecked();
  await quickSettings.click();
  const original = node(page, 'node-iron');
  await dragNode(page, original);
  await expect.poll(async () => (await nodePosition(original)).x).toBeGreaterThan(510);
  expect((await nodePosition(original)).x % 20).not.toBe(0);
  await original.click();
  const x = page.getByLabel('노드 X 좌표');
  await x.fill('537.5');
  await x.press('Enter');
  await expect(x).toHaveValue('537.5');

  await quickSettings.click();
  await quickSnap.check();
  await settings.click();
  await expect(mode).toHaveValue('snap');
  await page.keyboard.press('Escape');
  await x.fill('551');
  await x.press('Enter');
  await expect(x).toHaveValue('560');
});
