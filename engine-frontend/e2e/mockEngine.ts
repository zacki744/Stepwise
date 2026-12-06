import type { Page, WebSocketRoute } from '@playwright/test';

// A stand-in for the engine: GET /operations and the WebSocket protocol, with just enough behaviour for the
// flows in these tests. The wire shapes follow docs and Engine.Protocol/Messages.cs.

type Json = Record<string, unknown>;

export interface MockOperation {
	id: string;
	/** Defaults to graph. */
	datasetType?: 'matrix' | 'graph' | 'tree';
	label: string;
	effect: 'readOnly' | 'replacesState' | 'producesNewDataset' | 'producesValue';
	options?: { name: string; kind: string }[];
	returns?: { description: string; value: unknown } | null;
	steps?: { type: string; visual: Json }[];
}

export interface RunScript {
	/** Step events streamed before the operation completes. */
	steps?: { stepType: string; payload: Json }[];
	/** Sent as TraceCoalesced instead of steps. */
	coalesced?: { totalSteps: number; countsByType: Record<string, number> };
	result?: unknown;
	stats?: { steps: number; workUnits: number; elapsedMs: number };
	fail?: string;
}

export const GRAPH = {
	nodeCount: 6,
	edges: [
		[0, 1, 4],
		[1, 0, 4],
		[0, 2, 1],
		[2, 0, 1],
		[1, 3, 2],
		[3, 1, 2],
		[2, 3, 5],
		[3, 2, 5],
		[3, 4, 3],
		[4, 3, 3],
		[4, 5, 1],
		[5, 4, 1]
	]
};

export const MATRIX = { rows: 3, columns: 4, cells: [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0] };

export const TREE = {
	root: 0,
	slotCount: 3,
	nodes: [
		[0, 50, 1, 2],
		[1, 30, -1, -1],
		[2, 70, -1, -1]
	]
};

function snapshot(datasetType: string): Json {
	if (datasetType === 'matrix') return { datasetType, payload: MATRIX };
	if (datasetType === 'tree') return { datasetType, payload: TREE };
	return { datasetType: 'graph', payload: GRAPH };
}

function descriptor(op: MockOperation): Json {
	return {
		id: op.id,
		datasetType: op.datasetType ?? 'graph',
		label: op.label,
		category: 'Test',
		description: `The ${op.label} operation.`,
		effect: op.effect,
		options: (op.options ?? []).map((o) => ({
			name: o.name,
			kind: o.kind,
			label: o.name.charAt(0).toUpperCase() + o.name.slice(1),
			required: false,
			default: null,
			choices: null
		})),
		returns: op.returns ?? null,
		steps: (op.steps ?? []).map((s) => ({
			type: s.type,
			description: s.type,
			visual: s.visual,
			payload: []
		})),
		exampleOptions: {}
	};
}

export interface MockEngine {
	/** Every message the page sent, in order. */
	sent: Json[];
	clearSent(): void;
}

export async function mockEngine(
	page: Page,
	operations: MockOperation[],
	scripts: Record<string, RunScript>
): Promise<MockEngine> {
	const sent: Json[] = [];
	let datasetType = 'graph';

	await page.route('http://localhost:5053/operations', (route) =>
		route.fulfill({
			status: 200,
			contentType: 'application/json',
			headers: { 'access-control-allow-origin': '*' },
			body: JSON.stringify(operations.map(descriptor))
		})
	);

	await page.routeWebSocket('**/session', (ws: WebSocketRoute) => {
		ws.onMessage((raw) => {
			const message = JSON.parse(String(raw)) as Json;
			sent.push(message);
			const send = (data: Json) => ws.send(JSON.stringify(data));

			switch (message.type) {
				case 'createSession':
				case 'rehydrateSession': {
					// Pasted text containing BAD is refused, the way the engine refuses a malformed line.
					const payload = message.initialPayload as { text?: string } | undefined;
					if (payload?.text?.includes('BAD')) {
						send({ type: 'error', code: 'invalid_payload', message: 'line 2: not a whole number' });
						break;
					}
					datasetType = String(message.datasetType);
					send({ type: 'sessionReady', sessionId: 's1' });
					break;
				}
				case 'getState':
					send({
						type: 'state',
						requestId: message.requestId,
						state: snapshot(datasetType)
					});
					break;
				case 'executeOperation': {
					const script = scripts[String(message.operationId)] ?? {};
					const requestId = message.requestId;
					if (script.fail) {
						send({ type: 'operationFailed', requestId, reason: script.fail });
						break;
					}
					if (script.coalesced)
						send({
							type: 'stepEvent',
							stepType: 'TraceCoalesced',
							description: 'too many steps',
							payload: script.coalesced
						});
					for (const step of script.steps ?? [])
						send({
							type: 'stepEvent',
							stepType: step.stepType,
							description: step.stepType,
							payload: step.payload
						});
					const op = operations.find((o) => o.id === message.operationId);
					send({
						type: 'operationComplete',
						requestId,
						resultSummary: script.result ?? null,
						stats: script.stats ?? {
							steps: script.steps?.length ?? 0,
							workUnits: 1,
							elapsedMs: 0.1
						},
						...(op?.effect === 'replacesState' ? { finalState: snapshot(datasetType) } : {})
					});
					break;
				}
			}
		});
	});

	return {
		sent,
		clearSent: () => {
			sent.length = 0;
		}
	};
}
