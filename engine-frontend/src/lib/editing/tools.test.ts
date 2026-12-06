import { describe, expect, it } from 'vitest';
import {
	addNodeEdit,
	applyClick,
	defaultSettings,
	importPayload,
	insertValueEdit,
	operationsNeeded,
	toolsFor
} from './tools';

describe('toolsFor', () => {
	it('offers tools per dataset type', () => {
		expect(toolsFor('matrix').map((t) => t.id)).toEqual(['paint']);
		expect(toolsFor('graph').map((t) => t.id)).toEqual(['connect', 'disconnect', 'removeNode']);
		expect(toolsFor('tree').map((t) => t.id)).toEqual(['removeValue']);
	});

	it('names the operation each tool needs', () => {
		expect(operationsNeeded('connect')).toEqual(['add-connection']);
		expect(operationsNeeded('removeNode')).toEqual(['remove-graph-node']);
	});
});

describe('applyClick', () => {
	it('paints the chosen value into the clicked cell', () => {
		const result = applyClick(
			'paint',
			null,
			{ ...defaultSettings, value: 7 },
			{ row: 2, column: 3 }
		);
		expect(result.edit).toEqual({
			operationId: 'set-cell',
			options: { row: 2, column: 3, value: 7 }
		});
	});

	it('ignores a click that is not a cell', () => {
		expect(applyClick('paint', null, defaultSettings, { node: 1 })).toEqual({
			pending: null,
			edit: null
		});
	});

	it('connects after two clicks, using the weight and direction settings', () => {
		const first = applyClick('connect', null, defaultSettings, { node: 2 });
		expect(first).toEqual({ pending: 2, edit: null });
		const second = applyClick(
			'connect',
			first.pending,
			{ ...defaultSettings, weight: 4, oneWay: true },
			{ node: 5 }
		);
		expect(second).toEqual({
			pending: null,
			edit: {
				operationId: 'add-connection',
				options: { from: 2, to: 5, weight: 4, directed: true }
			}
		});
	});

	it('disconnects after two clicks, without a weight', () => {
		const second = applyClick('disconnect', 1, defaultSettings, { node: 0 });
		expect(second.edit).toEqual({
			operationId: 'remove-connection',
			options: { from: 1, to: 0, directed: false }
		});
	});

	it('cancels when the same node is clicked twice', () => {
		expect(applyClick('connect', 3, defaultSettings, { node: 3 })).toEqual({
			pending: null,
			edit: null
		});
	});

	it('removes a node or a tree value with one click', () => {
		expect(applyClick('removeNode', null, defaultSettings, { node: 4 }).edit).toEqual({
			operationId: 'remove-graph-node',
			options: { nodeIndex: 4 }
		});
		expect(applyClick('removeValue', null, defaultSettings, { value: 30 }).edit).toEqual({
			operationId: 'remove-node',
			options: { value: 30 }
		});
		expect(applyClick('removeValue', null, defaultSettings, { node: 1 }).edit).toBeNull();
	});
});

describe('quick edits', () => {
	it('adds one node', () => {
		expect(addNodeEdit()).toEqual({ operationId: 'add-node', options: { count: 1 } });
	});

	it.each([
		['55', 55],
		[' -3 ', -3]
	])('inserts %s', (text, value) => {
		expect(insertValueEdit(text)).toEqual({ operationId: 'insert-node', options: { value } });
	});

	it.each(['', 'abc', '1.5', '99999999999'])('refuses %j', (text) => {
		expect(insertValueEdit(text)).toBeNull();
	});
});

describe('importPayload', () => {
	const options = { format: 'edgeList' as const, directed: false };

	it('refuses an empty box', () => {
		expect(importPayload('graph', '  \n', options)).toBeNull();
	});

	it('sends matrix and tree text as it is', () => {
		expect(importPayload('matrix', '1 2\n3 4', options)).toEqual({ text: '1 2\n3 4' });
		expect(importPayload('tree', '5 3 8', options)).toEqual({ text: '5 3 8' });
	});

	it('adds the graph format and direction', () => {
		expect(importPayload('graph', '0 1', options)).toEqual({ text: '0 1', format: 'edgeList' });
		expect(importPayload('graph', '0: 1', { format: 'adjacencyList', directed: true })).toEqual({
			text: '0: 1',
			format: 'adjacencyList',
			directed: true
		});
	});
});
