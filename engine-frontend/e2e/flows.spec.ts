import { expect, test, type Page } from '@playwright/test';
import { mockEngine, type MockOperation, type RunScript } from './mockEngine';

const intShape = { type: 'int', nullable: false };

const operations: MockOperation[] = [
	{
		id: 'walk',
		label: 'Walk',
		effect: 'readOnly',
		options: [{ name: 'start', kind: 'node' }],
		steps: [
			{ type: 'NodeSettled', visual: { kind: 'highlightNode', bind: { node: 'node' } } },
			{ type: 'EdgeUsed', visual: { kind: 'highlightEdge', bind: { from: 'from', to: 'to' } } }
		]
	},
	{ id: 'long-run', label: 'Long run', effect: 'readOnly' },
	{
		id: 'add-edge',
		label: 'Add edge',
		effect: 'replacesState',
		options: [
			{ name: 'from', kind: 'node' },
			{ name: 'to', kind: 'node' }
		]
	},
	{
		id: 'dijkstra',
		label: 'Dijkstra',
		effect: 'readOnly',
		returns: {
			description: 'The cheapest path.',
			value: { type: 'list', nullable: false, item: intShape }
		}
	},
	{
		id: 'bellman-ford',
		label: 'Bellman-Ford',
		effect: 'readOnly',
		returns: {
			description: 'The cheapest path.',
			value: { type: 'list', nullable: false, item: intShape }
		}
	},
	{
		id: 'edge-list',
		label: 'Edge list',
		effect: 'readOnly',
		returns: {
			description: 'All edges.',
			value: {
				type: 'list',
				nullable: false,
				item: {
					type: 'object',
					nullable: false,
					fields: [
						{ name: 'from', ...intShape },
						{ name: 'to', ...intShape }
					]
				}
			}
		}
	},
	{ id: 'nested', label: 'Nested', effect: 'readOnly' },
	{ id: 'broken', label: 'Broken', effect: 'readOnly' }
];

const scripts: Record<string, RunScript> = {
	walk: {
		steps: [
			{ stepType: 'NodeSettled', payload: { node: 0 } },
			{ stepType: 'EdgeUsed', payload: { from: 0, to: 2 } },
			{ stepType: 'NodeSettled', payload: { node: 2 } },
			{ stepType: 'EdgeUsed', payload: { from: 2, to: 3 } },
			{ stepType: 'NodeSettled', payload: { node: 3 } }
		]
	},
	'long-run': { coalesced: { totalSteps: 5000, countsByType: { NodeVisited: 5000 } } },
	dijkstra: { result: [0, 2, 3], stats: { steps: 5, workUnits: 9, elapsedMs: 0.4 } },
	'bellman-ford': { result: [0, 2, 3], stats: { steps: 12, workUnits: 9, elapsedMs: 0.9 } },
	'edge-list': {
		result: [
			{ from: 0, to: 1 },
			{ from: 1, to: 3 }
		]
	},
	nested: { result: { a: { b: [1, 2] } } },
	broken: { fail: 'Node 99 is out of range.' }
};

async function start(page: Page, operationId: string) {
	const engine = await mockEngine(page, operations, scripts);
	await page.goto(`/?op=${operationId}`);
	await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
	await page.getByRole('button', { name: 'Connect' }).click();
	await page.getByRole('button', { name: 'New graph session' }).click();
	await expect(page.getByRole('img', { name: /^Graph/ })).toBeVisible();
	return engine;
}

async function pick(page: Page, label: string) {
	await page.getByRole('navigation').getByRole('button', { name: label, exact: true }).click();
}

const run = (page: Page) => page.getByRole('button', { name: 'Run', exact: true }).click();
const player = (page: Page) => page.getByRole('group', { name: 'Step player' });

test('lists the operations the engine describes', async ({ page }) => {
	await mockEngine(page, operations, scripts);
	await page.goto('/');
	await expect(page.getByRole('navigation').getByRole('button', { name: 'Walk' })).toBeVisible();
	await expect(
		page.getByRole('navigation').getByRole('button', { name: 'Dijkstra' })
	).toBeVisible();
});

test('plays a run step by step', async ({ page }) => {
	await start(page, 'walk');
	await run(page);

	await expect(player(page)).toContainText('Step 1 of 5');
	await page.getByRole('button', { name: 'Pause' }).click();
	for (let i = 0; i < 3; i++) await page.getByRole('button', { name: /^Next:/ }).click();
	await expect(player(page)).toContainText('Step 4 of 5');

	await page.getByRole('slider').fill('2');
	await expect(player(page)).toContainText('Step 3 of 5');

	await page.getByRole('button', { name: 'skip to end' }).click();
	await expect(player(page)).toContainText('Done.');
	await page.getByRole('button', { name: 'Replay' }).click();
	await expect(player(page)).toContainText('Step 1 of 5');
});

test('summarises a trace that is too long to replay', async ({ page }) => {
	await start(page, 'long-run');
	await run(page);
	await expect(page.getByText('too many to replay')).toBeVisible();
	await expect(page.getByText('NodeVisited x 5000')).toBeVisible();
});

test('shows results in the shape they come in', async ({ page }) => {
	await start(page, 'dijkstra');
	await run(page);
	await expect(page.getByTestId('result-list')).toContainText('2');

	await pick(page, 'Edge list');
	await run(page);
	await expect(page.getByTestId('result-table')).toContainText('from');

	await pick(page, 'Nested');
	await run(page);
	await expect(page.getByTestId('result-json')).toContainText('"b"');
});

test('shows why an operation failed', async ({ page }) => {
	await start(page, 'broken');
	await run(page);
	await expect(page.getByRole('region', { name: 'Result' })).toContainText(
		'Node 99 is out of range.'
	);
});

test('compares two runs', async ({ page }) => {
	await start(page, 'dijkstra');
	await run(page);
	await pick(page, 'Bellman-Ford');
	await run(page);

	await page.getByLabel('Compare Dijkstra').check();
	await page.getByLabel('Compare Bellman-Ford').check();
	const card = page.getByTestId('compare');
	await expect(card).toContainText('Both returned the same value.');
	await expect(card).toContainText('12');
});

test('undoes the last change by rebuilding the session', async ({ page }) => {
	const engine = await start(page, 'add-edge');
	await page.getByRole('textbox', { name: 'From' }).fill('0');
	await page.getByRole('textbox', { name: 'To' }).fill('5');
	await run(page);
	await expect(page.getByRole('region', { name: 'History' }).getByRole('listitem')).toHaveCount(1);

	engine.clearSent();
	await page.getByRole('button', { name: 'Undo' }).click();
	await expect(page.getByRole('region', { name: 'History' }).getByRole('listitem')).toHaveCount(0);
	expect(engine.sent.find((m) => m.type === 'rehydrateSession')).toMatchObject({ opLog: [] });
	await expect(page.getByRole('button', { name: 'Undo' })).toBeDisabled();
});

test('saves a session and loads it back', async ({ page }) => {
	const engine = await start(page, 'add-edge');
	await page.getByRole('textbox', { name: 'From' }).fill('0');
	await page.getByRole('textbox', { name: 'To' }).fill('5');
	await run(page);

	const download = page.waitForEvent('download');
	await page.getByRole('button', { name: 'Save' }).click();
	const path = await (await download).path();

	engine.clearSent();
	await page.getByLabel('Load a session file').setInputFiles(path);
	await expect(page.getByRole('region', { name: 'History' }).getByRole('listitem')).toHaveCount(1);
	expect(engine.sent.find((m) => m.type === 'rehydrateSession')).toMatchObject({
		datasetType: 'graph',
		opLog: [{ operationId: 'add-edge', options: { from: 0, to: 5 } }]
	});
});

test('rejects a file that is not a session', async ({ page }) => {
	await start(page, 'walk');
	await page.getByLabel('Load a session file').setInputFiles({
		name: 'other.json',
		mimeType: 'application/json',
		buffer: Buffer.from('[1, 2]')
	});
	await expect(page.getByText('This is not a Stepwise session file.')).toBeVisible();
});
