import { expect, test } from '@playwright/test';
import type { Locator, Page } from '@playwright/test';
import { DIAGRAM_GRID_GAP } from '../../src/model/diagramGrid';
import { sample } from '../../src/model/sample';
import type { Project } from '../../src/model/schema';

const edgeFor = (page: Page) => page.getByRole('group', { name: 'Edge from node-iron-ore to node-smelt-iron', exact: true });
const pathFor = (page: Page) => edgeFor(page).locator('.react-flow__edge-path');
const obstacleFor = (page: Page) => page.locator('.react-flow__node[data-id="obstacle"]');

async function openProject(page: Page, grouped = false) {
  const project = structuredClone(sample);
  project.name = '연결선 우회 테스트';
  project.nodes = project.nodes.filter(node => ['node-iron-ore', 'node-smelt-iron'].includes(node.id));
  project.nodes[0]!.position = { x: 0, y: 150 };
  project.nodes[1]!.position = { x: 610, y: 150 };
  project.nodes.push({
    id: 'obstacle', entityType: 'item', referencedEntityId: 'coal', position: { x: 305, y: grouped ? 225 : 275 },
    displaySettings: grouped ? { groupId: 'blocker' } : {},
  });
  if (grouped) {
    project.groups.push({ id: 'blocker', name: '장애물 그룹', color: '#53dfb4', collapsed: false });
  }
  project.edges = project.edges.filter(edge => edge.sourceNodeId === 'node-iron-ore' && edge.targetNodeId === 'node-smelt-iron');
  project.settings.routing = 'straight';
  await loadDiagram(page, project);
  await expect(pathFor(page)).toHaveAttribute('d', /^M [^A-Z]+ L [^A-Z]+$/);
}

async function loadDiagram(page: Page, project: Project) {
  await page.goto('/');
  const chooser = page.waitForEvent('filechooser');
  await page.getByRole('button', { name: '프로젝트 열기', exact: true }).click();
  await (await chooser).setFiles({
    name: 'routing.craftplan', mimeType: 'application/json', buffer: Buffer.from(JSON.stringify(project)),
  });
  await expect(page.getByRole('textbox', { name: '프로젝트 이름' })).toHaveValue(project.name);
}

async function pathAvoids(page: Page, obstacle: Locator) {
  const box = (await obstacle.boundingBox())!;
  return pathFor(page).evaluate((element, { rect, clearance }) => {
    const path = element as SVGPathElement;
    const matrix = path.getScreenCTM()!;
    const padding = clearance * matrix.a;
    const length = path.getTotalLength();
    for (let distance = 0; distance < length; distance += .5) {
      const { x, y } = path.getPointAtLength(distance).matrixTransform(matrix);
      if (x > rect.x - padding && x < rect.x + rect.width + padding &&
        y > rect.y - padding && y < rect.y + rect.height + padding) return false;
    }
    return true;
  }, { rect: box, clearance: 2 * DIAGRAM_GRID_GAP - .05 });
}

async function selectEdge(page: Page) {
  const point = await pathFor(page).evaluate(element => {
    const path = element as SVGPathElement;
    const { x, y } = path.getPointAtLength(path.getTotalLength() / 2).matrixTransform(path.getScreenCTM()!);
    return { x, y };
  });
  await page.mouse.click(point.x, point.y);
  await expect(edgeFor(page)).toHaveClass(/\bselected\b/);
}

test('노드를 옮기는 동안 연결선이 즉시 우회하고 이동을 되돌리면 직선으로 돌아간다', async ({ page }) => {
  await openProject(page);
  const path = pathFor(page);
  const original = await path.getAttribute('d');
  const obstacle = obstacleFor(page);
  const box = (await obstacle.boundingBox())!;
  const source = (await page.locator('[data-id="node-iron-ore"].react-flow__node').boundingBox())!;
  const x = box.x + box.width / 2;
  await page.mouse.move(x, box.y + box.height / 2);
  await page.mouse.down();
  await page.mouse.move(x, source.y + source.height / 2, { steps: 10 });
  await expect(path).toHaveAttribute('d', / L .+ L /);
  expect(await pathAvoids(page, obstacle)).toBe(true);
  await page.mouse.up();
  await expect(path).toHaveAttribute('d', / L .+ L /);
  await page.locator('.topbar').getByRole('button', { name: '실행 취소', exact: true }).click();
  await expect(path).toHaveAttribute('d', original!);
});

test('접힌 그룹을 우회하고 연결선을 선택해도 수동 꺾임점 없이 스타일을 바꿀 수 있다', async ({ page }) => {
  await openProject(page, true);
  await page.getByRole('button', { name: '그룹 접기' }).click();
  const group = page.locator('.react-flow__node[data-id="group:blocker"]');
  const path = pathFor(page);
  await expect(path).toHaveAttribute('d', / L .+ L /);
  expect(await pathAvoids(page, group)).toBe(true);
  await selectEdge(page);
  await expect(page.locator('.route-handle')).toHaveCount(0);
  await page.getByRole('button', { name: '다이어그램 설정' }).click();
  await expect(page.getByRole('button', { name: '자동 경로 복원' })).toHaveCount(0);
  await page.getByLabel('선택한 연결선 스타일').selectOption('curve');
  await expect(path).toHaveAttribute('d', / C /);
  expect(await pathAvoids(page, group)).toBe(true);
});

function pressProject() {
  const project = structuredClone(sample);
  const positions = {
    'node-iron': { x: -280, y: 150 }, 'node-roll': { x: 0, y: 150 },
    'node-plate': { x: 610, y: 385 }, 'node-rod': { x: 610, y: 0 },
  };
  project.nodes = project.nodes.flatMap(node => {
    const position = positions[node.id as keyof typeof positions];
    return position ? [{ ...node, position }] : [];
  });
  project.edges = [
    { id: 'press-input', sourceNodeId: 'node-iron', targetNodeId: 'node-roll', targetSlot: 0, edgeType: 'input', routingSettings: {} },
    { id: 'plate-output', sourceNodeId: 'node-roll', targetNodeId: 'node-plate', sourceSlot: 0, edgeType: 'output', routingSettings: {} },
    { id: 'rod-output', sourceNodeId: 'node-roll', targetNodeId: 'node-rod', sourceSlot: 1, edgeType: 'output', routingSettings: {} },
  ];
  return project;
}

test('같은 건물의 출력선이 교차하면 브리지를 표시하고 설정에서 켜거나 끌 수 있다', async ({ page }) => {
  const project = pressProject();
  project.name = '출력 교차 테스트';
  project.settings.routing = 'straight';
  await loadDiagram(page, project);
  const bridges = page.locator('.react-flow__edge-path[d*=" A "]');
  await expect(bridges).toHaveCount(1);
  await page.getByRole('button', { name: '다이어그램 설정' }).click();
  const setting = page.getByRole('checkbox', { name: '연결선 브리지' });
  await setting.uncheck();
  await expect(bridges).toHaveCount(0);
  await setting.check();
  await expect(bridges).toHaveCount(1);
});

test('같은 출력 슬롯의 선은 첫 구간만 공유하고 내려가는 구간을 각각 그린다', async ({ page }) => {
  const project = pressProject();
  project.name = '출력선 분리 테스트';
  project.nodes.find(node => node.id === 'node-rod')!.position.y = 0;
  project.nodes.push({ id: 'wire-output-node', referencedEntityId: 'wire', entityType: 'item',
    position: { x: 610, y: 610 }, displaySettings: {} });
  project.recipes.find(recipe => recipe.id === 'draw')!.inputs = [{ itemId: 'iron', amount: 1 }];
  project.edges.find(edge => edge.id === 'plate-output')!.sourceSlot = 1;
  project.edges.push({ id: 'wire-output', sourceNodeId: 'node-roll', targetNodeId: 'wire-output-node',
    sourceSlot: 1, edgeType: 'output', routingSettings: {} });
  project.settings.bridges = false;
  await loadDiagram(page, project);

  const lower = page.locator('path.react-flow__edge-path:is([id="plate-output"], [id="wire-output"])');
  await expect(lower).toHaveCount(2);
  const points = await lower.evaluateAll(paths => paths.map(path =>
    Array.from(path.getAttribute('d')!.matchAll(/[ML] ([^ ]+) ([^ ]+)/g), match => ({ x: Number(match[1]), y: Number(match[2]) }))));
  const [first, second] = points;
  expect(first![0]).toEqual(second![0]);
  expect(first![1]!.y).toBe(first![0]!.y);
  expect(second![1]!.y).toBe(second![0]!.y);
  expect(Math.min(first![1]!.x, second![1]!.x)).toBeGreaterThan(first![0]!.x);
  expect(Math.abs(first![1]!.x - second![1]!.x)).toBeGreaterThanOrEqual(4);
  expect(first![2]!.x).toBe(first![1]!.x);
  expect(second![2]!.x).toBe(second![1]!.x);
});
