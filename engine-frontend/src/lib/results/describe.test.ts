import { describe, expect, it } from 'vitest';
import { describeResult, MAX_COLUMNS, MAX_JSON_CHARS, MAX_ROWS } from './describe';

describe('describeResult', () => {
	it('shows nothing for no value', () => {
		expect(describeResult(null, null)).toEqual({ kind: 'none' });
		expect(describeResult(undefined, null)).toEqual({ kind: 'none' });
	});

	it('shows a scalar as text, trimming float noise', () => {
		expect(describeResult(12, null)).toEqual({ kind: 'scalar', text: '12' });
		expect(describeResult(true, null)).toEqual({ kind: 'scalar', text: 'true' });
		expect(describeResult(0.1 + 0.2, null)).toEqual({ kind: 'scalar', text: '0.3' });
		expect(describeResult('ok', null)).toEqual({ kind: 'scalar', text: 'ok' });
	});

	it('shows a list of scalars and counts the rest', () => {
		expect(describeResult([3, 1, 2], null)).toEqual({
			kind: 'list',
			items: ['3', '1', '2'],
			total: 3
		});
		const long = describeResult(
			Array.from({ length: MAX_ROWS + 5 }, (_, i) => i),
			null
		);
		expect(long.kind === 'list' && long.items.length).toBe(MAX_ROWS);
		expect(long.kind === 'list' && long.total).toBe(MAX_ROWS + 5);
	});

	it('shows an object of scalars as fields', () => {
		expect(describeResult({ cost: 7, reachable: true }, null)).toEqual({
			kind: 'fields',
			entries: [
				['cost', '7'],
				['reachable', 'true']
			]
		});
	});

	it('shows a list of objects as a table, in the shape order when known', () => {
		const shape = {
			type: 'list' as const,
			nullable: false,
			item: {
				type: 'object' as const,
				nullable: false,
				fields: [
					{ name: 'to', type: 'int' as const, nullable: false },
					{ name: 'from', type: 'int' as const, nullable: false }
				]
			}
		};
		expect(
			describeResult(
				[
					{ from: 0, to: 2 },
					{ to: 3, from: 2 }
				],
				shape
			)
		).toEqual({
			kind: 'table',
			columns: ['to', 'from'],
			rows: [
				['2', '0'],
				['3', '2']
			],
			total: 2
		});
	});

	it('shows a list of lists as numbered columns', () => {
		expect(describeResult([[0, 1, 2], [3]], null)).toEqual({
			kind: 'table',
			columns: ['1', '2', '3'],
			rows: [['0', '1', '2'], ['3']],
			total: 2
		});
	});

	it('falls back to JSON for anything else', () => {
		const nested = { a: { b: 1 } };
		expect(describeResult(nested, null)).toEqual({
			kind: 'json',
			text: JSON.stringify(nested, null, 2),
			truncated: false
		});
		const wide = [
			Object.fromEntries(Array.from({ length: MAX_COLUMNS + 1 }, (_, i) => [`c${i}`, i]))
		];
		expect(describeResult(wide, null).kind).toBe('json');
		expect(describeResult([], null)).toMatchObject({ kind: 'list', total: 0 });
	});

	it('cuts very long JSON', () => {
		const huge = { a: { text: 'x'.repeat(MAX_JSON_CHARS * 2) } };
		const display = describeResult(huge, null);
		expect(display.kind === 'json' && display.truncated).toBe(true);
		expect(display.kind === 'json' && display.text.length).toBe(MAX_JSON_CHARS);
	});
});
