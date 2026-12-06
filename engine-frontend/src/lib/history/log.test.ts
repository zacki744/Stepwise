import { describe, expect, it } from 'vitest';
import {
	addEntry,
	applyMessage,
	changesState,
	compareEntries,
	isBusy,
	newEntry,
	replayLog,
	startRecord,
	undoLast,
	type HistoryEntry
} from './log';

function done(id: string, operationId: string, effect: HistoryEntry['effect']): HistoryEntry {
	return {
		...newEntry(id, operationId, operationId, { k: id }, effect),
		status: 'done',
		stats: { steps: 4, workUnits: 10, elapsedMs: 1.5 }
	};
}

function recordOf(...entries: HistoryEntry[]) {
	return entries.reduce(addEntry, startRecord('graph', { nodeCount: 2, edges: [] }));
}

describe('changesState', () => {
	it('is true for effects that leave a different dataset', () => {
		expect(changesState('replacesState')).toBe(true);
		expect(changesState('producesNewDataset')).toBe(true);
		expect(changesState('replacesStateAndProducesValue')).toBe(true);
		expect(changesState('readOnly')).toBe(false);
		expect(changesState('producesValue')).toBe(false);
		expect(changesState(null)).toBe(false);
	});
});

describe('replayLog', () => {
	it('keeps finished, dataset-changing operations in order', () => {
		const failed: HistoryEntry = { ...done('f', 'bad', 'replacesState'), status: 'failed' };
		const record = recordOf(
			done('1', 'add-edge', 'replacesState'),
			done('2', 'shortest-path', 'readOnly'),
			failed,
			done('3', 'remove-node', 'replacesStateAndProducesValue')
		);
		expect(replayLog(record)).toEqual([
			{ operationId: 'add-edge', options: { k: '1' } },
			{ operationId: 'remove-node', options: { k: '3' } }
		]);
	});
});

describe('applyMessage', () => {
	it('finishes the matching entry with its result and stats', () => {
		const record = recordOf(newEntry('a', 'op', 'Op', {}, 'readOnly'));
		const next = applyMessage(record, {
			type: 'operationComplete',
			requestId: 'a',
			resultSummary: 7,
			stats: { steps: 2, workUnits: 3, elapsedMs: 0.1 }
		});
		expect(next.entries[0]).toMatchObject({ status: 'done', resultSummary: 7 });
		expect(next.entries[0].stats?.steps).toBe(2);
		expect(isBusy(record)).toBe(true);
		expect(isBusy(next)).toBe(false);
	});

	it('records a failure reason and ignores other requests and messages', () => {
		const record = recordOf(newEntry('a', 'op', 'Op', {}, null));
		expect(
			applyMessage(record, { type: 'operationFailed', requestId: 'a', reason: 'nope' }).entries[0]
		).toMatchObject({ status: 'failed', failure: 'nope' });
		expect(applyMessage(record, { type: 'operationFailed', requestId: 'zzz', reason: 'x' })).toBe(
			record
		);
		expect(applyMessage(record, { type: 'sessionReady', sessionId: 's' })).toBe(record);
	});
});

describe('undoLast', () => {
	it('drops the last dataset-changing operation and what ran after it', () => {
		const record = recordOf(
			done('1', 'a', 'replacesState'),
			done('2', 'r1', 'readOnly'),
			done('3', 'b', 'replacesState'),
			done('4', 'r2', 'readOnly')
		);
		const next = undoLast(record);
		expect(next?.entries.map((e) => e.id)).toEqual(['1', '2']);
		expect(undoLast(next!)?.entries).toEqual([]);
	});

	it('is null when no operation changed the dataset', () => {
		expect(undoLast(recordOf(done('1', 'r', 'readOnly')))).toBeNull();
		expect(undoLast(recordOf())).toBeNull();
	});
});

describe('compareEntries', () => {
	it('marks the cheaper side and compares results', () => {
		const a = { ...done('1', 'dijkstra', 'readOnly'), resultSummary: [0, 2, 3] };
		const b = {
			...done('2', 'bellman-ford', 'readOnly'),
			resultSummary: [0, 2, 3],
			stats: { steps: 9, workUnits: 10, elapsedMs: 0.5 }
		};
		const result = compareEntries(a, b);
		expect(result.rows).toEqual([
			{ label: 'steps', a: '4', b: '9', better: 'a' },
			{ label: 'work units', a: '10', b: '10', better: null },
			{ label: 'milliseconds', a: '1.50', b: '0.50', better: 'b' }
		]);
		expect(result.sameResult).toBe(true);
	});

	it('has no verdict on results while a run is unfinished', () => {
		const running = newEntry('1', 'x', 'X', {}, null);
		const result = compareEntries(running, done('2', 'y', null));
		expect(result.sameResult).toBeNull();
		expect(result.rows[0]).toMatchObject({ a: '-', better: null });
	});
});
