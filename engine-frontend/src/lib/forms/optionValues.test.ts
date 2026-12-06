import { describe, expect, it } from 'vitest';
import type { OperationDescriptor, OptionDescriptor, OptionKind } from '../operations/descriptors';
import { buildOptions, initialValues, type RawValues } from './optionValues';

function option(
	name: string,
	kind: OptionKind,
	extra: Partial<OptionDescriptor> = {}
): OptionDescriptor {
	return { name, kind, label: name, required: false, default: null, choices: null, ...extra };
}

function operation(
	options: OptionDescriptor[],
	exampleOptions: Record<string, unknown> = {}
): OperationDescriptor {
	return {
		id: 'test',
		datasetType: 'graph',
		label: 'Test',
		category: 'Test',
		description: '',
		effect: 'readOnly',
		options,
		returns: null,
		steps: [],
		exampleOptions
	};
}

describe('initialValues', () => {
	it('prefers the example, then the default, then empty', () => {
		const op = operation(
			[
				option('start', 'node', { required: true }),
				option('weight', 'number', { default: 1 }),
				option('seed', 'seed'),
				option('directed', 'bool', { default: false })
			],
			{ start: 3, directed: true }
		);

		expect(initialValues(op)).toEqual({ start: '3', weight: '1', seed: '', directed: true });
	});

	it('turns lists and items into editable text and rows', () => {
		const op = operation([option('nodes', 'nodeList'), option('items', 'itemList')], {
			nodes: [1, 2, 3],
			items: [{ id: 1, width: 2, height: 3 }]
		});

		expect(initialValues(op)).toEqual({
			nodes: '1, 2, 3',
			items: [{ id: '1', width: '2', height: '3' }]
		});
	});
});

describe('buildOptions', () => {
	const build = (options: OptionDescriptor[], values: RawValues) =>
		buildOptions(operation(options), values);

	it('parses integers, numbers and booleans', () => {
		const result = build(
			[option('count', 'int'), option('weight', 'number'), option('directed', 'bool')],
			{ count: ' 5 ', weight: '2.5', directed: true }
		);

		expect(result).toEqual({ ok: true, options: { count: 5, weight: 2.5, directed: true } });
	});

	it('omits empty optional options so the engine default applies', () => {
		expect(build([option('weight', 'number', { default: 1 })], { weight: '' })).toEqual({
			ok: true,
			options: {}
		});
	});

	it('reports a missing required option', () => {
		expect(build([option('start', 'node', { required: true })], { start: '  ' })).toEqual({
			ok: false,
			errors: { start: 'required' }
		});
	});

	it('rejects fractions, text and out-of-range numbers for integer kinds', () => {
		for (const bad of ['2.5', 'abc', '1e3', '99999999999']) {
			expect(build([option('n', 'int')], { n: bad }).ok).toBe(false);
		}
	});

	it('does not accept negative node, row or column numbers', () => {
		for (const kind of ['node', 'row', 'column'] as const) {
			expect(build([option('n', kind)], { n: '-1' }).ok).toBe(false);
			expect(build([option('n', kind)], { n: '0' })).toEqual({ ok: true, options: { n: 0 } });
		}
	});

	it('accepts negative values for plain integers and seeds', () => {
		expect(build([option('n', 'int'), option('s', 'seed')], { n: '-4', s: '-1' })).toEqual({
			ok: true,
			options: { n: -4, s: -1 }
		});
	});

	it('rejects non-finite numbers', () => {
		for (const bad of ['Infinity', 'NaN', 'x'])
			expect(build([option('w', 'number')], { w: bad }).ok).toBe(false);
	});

	it('checks a choice against its choices', () => {
		const choice = option('format', 'choice', { choices: ['edgeList', 'matrix'] });
		expect(build([choice], { format: 'matrix' })).toEqual({
			ok: true,
			options: { format: 'matrix' }
		});
		expect(build([choice], { format: 'json' }).ok).toBe(false);
	});

	it('parses a node list separated by commas or spaces', () => {
		expect(build([option('nodes', 'nodeList')], { nodes: '1, 2  3,4' })).toEqual({
			ok: true,
			options: { nodes: [1, 2, 3, 4] }
		});
		expect(build([option('nodes', 'nodeList')], { nodes: '1, x' }).ok).toBe(false);
	});

	it('parses item rows and names the bad one', () => {
		const items = option('items', 'itemList', { required: true });
		expect(build([items], { items: [{ id: '1', width: '2', height: '3' }] })).toEqual({
			ok: true,
			options: { items: [{ id: 1, width: 2, height: 3 }] }
		});

		const bad = build([items], {
			items: [
				{ id: '1', width: '2', height: '3' },
				{ id: '2', width: '0', height: '3' }
			]
		});
		expect(bad).toEqual({ ok: false, errors: { items: expect.stringContaining('item 2: width') } });
		expect(build([items], { items: [] }).ok).toBe(false);
	});

	it('collects every error, not just the first', () => {
		const result = build(
			[option('a', 'int', { required: true }), option('b', 'int', { required: true })],
			{
				a: '',
				b: 'x'
			}
		);
		expect(result.ok).toBe(false);
		if (!result.ok) expect(Object.keys(result.errors)).toEqual(['a', 'b']);
	});

	it('round-trips the example options of an operation', () => {
		const op = operation(
			[
				option('from', 'node', { required: true }),
				option('weight', 'number'),
				option('directed', 'bool')
			],
			{ from: 2, weight: 3.5, directed: false }
		);
		expect(buildOptions(op, initialValues(op))).toEqual({
			ok: true,
			options: { from: 2, weight: 3.5, directed: false }
		});
	});
});
