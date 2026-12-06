import { describe, expect, it } from 'vitest';
import type { VisualHint } from '../operations/descriptors';
import type { DatasetSnapshot } from '../render/snapshots';
import { clampIndex, computeView } from './view';
import { applyMessage, startRun, type Run } from './runs';

const before: DatasetSnapshot = { datasetType: 'graph', payload: { nodeCount: 3, edges: [] } };
const after: DatasetSnapshot = {
	datasetType: 'graph',
	payload: { nodeCount: 3, edges: [[0, 1, 1]] }
};

const visuals: Record<string, VisualHint> = {
	Visit: { kind: 'highlightNode', bind: { node: 'node' } },
	Link: { kind: 'highlightEdge', bind: { from: 'from', to: 'to' } }
};
const visualFor = (_operation: string, type: string) => visuals[type];

function finished(...steps: [string, unknown][]): Run {
	let run = startRun('r', 'op', before);
	for (const [stepType, payload] of steps)
		run = applyMessage(run, { type: 'stepEvent', stepType, description: stepType, payload })!;
	return applyMessage(run, { type: 'operationComplete', requestId: 'r', resultSummary: null })!;
}

describe('clampIndex', () => {
	it('keeps the position between the start and the end', () => {
		expect(clampIndex(-3, 5)).toBe(0);
		expect(clampIndex(2.7, 5)).toBe(2);
		expect(clampIndex(9, 5)).toBe(5);
	});
});

describe('computeView', () => {
	const run = finished(
		['Visit', { node: 0 }],
		['Visit', { node: 2 }],
		['Link', { from: 0, to: 1 }]
	);

	it('shows the dataset as it was while steps play, lighting the current step', () => {
		const view = computeView(run, 1, after, visualFor);

		expect(view.dataset).toBe(before);
		expect(view.highlights.nodes).toEqual([2]);
		expect(view.step?.stepType).toBe('Visit');
		expect([view.index, view.total, view.atEnd]).toEqual([1, 3, false]);
	});

	it('leaves a trail of everything the earlier steps touched', () => {
		const view = computeView(run, 2, after, visualFor);

		expect(view.trail.nodes).toEqual([0, 2]);
		expect(view.highlights.edges).toEqual([[0, 1]]);
		expect(computeView(run, 0, after, visualFor).trail.nodes).toEqual([]);
	});

	it('shows the current dataset with nothing lit at the end', () => {
		const view = computeView(run, 3, after, visualFor);

		expect(view.dataset).toBe(after);
		expect(view.atEnd).toBe(true);
		expect(view.highlights.nodes).toEqual([]);
		expect(view.step).toBeNull();
	});

	it('clamps a position past the end', () => {
		expect(computeView(run, 99, after, visualFor).atEnd).toBe(true);
	});

	it('goes straight to the end when the trace was coalesced, failed or had no steps', () => {
		const coalesced = applyMessage(startRun('r', 'op', before), {
			type: 'stepEvent',
			stepType: 'TraceCoalesced',
			description: '',
			payload: { totalSteps: 9999, countsByType: {} }
		})!;
		const failed = applyMessage(startRun('r', 'op', before), {
			type: 'operationFailed',
			requestId: 'r',
			reason: 'x'
		})!;
		for (const r of [
			applyMessage(coalesced, { type: 'operationComplete', requestId: 'r', resultSummary: null })!,
			failed,
			finished()
		]) {
			const view = computeView(r, 0, after, visualFor);
			expect(view.dataset).toBe(after);
			expect(view.atEnd).toBe(true);
		}
	});

	it('shows the starting dataset while the run is still in progress', () => {
		const view = computeView(startRun('r', 'op', before), 0, after, visualFor);
		expect(view.dataset).toBe(before);
		expect(view.atEnd).toBe(false);
	});

	it('shows the current dataset when there is no run, or the run had no starting dataset', () => {
		expect(computeView(null, 0, after, visualFor).dataset).toBe(after);
		const noBefore = { ...finished(['Visit', { node: 0 }]), before: null };
		expect(computeView(noBefore, 0, after, visualFor).dataset).toBe(after);
	});

	it('draws nothing for a step type with no declared visual', () => {
		const view = computeView(finished(['Mystery', { node: 1 }]), 0, after, visualFor);
		expect(view.highlights.nodes).toEqual([]);
		expect(view.step?.stepType).toBe('Mystery');
	});
});
