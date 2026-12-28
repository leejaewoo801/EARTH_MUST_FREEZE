import { expect, test } from '@playwright/test';
import { sample } from '../../src/model/sample';

test('시트 이름 변경을 다이어그램에서 확인하고 실행 취소', async ({ page }) => {
  await page.goto('/');
  await expect(page.getByRole('heading', { name: '제작 다이어그램' })).toBeVisible();
  await page.getByRole('button', { name: '시트', exact: true }).click();
  const name = page.locator('[data-row-id="iron"]').getByRole('textbox', { name: '아이템 이름', exact: true });
  await expect(name).toHaveValue('철 주괴');
  await name.fill('정제 철');
  await name.press('Enter');
  await expect(page.locator('.inventory')).toContainText('정제 철');
  await page.getByRole('button', { name: '다이어그램', exact: true }).click();
  await expect(page.locator('.entity-node').filter({ hasText: '정제 철' })).toBeVisible();
  await expect(page.locator('.entity-node strong').filter({ hasText: /^전력 코일$/ })).toBeInViewport();
  await page.getByRole('button', { name: '실행 취소' }).click();
  await expect(page.locator('.entity-node strong').getByText('철 주괴', { exact: true })).toBeVisible();
});

test('필요 재료와 설비 병목을 계산한다', async ({ page }) => {
  await page.goto('/');
  await page.getByRole('button', { name: '분석', exact: true }).click();
  await page.getByRole('button', { name: '필요 재료', exact: true }).click();
  await page.getByLabel('목표 아이템').selectOption('rod');
  await page.getByRole('button', { name: '계산', exact: true }).click();
  await expect(page.getByRole('heading', { name: '잉여 생산량' })).toBeVisible();
  await expect(page.locator('.recipe-results').getByRole('row').filter({ hasText: '철봉 가공' })).toContainText('철봉 × 12');
  await page.getByRole('button', { name: '생산량', exact: true }).click();
  await page.getByLabel('목표 분당 생산량').fill('45');
  await page.getByLabel('설비 가동률').fill('50');
  await page.getByRole('button', { name: '계산', exact: true }).click();
  const step = page.locator('.recipe-results').getByRole('row').filter({ hasText: '철봉 가공' });
  await expect(step.getByLabel('보유 설비')).toHaveValue('2');
  await step.getByLabel('보유 설비').fill('1');
  await step.getByLabel('보유 설비').press('Enter');
  await expect(step).toContainText('부족');
});

test('다이어그램 노드를 그룹화하고 접은 뒤 자동 정렬한다', async ({ page }) => {
  await page.goto('/');
  const ore = page.locator('.entity-node strong').getByText('철광석', { exact: true });
  const smelting = page.locator('[data-id="node-smelt-iron"] .entity-node strong').getByText('제련로', { exact: true });
  await ore.click();
  await smelting.click({ modifiers: ['Shift'] });
  await page.getByRole('button', { name: '노드 그룹', exact: true }).click();
  await page.getByLabel('새 그룹 이름').fill('채굴 및 제련');
  await page.getByRole('button', { name: '선택한 노드 그룹화' }).click();
  await expect(page.locator('.group-title')).toContainText('채굴 및 제련');
  await page.getByRole('button', { name: '노드 그룹', exact: true }).click();
  const bounds = await page.locator('.group-title').boundingBox();
  const before = await ore.boundingBox();
  expect(bounds).not.toBeNull();
  expect(before).not.toBeNull();
  const x = bounds!.x + 10;
  const y = bounds!.y + bounds!.height / 2;
  await page.mouse.move(x, y);
  await page.mouse.down();
  await page.mouse.move(x + 56, y + 35, { steps: 8 });
  await page.mouse.up();
  await expect.poll(async () => (await ore.boundingBox())!.x - before!.x).toBeGreaterThan(40);
  await page.locator('.group-title').getByRole('button', { name: '그룹 접기' }).click();
  await expect(ore).toHaveCount(0);
  await page.locator('.group-title').getByRole('button', { name: '그룹 펼치기' }).click();
  await expect(ore).toBeVisible();
  await page.getByRole('button', { name: '자동 레이아웃' }).click();
  await page.getByLabel('정렬 방향').selectOption('TB');
  await page.getByRole('button', { name: '전체 정렬' }).click();
  await expect(page.locator('.entity-node .react-flow__handle-top').first()).toBeVisible();
});

test('한글 자동 완성으로 기존 아이템 노드를 배치한다', async ({ page }) => {
  await page.goto('/');
  const items = page.locator('.inventory-row');
  const count = await items.count();
  await page.getByRole('button', { name: '노드 추가' }).click();
  await page.getByRole('group', { name: '추가할 노드 종류' }).getByRole('button', { name: '아이템' }).click();
  const input = page.getByRole('combobox', { name: '추가할 아이템' });
  await input.dispatchEvent('compositionstart', { data: '' });
  await input.fill('기계 프');
  await expect(page.getByRole('option', { name: '기계 프레임', exact: true })).toBeVisible();
  await input.press('Enter');
  await expect(input).toBeVisible();
  await input.dispatchEvent('compositionend', { data: '프' });
  await input.press('Enter');
  await expect(items).toHaveCount(count);
  await expect(page.locator('.entity-node').filter({ hasText: '기계 프레임' })).toBeVisible();
});

test('노드 안에서 이름을 변경하고 기존 제작 연결을 유지한다', async ({ page }) => {
  await page.goto('/');
  const iron = page.locator('[data-id="node-iron"] .entity-node');
  const items = page.locator('.inventory-row');
  await expect(iron).toBeVisible();
  const count = await items.count();
  await iron.dblclick();
  const field = page.getByRole('combobox', { name: '노드 아이템 이름' });
  await field.fill('정제 철');
  await expect(page.getByRole('option', { name: '이름을 “정제 철”으로 변경' })).toBeVisible();
  await field.press('Enter');
  await expect(iron).toContainText('정제 철');
  await expect(items).toHaveCount(count);
  await expect(page.getByRole('group', { name: 'Edge from node-iron to node-roll' })).toBeAttached();
  await page.getByRole('button', { name: '시트', exact: true }).click();
  await expect(page.locator('[data-row-id="iron"]').getByRole('textbox', { name: '아이템 이름', exact: true })).toHaveValue('정제 철');
});

test('선택한 노드의 좌표와 소속 그룹을 우측 패널에서 편집한다', async ({ page }) => {
  const project = structuredClone(sample);
  project.groups.push({ id: 'metal', name: '금속', color: '#53dfb4', collapsed: false });
  project.nodes.find(node => node.id === 'node-smelt-iron')!.displaySettings.groupId = 'metal';
  project.nodes.push({ id: 'iron-copy', entityType: 'item', referencedEntityId: 'iron', position: { x: 492, y: 160 }, displaySettings: {} });
  await page.goto('/');
  const chooser = page.waitForEvent('filechooser');
  await page.getByRole('button', { name: '프로젝트 열기', exact: true }).click();
  await (await chooser).setFiles({ name: 'nodes.craftplan', mimeType: 'application/json', buffer: Buffer.from(JSON.stringify(project)) });
  const original = page.locator('.react-flow__node[data-id="node-iron"]');
  const copy = page.locator('.react-flow__node[data-id="iron-copy"]');
  await copy.click();
  const x = page.getByRole('textbox', { name: '노드 X 좌표' });
  const y = page.getByRole('textbox', { name: '노드 Y 좌표' });
  await expect(y).toHaveValue('160');
  await x.fill('535');
  await x.press('Enter');
  await expect(copy).toHaveCSS('transform', 'matrix(1, 0, 0, 1, 535, 160)');
  await expect(original).toHaveCSS('transform', 'matrix(1, 0, 0, 1, 492, 55)');
  const group = page.getByLabel('노드 소속 그룹');
  await group.selectOption('metal');
  await expect(group).toHaveValue('metal');
  await original.click();
  await expect(group).toHaveValue('');
  await copy.click();
  await expect(group).toHaveValue('metal');
});

test('직접 연결과 간접 의존성 모드에서 선택한 경로만 표시한다', async ({ page }) => {
  await page.goto('/');
  await page.locator('[data-id="node-plate"] .entity-node').click();
  const view = page.getByLabel('경로 보기');
  const ore = page.locator('[data-id="node-iron-ore"] .entity-node');
  const copper = page.locator('[data-id="node-copper"] .entity-node');
  const directEdge = page.getByRole('group', { name: 'Edge from node-iron to node-roll' });
  const indirectEdge = page.getByRole('group', { name: 'Edge from node-iron-ore to node-smelt-iron' });
  await view.selectOption('direct');
  await expect(directEdge).toBeAttached();
  await expect(indirectEdge).toHaveCount(0);
  await expect(ore).toHaveCount(0);
  await expect(copper).toHaveCount(0);
  await view.selectOption('all');
  await expect(ore).toBeVisible();
  await expect(indirectEdge).toBeAttached();
  await expect(copper).toHaveCount(0);
  await view.selectOption('off');
  await expect(copper).toBeVisible();
  await expect(page.getByRole('button', { name: '실행 취소' })).toBeDisabled();
});

test('왼쪽 드래그 방향에 맞춰 다중 선택하고 휠 버튼으로만 캔버스를 이동한다', async ({ page }) => {
  await page.goto('/');
  const left = page.locator('.react-flow__node[data-id="node-copper-ore"]');
  const right = page.locator('.react-flow__node[data-id="node-smelt-copper"]');
  const viewport = page.locator('.react-flow__viewport');
  await expect(right).toBeInViewport();
  const leftBounds = (await left.boundingBox())!;
  const rightBounds = (await right.boundingBox())!;
  const before = await viewport.getAttribute('style');
  const x1 = leftBounds.x - 9;
  const x2 = rightBounds.x + rightBounds.width / 2;
  const y1 = leftBounds.y - 11;
  const y2 = leftBounds.y + leftBounds.height + 11;

  await page.mouse.move(x1, y1);
  await page.mouse.down({ button: 'left' });
  await page.mouse.move(x2, y2, { steps: 8 });
  await expect(page.locator('.marquee-box')).toBeVisible();
  await expect(left).toHaveClass(/\bmarquee-hit\b/);
  await expect(right).not.toHaveClass(/\bmarquee-hit\b/);
  await expect(left).not.toHaveClass(/\bselected\b/);
  await page.mouse.up({ button: 'left' });
  await expect(left).toHaveClass(/\bselected\b/);
  await expect(right).not.toHaveClass(/\bselected\b/);
  await expect(viewport).toHaveAttribute('style', before!);

  await page.mouse.move(x2, y1);
  await page.mouse.down({ button: 'left' });
  await page.mouse.move(x1, y2, { steps: 8 });
  await expect(page.locator('.marquee-box.crossing')).toBeVisible();
  await expect(right).toHaveClass(/\bmarquee-hit\b/);
  await page.mouse.up({ button: 'left' });
  await expect(left).toHaveClass(/\bselected\b/);
  await expect(right).toHaveClass(/\bselected\b/);
  await expect(viewport).toHaveAttribute('style', before!);
  await left.click({ button: 'right' });
  await expect(page.getByRole('menu', { name: '다이어그램 편집 메뉴' })).toBeVisible();
  await expect(right).toHaveClass(/\bselected\b/);
  await page.keyboard.press('Escape');

  await page.mouse.move(x1, y1);
  await page.mouse.down({ button: 'middle' });
  await page.mouse.move(x1 + 48, y1 + 22, { steps: 8 });
  await page.mouse.up({ button: 'middle' });
  await expect(viewport).not.toHaveAttribute('style', before!);
  await expect(left).toHaveClass(/\bselected\b/);
  await expect(right).toHaveClass(/\bselected\b/);
});

test('교차 선택은 상자를 통과하는 연결선도 선택한다', async ({ page }) => {
  await page.goto('/');
  const left = page.locator('.react-flow__node[data-id="node-iron-ore"]');
  const right = page.locator('.react-flow__node[data-id="node-smelt-iron"]');
  const link = page.getByRole('group', { name: 'Edge from node-iron-ore to node-smelt-iron' });
  await expect(right).toBeInViewport();
  const { x: center, y: height, dx, dy } = await link.locator('.react-flow__edge-path').evaluate(element => {
    const path = element as SVGPathElement;
    const length = path.getTotalLength();
    const transform = path.getScreenCTM()!;
    for (const fraction of [.25, .4, .6, .75]) for (const dx of [6, 10, 15]) for (const dy of [14, 20, 26]) {
      const point = path.getPointAtLength(length * fraction).matrixTransform(transform);
      if ([-dx, dx].every(x => [-dy, dy].every(y => document.elementFromPoint(point.x + x, point.y + y)?.matches('.react-flow__pane')))) {
        return { x: point.x, y: point.y, dx, dy };
      }
    }
    throw new Error('연결선을 통과하는 빈 선택 영역을 찾을 수 없습니다.');
  });
  await page.mouse.move(center - dx, height - dy);
  await page.mouse.down();
  await page.mouse.move(center + dx, height + dy, { steps: 5 });
  await page.mouse.up();
  await expect(link).not.toHaveClass(/\bselected\b/);
  await page.mouse.move(center + dx, height - dy);
  await page.mouse.down();
  await page.mouse.move(center - dx, height + dy, { steps: 5 });
  await expect(link).toHaveClass(/\bmarquee-hit\b/);
  await page.mouse.up();
  await expect(link).toHaveClass(/\bselected\b/);
  await expect(left).not.toHaveClass(/\bselected\b/);
  await expect(right).not.toHaveClass(/\bselected\b/);
});

test('Ctrl+X로 자른 노드를 탭 전환 후 같은 제작 연결과 함께 붙여넣는다', async ({ page }) => {
  await page.goto('/');
  const node = page.locator('.react-flow__node[data-id="node-iron"]');
  const link = page.getByRole('group', { name: 'Edge from node-iron to node-roll' });
  await node.click();
  await page.keyboard.press('Control+x');
  await expect(node).toHaveCount(0);
  await expect(link).toHaveCount(0);
  await page.getByRole('button', { name: '시트', exact: true }).click();
  await page.getByRole('button', { name: '다이어그램', exact: true }).click();
  await page.keyboard.press('Control+v');
  await expect(node).toHaveCSS('transform', 'matrix(1, 0, 0, 1, 517, 80)');
  await expect(link).toBeAttached();
});

test('노드 우클릭에서 복사, 붙여넣기, 잘라내기와 노드 생성을 실행한다', async ({ page }) => {
  await page.goto('/');
  const node = page.locator('.react-flow__node[data-id="node-iron"]');
  const other = page.locator('.react-flow__node[data-id="node-copper"]');
  const menu = page.getByRole('menu', { name: '다이어그램 편집 메뉴' });
  await node.click({ button: 'right' });
  await expect(menu.getByRole('menuitem', { name: /붙여넣기/ })).toBeDisabled();
  await menu.getByRole('menuitem', { name: /복사/ }).click();
  await other.click({ button: 'right' });
  await menu.getByRole('menuitem', { name: /붙여넣기/ }).click();
  await expect(page.getByText('21개 노드', { exact: false })).toBeVisible();
  await node.click({ button: 'right' });
  await menu.getByRole('menuitem', { name: /잘라내기/ }).click();
  await expect(node).toHaveCount(0);
  await page.locator('.react-flow__node[data-id="node-iron-ore"]').click({ button: 'right' });
  await menu.getByRole('menuitem', { name: '아이템 노드 생성' }).click();
  const input = page.getByRole('combobox', { name: '추가할 아이템' });
  await input.fill('새 메뉴 아이템');
  await input.press('Enter');
  await expect(page.locator('.inventory')).toContainText('새 메뉴 아이템');
});

test('수백 개 노드가 담긴 파일을 열고 편집한다', async ({ page }) => {
  const project = structuredClone(sample);
  project.name = '대규모 프로젝트';
  project.nodes = Array.from({ length: 30 }, (_, i) => sample.nodes.map(node => ({
    ...node, id: `${node.id}-${i}`, position: { x: node.position.x + i % 5 * 1280, y: node.position.y + Math.floor(i / 5) * 750 },
  }))).flat();
  project.edges = Array.from({ length: 30 }, (_, i) => sample.edges.map(edge => ({
    ...edge, id: `${edge.id}-${i}`, sourceNodeId: `${edge.sourceNodeId}-${i}`, targetNodeId: `${edge.targetNodeId}-${i}`,
  }))).flat();
  await page.goto('/');
  const chooser = page.waitForEvent('filechooser');
  await page.getByRole('button', { name: '프로젝트 열기', exact: true }).click();
  await (await chooser).setFiles({
    name: 'large.craftplan', mimeType: 'application/json', buffer: Buffer.from(JSON.stringify(project)),
  });
  await expect(page.getByText('600개 노드', { exact: false })).toBeVisible();
  await page.getByRole('button', { name: '노드 추가' }).click();
  await page.getByRole('group', { name: '추가할 노드 종류' }).getByRole('button', { name: '아이템' }).click();
  const input = page.getByRole('combobox', { name: '추가할 아이템' });
  await input.fill('새 테스트 아이템');
  await input.press('Enter');
  await expect(page.getByText('601개 노드', { exact: false })).toBeVisible();
});

test('좌측 목록에서 이름, 티어, 종류로 정렬하고 우클릭으로 아이템을 편집한다', async ({ page }) => {
  await page.goto('/');
  const sort = page.getByLabel('아이템 정렬');
  const names = page.locator('.inventory-row > span:nth-child(2)');
  const compare = new Intl.Collator('ko', { numeric: true }).compare;
  await sort.selectOption('kind');
  await expect(names).toHaveText([...sample.items].sort((a, b) => compare(a.category, b.category) || compare(a.name, b.name)).map(item => item.name));
  await sort.selectOption('tier');
  await expect(page.locator('.inventory-row .tier-badge')).toHaveText([...sample.items.map(item => item.unlockTierId ? 'T1' : 'T0')].sort());
  await sort.selectOption('name');
  await expect(names).toHaveText(sample.items.map(item => item.name).sort(compare));

  const inventory = page.locator('.inventory');
  const menu = page.getByRole('menu', { name: '아이템 편집 메뉴' });
  const iron = inventory.getByRole('button', { name: '철 주괴 T0', exact: true });
  const other = inventory.getByRole('button', { name: '철광석 T0', exact: true });
  await iron.click({ button: 'right' });
  await menu.getByRole('menuitem', { name: /복사/ }).click();
  await other.click({ button: 'right' });
  await menu.getByRole('menuitem', { name: /붙여넣기/ }).click();
  const duplicate = inventory.getByRole('button', { name: '철 주괴 복사본 T0', exact: true });
  await expect(duplicate).toBeVisible();
  await iron.click({ button: 'right' });
  await menu.getByRole('menuitem', { name: /잘라내기/ }).click();
  await expect(iron).toHaveCount(0);
  await expect(page.locator('[data-id="node-iron"]')).toHaveCount(0);
  await other.click({ button: 'right' });
  await menu.getByRole('menuitem', { name: /붙여넣기/ }).click();
  await expect(iron).toBeVisible();
  await expect(page.getByRole('group', { name: 'Edge from node-iron to node-roll' })).toBeAttached();
  await duplicate.click({ button: 'right' });
  page.once('dialog', dialog => dialog.accept());
  await menu.getByRole('menuitem', { name: /삭제/ }).click();
  await expect(duplicate).toHaveCount(0);
});

test('Ctrl로 개별 선택을 토글하고 Shift로 목록 범위를 양방향으로 선택한다', async ({ page }) => {
  await page.goto('/');
  const rows = page.locator('.inventory-row');
  const selectedNames = page.locator('.inventory-row[aria-pressed="true"] > span:nth-child(2)');
  await expect(rows).toHaveCount(sample.items.length);
  const names = await rows.locator(':scope > span:nth-child(2)').allTextContents();
  await rows.nth(1).click();
  await rows.nth(5).click({ modifiers: ['Control'] });
  await expect(selectedNames).toHaveText([names[1]!, names[5]!]);
  await rows.nth(5).click({ modifiers: ['Control'] });
  await expect(selectedNames).toHaveText([names[1]!]);

  await rows.nth(2).click();
  await rows.nth(6).click({ modifiers: ['Shift'] });
  await expect(selectedNames).toHaveText(names.slice(2, 7));
  await rows.nth(4).click({ modifiers: ['Shift'] });
  await expect(selectedNames).toHaveText(names.slice(2, 5));
  await rows.nth(0).click({ modifiers: ['Shift'] });
  await expect(selectedNames).toHaveText(names.slice(0, 3));

  await page.getByLabel('아이템 정렬').selectOption('kind');
  const sortedNames = await rows.locator(':scope > span:nth-child(2)').allTextContents();
  const anchorIndex = sortedNames.indexOf(names[2]!);
  await rows.last().click({ modifiers: ['Shift'] });
  await expect(selectedNames).toHaveText(sortedNames.slice(anchorIndex));
  await rows.nth(1).click();
  await expect(selectedNames).toHaveText([sortedNames[1]!]);
});

test('우클릭 편집에서 선택한 아이템을 한 번에 복사하고 잘라내기와 삭제를 적용한다', async ({ page }) => {
  await page.goto('/');
  const list = page.locator('.inventory');
  const menu = page.getByRole('menu', { name: '아이템 편집 메뉴' });
  const ore = list.getByRole('button', { name: '철광석 T0', exact: true });
  const iron = list.getByRole('button', { name: '철 주괴 T0', exact: true });
  const copper = list.getByRole('button', { name: '구리 광석 T0', exact: true });
  await ore.click();
  await iron.click({ modifiers: ['Control'] });
  await ore.click({ button: 'right' });
  await expect(iron).toHaveAttribute('aria-pressed', 'true');
  await menu.getByRole('menuitem', { name: /복사/ }).click();
  await copper.click({ button: 'right' });
  await menu.getByRole('menuitem', { name: /붙여넣기/ }).click();
  const oreCopy = list.getByRole('button', { name: '철광석 복사본 T0', exact: true });
  const ironCopy = list.getByRole('button', { name: '철 주괴 복사본 T0', exact: true });
  await expect(oreCopy).toHaveAttribute('aria-pressed', 'true');
  await expect(ironCopy).toHaveAttribute('aria-pressed', 'true');

  await ore.click();
  await iron.click({ modifiers: ['Control'] });
  await ore.click({ button: 'right' });
  await menu.getByRole('menuitem', { name: /잘라내기/ }).click();
  await expect(ore).toHaveCount(0);
  await expect(iron).toHaveCount(0);
  await copper.click({ button: 'right' });
  await menu.getByRole('menuitem', { name: /붙여넣기/ }).click();
  await expect(ore).toHaveAttribute('aria-pressed', 'true');
  await expect(iron).toHaveAttribute('aria-pressed', 'true');
  await expect(page.getByRole('group', { name: 'Edge from node-iron-ore to node-smelt-iron' })).toBeAttached();

  await oreCopy.click();
  await ironCopy.click({ modifiers: ['Control'] });
  await oreCopy.click({ button: 'right' });
  let confirmation = '';
  page.once('dialog', async dialog => { confirmation = dialog.message(); await dialog.accept(); });
  await menu.getByRole('menuitem', { name: /삭제/ }).click();
  await expect(oreCopy).toHaveCount(0);
  await expect(ironCopy).toHaveCount(0);
  expect(confirmation).toContain('2개');
  await expect(ore).toBeVisible();
});

for (const { type, name, category, next, renamed, count } of [
  { type: '건물', name: '광석 분리기', category: '생산 건물', next: '가공 건물', renamed: '분리 건물', count: 6 },
  { type: '제작법', name: '구리 분리', category: '채굴', next: '금속 분리', renamed: '광석 분리', count: 14 },
]) {
  test(`${type} 분류를 생성 창과 속성, 시트에서 지정하고 이름 변경과 삭제를 목록에 반영한다`, async ({ page }) => {
    await page.goto('/');
    const sidebar = page.locator('.sidebar');
    await sidebar.getByRole('button', { name: type, exact: true }).click();
    await sidebar.getByRole('button', { name: `새 ${type}`, exact: true }).click();
    const dialog = page.getByRole('dialog', { name: `새 ${type}` });
    const select = dialog.getByLabel('분류', { exact: true });
    await expect(select).toHaveValue('미지정');
    const options = await select.locator('option').allTextContents();
    expect(options).toHaveLength(count);
    expect(options).toEqual(['미지정', ...options.slice(1).sort(new Intl.Collator('ko').compare)]);
    await select.selectOption(category);
    await dialog.getByLabel(`새 ${type} 이름`).fill(name);
    if (type === '건물') {
      await dialog.getByLabel('새 건물 입력 슬롯').fill('0');
      await dialog.getByLabel('새 건물 출력 슬롯').fill('2');
    } else {
      await dialog.getByLabel('출력 결과물 추가').selectOption('copper');
    }
    await dialog.getByRole('button', { name: `${type} 만들기` }).click();
    const row = page.locator('.data-table tr').filter({ has: page.locator(`input[value="${name}"]`) });
    const cell = row.getByLabel('분류', { exact: true });
    const props = page.locator('.properties');
    const prop = props.getByLabel('분류', { exact: true });
    await expect(cell).toHaveValue(category);
    await expect(prop).toHaveValue(category);
    await expect(props.getByLabel('태그')).toHaveCount(0);
    await expect(props.getByRole('region', { name: '생산 제작법' })).toHaveCount(0);
    await prop.selectOption(next);
    await expect(cell).toHaveValue(next);
    await cell.selectOption(category);
    await expect(prop).toHaveValue(category);
    await sidebar.getByLabel(`${type} 정렬`).selectOption('kind');
    const filter = sidebar.getByLabel('분류 필터');
    await filter.selectOption(category);
    await expect(sidebar.locator('.inventory-row')).toHaveText([new RegExp(name)]);
    await page.getByRole('button', { name: '선택 목록', exact: true }).click();
    await page.getByRole('button', { name: `${type} 분류`, exact: true }).click();
    await page.getByRole('button', { name: `${category} 분류 이름 변경` }).click();
    await page.getByLabel('분류 이름 수정').fill(renamed);
    await page.getByRole('button', { name: '분류 이름 저장' }).click();
    await expect(prop).toHaveValue(renamed);
    await expect(filter).toHaveValue(renamed);
    await sidebar.getByRole('button', { name: '아이템', exact: true }).click();
    await expect(filter).toHaveValue('');
    await expect(filter.locator('option').filter({ hasText: renamed })).toHaveCount(0);
    await sidebar.getByRole('button', { name: type, exact: true }).click();
    await expect(filter).toHaveValue(renamed);
    page.once('dialog', dialog => dialog.accept());
    await page.getByRole('button', { name: `${renamed} 분류 삭제` }).click();
    await expect(prop).toHaveValue('미지정');
    await page.getByRole('button', { name: '실행 취소', exact: true }).click();
    await page.getByRole('button', { name: '시트', exact: true }).click();
    await expect(cell).toHaveValue(renamed);
  });
}

test('아이템 시트에서 태그 열을 제외하고 이전 형식의 태그와 아이콘, 설명은 구분해 읽는다', async ({ page }) => {
  await page.goto('/');
  await page.getByRole('button', { name: '시트', exact: true }).click();
  const sheet = page.locator('.sheet-scroll');
  const paste = (text: string) => sheet.evaluate((element, content) => {
    const clipboardData = new DataTransfer();
    clipboardData.setData('text/plain', content);
    element.dispatchEvent(new ClipboardEvent('paste', { clipboardData, bubbles: true, cancelable: true }));
  }, text);
  await paste('이름\t태그\t아이콘\t설명\n이전 재료\t시험, 가공\tplate\t기존 설명');
  const oldRow = sheet.locator('tr').filter({ has: page.locator('input[value="이전 재료"]') });
  await oldRow.getByLabel('아이템 이름').click();
  await expect(oldRow.getByLabel('아이콘')).toHaveValue('plate');
  await expect(oldRow.getByLabel('설명')).toHaveValue('기존 설명');
  await expect(page.locator('.properties').getByLabel('태그')).toHaveValue('시험, 가공');
  const copied = await sheet.evaluate(element => {
    const clipboardData = new DataTransfer();
    element.dispatchEvent(new ClipboardEvent('copy', { clipboardData, bubbles: true, cancelable: true }));
    return clipboardData.getData('text/plain');
  });
  expect(copied.split('\n')[0]).toBe('이름\t아이디\t분류\t해금 티어\t직접 획득\t기본 제작법\t아이콘\t설명');
  await paste('새 재료\t부품\t\t예\t\twire\t새 설명');
  const newRow = sheet.locator('tr').filter({ has: page.locator('input[value="새 재료"]') });
  await expect(newRow.getByLabel('아이콘')).toHaveValue('wire');
  await expect(newRow.getByLabel('설명')).toHaveValue('새 설명');
});

test('건물과 제작법 시트에서 기존 형식과 분류가 있는 행을 붙여넣는다', async ({ page }) => {
  await page.goto('/');
  await page.getByRole('button', { name: '시트', exact: true }).click();
  const paste = (text: string) => page.locator('.sheet-scroll').evaluate((element, content) => {
    const clipboardData = new DataTransfer();
    clipboardData.setData('text/plain', content);
    element.dispatchEvent(new ClipboardEvent('paste', { clipboardData, bubbles: true, cancelable: true }));
  }, text);
  const category = (name: string) => page.locator('.data-table tr').filter({ has: page.locator(`input[value="${name}"]`) })
    .getByLabel('분류', { exact: true });
  await page.locator('.content-tabs').getByRole('button', { name: /^건물/ }).click();
  await paste('이전 창고\t1\t2');
  await paste('새 창고\t저장 건물\t2\t2');
  await paste('기존 설비\t가공 건물\t1\t1\tm1\t\t기존 설명');
  await paste('신규 설비\t가공 건물\t0\t1\tplate × 3 | wire × 2\tm1\t\t새 설명');
  await paste('대형 설비\t가공 건물\t3\t4\t0\t1\tplate × 2\tm1\t\t대형 설명');
  await expect(category('이전 창고')).toHaveValue('미지정');
  await expect(category('새 창고')).toHaveValue('저장 건물');
  const oldFacility = page.locator('.data-table tr').filter({ has: page.locator('input[value="기존 설비"]') });
  const facility = page.locator('.data-table tr').filter({ has: page.locator('input[value="신규 설비"]') });
  const large = page.locator('.data-table tr').filter({ has: page.locator('input[value="대형 설비"]') });
  await expect(large.getByText('12칸')).toBeVisible();
  await expect(large.getByLabel('입력 슬롯')).toHaveValue('0');
  await expect(large.getByLabel('건설 재료')).toHaveValue('철판 × 2');
  await expect(oldFacility.getByText('1칸')).toBeVisible();
  await expect(facility.getByText('1칸')).toBeVisible();
  await expect(oldFacility.getByLabel('건설 재료')).toHaveValue('');
  await expect(oldFacility.getByLabel('해금 티어')).toHaveValue('m1');
  await expect(oldFacility.getByLabel('설명')).toHaveValue('기존 설명');
  await expect(facility.getByLabel('건설 재료')).toHaveValue('철판 × 3 | 구리선 × 2');
  await expect(facility.getByLabel('해금 티어')).toHaveValue('m1');
  await expect(facility.getByLabel('설명')).toHaveValue('새 설명');
  await page.locator('.content-tabs').getByRole('button', { name: /^제작법/ }).click();
  await paste('이전 제련\tiron-ore × 2\tiron × 1');
  await paste('이름\t분류\t입력 재료\t출력 결과물\n새 제련\t금속 분리\tiron-ore × 2\tiron × 1');
  await expect(category('이전 제련')).toHaveValue('미지정');
  await expect(category('새 제련')).toHaveValue('금속 분리');
});

test('분류 이름을 바꾸면 필터와 속성 및 시트의 모든 해당 아이템이 함께 변경된다', async ({ page }) => {
  await page.goto('/');
  const filter = page.getByLabel('분류 필터');
  await filter.selectOption('정제 재료');
  await page.getByRole('button', { name: '선택 목록', exact: true }).click();
  const edit = page.getByRole('button', { name: '정제 재료 분류 이름 변경' });
  const draft = page.getByRole('textbox', { name: '분류 이름 수정' });
  await edit.click();
  await expect(draft).toHaveValue('정제 재료');
  await draft.fill('취소할 이름');
  await draft.press('Escape');
  await edit.click();
  await draft.fill('원재료');
  await page.getByRole('button', { name: '분류 이름 저장' }).click();
  await expect(page.getByRole('alert')).toContainText('이미 등록된 분류');
  await expect(filter).toHaveValue('정제 재료');
  await draft.fill(' 금속 주괴 ');
  await draft.press('Enter');
  await expect(filter).toHaveValue('금속 주괴');
  await expect(filter.getByRole('option', { name: '정제 재료' })).toHaveCount(0);
  await expect(page.locator('.inventory-row')).toHaveCount(3);
  await expect(page.locator('.properties').getByLabel('분류', { exact: true })).toHaveValue('금속 주괴');
  await page.getByRole('button', { name: '시트', exact: true }).click();
  for (const id of ['iron', 'copper', 'steel']) {
    await expect(page.locator(`[data-row-id="${id}"]`).getByLabel('분류', { exact: true })).toHaveValue('금속 주괴');
  }
  await page.getByRole('button', { name: '실행 취소', exact: true }).click();
  await expect(page.locator('[data-row-id="iron"]').getByLabel('분류', { exact: true })).toHaveValue('정제 재료');
});

test('우측 아이템 속성에서 생산 제작법과 재료로 쓰는 제작법을 구분하고 직접 편집한다', async ({ page }) => {
  await page.goto('/');
  const properties = page.locator('.properties');
  const producers = properties.getByRole('region', { name: '생산 제작법' });
  const consumers = properties.getByRole('region', { name: '재료로 사용하는 제작법' });
  await expect(producers.getByRole('button')).toHaveCount(2);
  await expect(consumers.getByRole('heading')).toContainText('재료로 사용하는 제작법 3');
  await expect(consumers.getByRole('button')).toHaveText([/강철 제련.*3개 필요/, /철봉 가공.*2개 필요/, /철판 압연.*3개 필요/]);
  await consumers.getByRole('button', { name: /철봉 가공/ }).click();
  await expect(properties.getByLabel('속성 이름')).toHaveValue('철봉 가공');
  const input = properties.getByLabel('입력 재료 수량');
  await input.fill('5');
  await input.press('Enter');
  const inventory = page.locator('.inventory');
  await inventory.getByRole('button', { name: '철 주괴 T0', exact: true }).click();
  await expect(consumers.getByRole('button', { name: /철봉 가공/ })).toContainText('1회당 5개 필요');
  await inventory.getByRole('button', { name: '철광석 T0', exact: true }).click();
  await expect(producers.getByRole('button')).toHaveCount(0);
  await expect(consumers.getByRole('button')).toHaveText([/철 제련.*1개 필요/]);
  await inventory.getByRole('button', { name: '기계 프레임 T1', exact: true }).click();
  await expect(consumers).toContainText('이 아이템을 재료로 사용하는 제작법이 없습니다.');
});

test('별도 탭에서 추가한 선택 항목을 시트에서 지정하고 삭제해도 제작법은 남는다', async ({ page }) => {
  await page.goto('/');
  const nav = page.locator('.top-tabs');
  const lists = nav.getByRole('button', { name: '선택 목록' });
  const sheet = nav.getByRole('button', { name: '시트', exact: true });
  await expect(nav.getByRole('button')).toHaveText(['다이어그램', '시트', '선택 목록', '분석']);
  await lists.click();
  await page.getByLabel('새 분류 이름').fill('특수 금속');
  await page.getByRole('button', { name: '분류 추가' }).click();
  await page.locator('.content-tabs').getByRole('button', { name: '해금 티어', exact: true }).click();
  await page.getByLabel('새 해금 티어 이름').fill('후기 제련');
  await page.getByLabel('새 해금 티어 번호').fill('4');
  await page.getByRole('button', { name: '티어 추가' }).click();
  await page.getByRole('button', { name: '후기 제련', exact: true }).click();
  await page.getByRole('button', { name: '소규모 마일스톤 추가' }).click();
  const minor = page.getByRole('dialog', { name: 'T4-1 소규모 마일스톤 추가' });
  await minor.getByLabel('소규모 마일스톤 이름').fill('특수 금속 제련');
  await minor.getByRole('button', { name: '마일스톤 추가' }).click();
  await expect(page.getByRole('row').filter({ hasText: '특수 금속 제련' })).toContainText('티어 진입 시 자동 해금');
  await page.locator('.content-tabs').getByRole('button', { name: '기본 제작법', exact: true }).click();
  await page.getByLabel('새 기본 제작법 이름').fill('특수 제련법');
  await page.locator('.catalog-view').getByLabel('분류', { exact: true }).selectOption('금속 가공');
  await page.getByLabel('기본 제작법 결과 아이템').selectOption('iron');
  await page.getByRole('button', { name: '제작법 추가' }).click();
  await sheet.click();
  const iron = page.locator('[data-row-id="iron"]');
  await iron.getByLabel('분류', { exact: true }).selectOption('특수 금속');
  await iron.getByLabel('해금 티어').selectOption({ label: 'T4-1 · 특수 금속 제련' });
  await iron.getByLabel('기본 제작법').selectOption({ label: '특수 제련법' });
  await lists.click();
  await page.locator('.content-tabs').getByRole('button', { name: '기본 제작법', exact: true }).click();
  await page.getByRole('button', { name: '특수 제련법 기본 제작법 목록에서 삭제' }).click();
  await page.locator('.content-tabs').getByRole('button', { name: '분류', exact: true }).click();
  page.once('dialog', dialog => dialog.accept());
  await page.getByRole('button', { name: '특수 금속 분류 삭제' }).click();
  await page.locator('.content-tabs').getByRole('button', { name: '해금 티어', exact: true }).click();
  page.once('dialog', dialog => dialog.accept());
  await page.getByRole('button', { name: '후기 제련 해금 티어 삭제' }).click();
  await sheet.click();
  await expect(iron.getByLabel('분류', { exact: true })).toHaveValue('');
  await expect(iron.getByLabel('해금 티어')).toHaveValue('');
  await expect(iron.getByLabel('기본 제작법')).toHaveValue('');
  await expect(iron.getByLabel('기본 제작법').locator('option').filter({ hasText: '특수 제련법' })).toHaveCount(0);
  await page.locator('.content-tabs').getByRole('button', { name: /^제작법/ }).click();
  await expect(page.locator('.data-table input[aria-label="제작법 이름"][value="특수 제련법"]')).toBeAttached();
  await expect(page.locator('.data-table tr').filter({ has: page.locator('input[value="특수 제련법"]') })
    .getByLabel('분류', { exact: true })).toHaveValue('금속 가공');
});

test('아이디순으로 표시하고 아이디를 수정해도 기존 노드의 제작 연결을 유지한다', async ({ page }) => {
  await page.goto('/');
  const compare = new Intl.Collator('ko', { numeric: true }).compare;
  const names = [...sample.items].sort((a, b) => compare(a.code, b.code)).map(item => item.name);
  await expect(page.getByLabel('아이템 정렬')).toHaveValue('id');
  await expect(page.locator('.inventory-row > span:nth-child(2)')).toHaveText(names);
  await page.getByRole('button', { name: '시트', exact: true }).click();
  const codes = page.locator('.data-table input[aria-label="아이템 아이디"]');
  await expect(codes).toHaveCount(sample.items.length);
  expect(await codes.evaluateAll(inputs => inputs.map(input => (input as HTMLInputElement).value))).toEqual(sample.items.map(item => item.code).sort(compare));
  const iron = page.locator('[data-row-id="iron"]').getByRole('textbox', { name: '아이템 아이디' });
  await iron.fill('a-2');
  await iron.press('Enter');
  await expect(codes.first()).toHaveValue('a-2');
  await iron.fill('coal');
  await iron.press('Enter');
  await expect(page.getByRole('alert')).toContainText('이미 사용 중인 아이디');
  await expect(iron).toHaveValue('a-2');
  await page.getByRole('button', { name: '다이어그램', exact: true }).click();
  await expect(page.getByRole('group', { name: 'Edge from node-iron to node-roll' })).toBeAttached();
});

test('선택한 아이디를 일괄 이동하고 중복이면 일부 행도 바꾸지 않는다', async ({ page }) => {
  await page.goto('/');
  await page.getByRole('button', { name: '시트', exact: true }).click();
  const code = (id: string) => page.locator(`[data-row-id="${id}"]`).getByRole('textbox', { name: '아이템 아이디' });
  for (const [id, value] of [['iron', 'item-1'], ['coal', 'item-2'], ['copper', 'item-4']] as const) {
    await code(id).fill(value);
    await code(id).press('Enter');
  }
  for (const id of ['iron', 'coal']) await page.locator(`[data-row-id="${id}"]`).getByRole('checkbox', { name: /행 선택/ }).check();
  const increase = page.getByRole('button', { name: '아이디 +1', exact: true });
  const decrease = page.getByRole('button', { name: '아이디 -1', exact: true });
  await increase.click();
  await expect(code('iron')).toHaveValue('item-2');
  await expect(code('coal')).toHaveValue('item-3');
  await increase.click();
  await expect(page.getByRole('alert')).toContainText('이미 사용 중인 아이디입니다 (item-4)');
  await expect(code('iron')).toHaveValue('item-2');
  await expect(code('coal')).toHaveValue('item-3');
  await expect(code('copper')).toHaveValue('item-4');
  await page.getByRole('button', { name: '실행 취소', exact: true }).click();
  await expect(code('iron')).toHaveValue('item-1');
  await expect(code('coal')).toHaveValue('item-2');
  await decrease.click();
  await expect(code('iron')).toHaveValue('item-0');
  await expect(code('coal')).toHaveValue('item-1');
  await expect(page.locator('.content-tabs').getByRole('button')).toHaveText(['아이템 13', '제작법 9', '건물 3', '연구 0', '메인 목표 0', '서브 목표 0']);
});

test('건물 추가 시 두 슬롯을 정하고 제작법의 입력 종류 한도를 지킨다', async ({ page }) => {
  await page.goto('/');
  await page.getByRole('button', { name: '시트', exact: true }).click();
  const contentTabs = page.locator('.content-tabs');
  await contentTabs.getByRole('button', { name: /^건물/ }).click();
  await page.getByRole('button', { name: '건물 추가', exact: true }).click();
  const create = page.getByRole('button', { name: '건물 만들기' });
  await expect(create).toBeDisabled();
  await page.getByLabel('새 건물 이름').fill('시험 설비');
  await page.getByLabel('새 건물 입력 슬롯').fill('1');
  await expect(create).toBeDisabled();
  await page.getByLabel('새 건물 출력 슬롯').fill('0');
  await create.click();
  const newBuilding = page.locator('.data-table tr').filter({ has: page.locator('input[value="시험 설비"]') });
  await expect(newBuilding.getByLabel('건물 아이디')).toHaveValue('building-1');
  await expect(newBuilding.getByLabel('출력 슬롯')).toHaveValue('0');
  await newBuilding.getByLabel('출력 슬롯').fill('14');
  await newBuilding.getByLabel('출력 슬롯').press('Enter');
  await expect(newBuilding.getByLabel('출력 슬롯')).toHaveValue('14');
  const propertySlots = page.locator('.properties').getByLabel('출력 슬롯');
  await expect(propertySlots).toHaveValue('14');
  await propertySlots.fill('20');
  await propertySlots.press('Enter');
  await expect(newBuilding.getByLabel('출력 슬롯')).toHaveValue('20');

  await contentTabs.getByRole('button', { name: /^제작법/ }).click();
  const steel = page.locator('[data-row-id="smelt-steel"]');
  const iron = page.locator('[data-row-id="smelt-iron"]');
  const building = iron.getByLabel('제작 건물');
  const visibleNames = ['가공기', '시험 설비', '제련로', '조립기'].sort(new Intl.Collator('ko').compare);
  await expect(building.locator('option')).toHaveText(['—', ...visibleNames]);
  await expect(iron.getByLabel('제작법 아이디')).toHaveValue('smelt-iron');
  await iron.getByLabel('제작법 이름').click();
  await building.selectOption({ label: '시험 설비' });
  await expect(page.locator('.properties').getByLabel('입력 재료 추가')).toBeDisabled();
  const ingredients = iron.getByLabel('입력 재료', { exact: true });
  await ingredients.fill('철광석 × 1 | 석탄 × 1');
  await ingredients.press('Enter');
  await expect(page.getByRole('alert')).toContainText('입력 슬롯 1개를 초과');
  await expect(ingredients).toHaveValue('철광석 × 1');
  await steel.getByLabel('제작 건물').selectOption({ label: '시험 설비' });
  await expect(steel.getByLabel('제작 건물')).toHaveValue('smelter');
});

test('제작법 추가와 편집에 건물의 출력 슬롯 한도를 적용한다', async ({ page }) => {
  await page.goto('/');
  await page.getByRole('button', { name: '시트', exact: true }).click();
  const tabs = page.locator('.content-tabs');
  await tabs.getByRole('button', { name: /^건물/ }).click();
  await page.getByRole('button', { name: '건물 추가' }).click();
  const building = page.getByRole('dialog', { name: '새 건물' });
  await building.getByLabel('새 건물 이름').fill('단일 출력 설비');
  await building.getByLabel('새 건물 입력 슬롯').fill('2');
  await building.getByLabel('새 건물 출력 슬롯').fill('1');
  await building.getByRole('button', { name: '건물 만들기' }).click();

  await tabs.getByRole('button', { name: /^제작법/ }).click();
  await page.getByRole('button', { name: '행 추가' }).click();
  const recipe = page.getByRole('dialog', { name: '새 제작법' });
  await recipe.getByLabel('새 제작법 이름').fill('단일 출력 제작법');
  const addOutput = recipe.getByLabel('출력 결과물 추가');
  await addOutput.selectOption('iron');
  await addOutput.selectOption('copper');
  await recipe.getByLabel('제작 건물').selectOption({ label: '단일 출력 설비' });
  await expect(addOutput).toBeDisabled();
  const submit = recipe.getByRole('button', { name: '제작법 만들기' });
  await submit.click();
  await expect(recipe.getByRole('alert')).toContainText('출력 슬롯 1개를 초과');
  await recipe.getByRole('button', { name: '출력 결과물 삭제' }).last().click();
  await recipe.getByLabel('출력 결과물 수량').fill('7');
  await submit.click();
  await expect(recipe).toHaveCount(0);
  await expect(page.locator('.properties').getByLabel('출력 결과물 추가')).toBeDisabled();

  const saved = page.locator('.data-table tr').filter({ has: page.locator('input[value="단일 출력 제작법"]') });
  const outputs = saved.getByLabel('출력 결과물', { exact: true });
  await outputs.fill('철 주괴 × 7 | 구리 주괴 × 2');
  await outputs.press('Enter');
  await expect(page.locator('.notice')).toContainText('출력 슬롯 1개를 초과');
  await expect(outputs).toHaveValue('철 주괴 × 7');

  await tabs.getByRole('button', { name: /^건물/ }).click();
  const buildingRow = page.locator('.data-table tr').filter({ has: page.locator('input[value="단일 출력 설비"]') });
  const outputSlots = buildingRow.getByLabel('출력 슬롯');
  await outputSlots.fill('0');
  await outputSlots.press('Enter');
  await expect(page.locator('.notice')).toContainText('출력 슬롯 0개를 초과');
  await expect(outputSlots).toHaveValue('1');
});
