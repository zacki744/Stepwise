import { describe, expect, it } from 'vitest';
import type { OperationDescriptor, OptionDescriptor, OptionKind } from '../operations/descriptors';
import { applyPick, pickableOptions } from './pick';

function option(name: string, kind: OptionKind): OptionDescriptor {
	return { name, kind, label: name, required: true, default: null, choices: null };
}

function operation(...options: OptionDescriptor[]): OperationDescriptor {
	return {
		id: 'x',
		datasetType: 'graph',
		label: 'x',
		category: 'x',
		description: '',
		effect: 'readOnly',
		options,
		returns: null,
		steps: [],
		exampleOptions: {}
	};
}

describe('pickableOptions', () => {
	it('lists only node, row and column options, in form order', () => {
		const op = operation(
			option('a', 'int'),
			option('start', 'node'),
			option('row', 'row'),
			option('w', 'number')
		);
		expect(pickableOptions(op).map((o) => o.name)).toEqual(['start', 'row']);
	});
});

describe('applyPick', () => {
	const twoNodes = operation(option('start', 'node'), option('target', 'node'));

	it('fills the active node and moves on to the next one', () => {
		const first = applyPick(twoNodes, { start: '', target: '' }, 'start', { node: 4 });
		expect(first).toEqual({ values: { start: '4', target: '' }, active: 'target' });

		const second = applyPick(twoNodes, first.values, first.active, { node: 7 });
		expect(second.values).toEqual({ start: '4', target: '7' });
	});

	it('stays on the last option so it can be changed again', () => {
		const result = applyPick(twoNodes, { start: '1', target: '2' }, 'target', { node: 9 });
		expect(result).toEqual({ values: { start: '1', target: '9' }, active: 'target' });
	});

	it('starts with the first matching option when none is active', () => {
		expect(applyPick(twoNodes, { start: '', target: '' }, null, { node: 3 }).values).toEqual({
			start: '3',
			target: ''
		});
	});

	it('fills a row and then the column from one cell click', () => {
		const op = operation(option('row', 'row'), option('column', 'column'), option('value', 'int'));
		const result = applyPick(op, { row: '', column: '', value: '' }, 'row', { row: 2, column: 5 });
		expect(result.values).toEqual({ row: '2', column: '5', value: '' });
	});

	it('fills a column, then the row after it', () => {
		const op = operation(option('column', 'column'), option('row', 'row'));
		expect(applyPick(op, { column: '', row: '' }, 'column', { row: 1, column: 3 }).values).toEqual({
			column: '3',
			row: '1'
		});
	});

	it('does not fill a second option of the same kind from a cell click', () => {
		const op = operation(option('fromRow', 'row'), option('toRow', 'row'));
		const result = applyPick(op, { fromRow: '', toRow: '' }, 'fromRow', { row: 1, column: 1 });
		expect(result.values).toEqual({ fromRow: '1', toRow: '' });
		expect(result.active).toBe('toRow');
	});

	it('ignores a click that has nothing for the active option', () => {
		const op = operation(option('start', 'node'));
		const values = { start: '' };
		expect(applyPick(op, values, 'start', { row: 1, column: 2 })).toEqual({
			values,
			active: 'start'
		});
	});

	it('does nothing for an operation with nothing to pick', () => {
		const op = operation(option('count', 'int'));
		const values = { count: '' };
		expect(applyPick(op, values, null, { node: 1 })).toEqual({ values, active: null });
	});
});
