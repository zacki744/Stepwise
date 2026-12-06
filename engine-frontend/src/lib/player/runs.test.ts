import { describe, expect, it } from 'vitest';
import type { ServerMessage, StepEventMessage } from '../protocol/messages';
import { applyMessage, startRun } from './runs';

const step = (stepType: string, payload: unknown = null): StepEventMessage => ({
	type: 'stepEvent',
	stepType,
	description: stepType,
	payload
});

describe('applyMessage', () => {
	it('collects steps while the run is in progress', () => {
		let run = startRun('r1', 'op', null);
		run = applyMessage(run, step('A', { node: 1 }))!;
		run = applyMessage(run, step('B'))!;

		expect(run.steps.map((s) => s.stepType)).toEqual(['A', 'B']);
		expect(run.status).toBe('running');
	});

	it('records the result and stats on completion', () => {
		const run = applyMessage(startRun('r1', 'op', null), {
			type: 'operationComplete',
			requestId: 'r1',
			resultSummary: { distance: 7 },
			stats: { steps: 3, workUnits: 10, elapsedMs: 1.5 }
		})!;

		expect(run.status).toBe('complete');
		expect(run.resultSummary).toEqual({ distance: 7 });
		expect(run.stats).toEqual({ steps: 3, workUnits: 10, elapsedMs: 1.5 });
	});

	it('records a failure reason', () => {
		const run = applyMessage(startRun('r1', 'op', null), {
			type: 'operationFailed',
			requestId: 'r1',
			reason: 'Invalid options'
		})!;
		expect(run.status).toBe('failed');
		expect(run.failure).toBe('Invalid options');
	});

	it('ignores completion and failure of some other request', () => {
		const started = startRun('r1', 'op', null);
		expect(
			applyMessage(started, { type: 'operationComplete', requestId: 'other', resultSummary: null })
		).toBe(started);
		expect(
			applyMessage(started, { type: 'operationFailed', requestId: 'other', reason: 'x' })
		).toBe(started);
	});

	it('keeps a coalesced summary instead of a step', () => {
		const run = applyMessage(
			startRun('r1', 'op', null),
			step('TraceCoalesced', { totalSteps: 9000, countsByType: { NodeVisited: 9000 } })
		)!;

		expect(run.steps).toEqual([]);
		expect(run.coalesced).toEqual({ totalSteps: 9000, countsByType: { NodeVisited: 9000 } });
	});

	it('does not add steps after the run finished, or change a missing run', () => {
		const done = applyMessage(startRun('r1', 'op', null), {
			type: 'operationComplete',
			requestId: 'r1',
			resultSummary: null
		})!;
		expect(applyMessage(done, step('Late'))!.steps).toEqual([]);
		expect(applyMessage(null, step('A'))).toBeNull();
	});

	it('leaves the run alone for unrelated messages', () => {
		const run = startRun('r1', 'op', null);
		const messages: ServerMessage[] = [
			{ type: 'sessionReady', sessionId: 's' },
			{ type: 'error', code: 'x', message: 'y' }
		];
		for (const message of messages) expect(applyMessage(run, message)).toBe(run);
	});
});
