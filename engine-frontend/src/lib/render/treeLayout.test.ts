import { describe, expect, it } from 'vitest';
import { layoutTree } from './treeLayout';
import type { TreeSnapshot } from './snapshots';

// 50 / (30 / (20, 40)) / (70 / (60, 80)), inserted in that order, so slots are 0..6
const full: TreeSnapshot = {
	root: 0,
	slotCount: 7,
	nodes: [
		[0, 50, 1, 2],
		[1, 30, 3, 4],
		[2, 70, 5, 6],
		[3, 20, -1, -1],
		[4, 40, -1, -1],
		[5, 60, -1, -1],
		[6, 80, -1, -1]
	]
};

describe('layoutTree', () => {
	it('gives an empty tree no nodes', () => {
		expect(layoutTree({ root: -1, slotCount: 0, nodes: [] })).toEqual({
			nodes: [],
			columns: 0,
			levels: 0
		});
	});

	it('orders columns by value in a search tree and rows by depth', () => {
		const layout = layoutTree(full);
		const byValue = new Map(layout.nodes.map((n) => [n.value, n]));

		expect([...layout.nodes].sort((a, b) => a.column - b.column).map((n) => n.value)).toEqual([
			20, 30, 40, 50, 60, 70, 80
		]);
		expect(byValue.get(50)!.depth).toBe(0);
		expect(byValue.get(30)!.depth).toBe(1);
		expect(byValue.get(80)!.depth).toBe(2);
		expect(layout.levels).toBe(3);
		expect(layout.columns).toBe(7);
	});

	it('keeps child slots on nodes that have children and null elsewhere', () => {
		const byValue = new Map(layoutTree(full).nodes.map((n) => [n.value, n]));
		expect([byValue.get(50)!.left, byValue.get(50)!.right]).toEqual([1, 2]);
		expect([byValue.get(20)!.left, byValue.get(20)!.right]).toEqual([null, null]);
	});

	it('copes with a long one-sided chain without recursion limits', () => {
		const n = 20_000;
		const nodes: TreeSnapshot['nodes'] = Array.from({ length: n }, (_, i) => [
			i,
			i,
			-1,
			i + 1 < n ? i + 1 : -1
		]);
		const layout = layoutTree({ root: 0, slotCount: n, nodes });
		expect(layout.nodes).toHaveLength(n);
		expect(layout.levels).toBe(n);
	});

	it('does not loop forever on a corrupt snapshot with a cycle', () => {
		const layout = layoutTree({
			root: 0,
			slotCount: 2,
			nodes: [
				[0, 1, 1, -1],
				[1, 2, 0, -1]
			]
		});
		expect(layout.nodes.length).toBeLessThanOrEqual(2);
	});
});
