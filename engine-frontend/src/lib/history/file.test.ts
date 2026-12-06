import { describe, expect, it } from 'vitest';
import { parseSessionFile, serializeSession } from './file';
import { addEntry, newEntry, startRecord } from './log';

describe('session file', () => {
	it('round-trips the starting dataset and the replayable operations', () => {
		let record = startRecord('tree', { values: [2, 1, 3] });
		record = addEntry(record, {
			...newEntry('1', 'insert', 'Insert', { value: 5 }, 'replacesState'),
			status: 'done'
		});
		record = addEntry(record, {
			...newEntry('2', 'height', 'Height', {}, 'producesValue'),
			status: 'done'
		});
		const parsed = parseSessionFile(serializeSession(record));
		expect(parsed).toEqual({
			ok: true,
			file: {
				format: 'stepwise-session',
				version: 1,
				datasetType: 'tree',
				initialPayload: { values: [2, 1, 3] },
				opLog: [{ operationId: 'insert', options: { value: 5 } }]
			}
		});
	});

	const good = {
		format: 'stepwise-session',
		version: 1,
		datasetType: 'matrix',
		initialPayload: { rows: 2, columns: 2 },
		opLog: []
	};

	it.each([
		['not json', '{oops', 'not a JSON file'],
		['an array', '[]', 'not a Stepwise'],
		['another format', JSON.stringify({ ...good, format: 'other' }), 'not a Stepwise'],
		['a future version', JSON.stringify({ ...good, version: 2 }), 'version'],
		['an unknown dataset', JSON.stringify({ ...good, datasetType: 'heap' }), 'dataset type'],
		['no starting dataset', JSON.stringify({ ...good, initialPayload: 3 }), 'starting dataset'],
		['no log', JSON.stringify({ ...good, opLog: 'x' }), 'operation log'],
		[
			'a malformed entry',
			JSON.stringify({ ...good, opLog: [{ operationId: 4, options: {} }] }),
			'Operation 1'
		]
	])('rejects %s', (_name, text, message) => {
		const parsed = parseSessionFile(text);
		expect(parsed.ok).toBe(false);
		if (!parsed.ok) expect(parsed.error).toContain(message);
	});

	it('accepts a file with an empty log', () => {
		expect(parseSessionFile(JSON.stringify(good)).ok).toBe(true);
	});
});
