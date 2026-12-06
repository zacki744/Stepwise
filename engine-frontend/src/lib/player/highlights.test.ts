import { describe, expect, it } from 'vitest';
import type { VisualHint } from '../operations/descriptors';
import { noHighlights } from '../render/snapshots';
import { highlightsFor, mergeHighlights } from './highlights';

const hint = (kind: VisualHint['kind'], bind: Record<string, string>): VisualHint => ({
	kind,
	bind
});

describe('highlightsFor', () => {
	it('lights one node from the bound field', () => {
		expect(
			highlightsFor({ node: 4, distance: 9 }, hint('highlightNode', { node: 'node' })).nodes
		).toEqual([4]);
	});

	it('follows the binding to a differently named field', () => {
		expect(
			highlightsFor({ firstNode: 2 }, hint('highlightNode', { node: 'firstNode' })).nodes
		).toEqual([2]);
	});

	it('lights a list of nodes and a path', () => {
		expect(
			highlightsFor({ nodes: [1, 2, 3] }, hint('highlightNodes', { nodes: 'nodes' })).nodes
		).toEqual([1, 2, 3]);
		expect(highlightsFor({ route: [5, 6] }, hint('highlightPath', { path: 'route' })).path).toEqual(
			[5, 6]
		);
	});

	it('lights an edge, a cell, a range and a tree slot', () => {
		expect(
			highlightsFor({ from: 1, to: 2 }, hint('highlightEdge', { from: 'from', to: 'to' })).edges
		).toEqual([[1, 2]]);
		expect(
			highlightsFor({ row: 3, column: 4 }, hint('highlightCell', { row: 'row', column: 'column' }))
				.cells
		).toEqual([[3, 4]]);
		expect(
			highlightsFor(
				{ row: 1, column: 2, height: 3, width: 4 },
				hint('highlightRange', { row: 'row', column: 'column', height: 'height', width: 'width' })
			).ranges
		).toEqual([{ row: 1, column: 2, height: 3, width: 4 }]);
		expect(highlightsFor({ slot: 6 }, hint('highlightSlot', { slot: 'slot' })).slots).toEqual([6]);
	});

	it('draws nothing for no visual, an unknown kind, a missing payload or bad values', () => {
		expect(highlightsFor({ node: 1 }, undefined)).toEqual(noHighlights);
		expect(highlightsFor({ node: 1 }, hint('none', {}))).toEqual(noHighlights);
		expect(highlightsFor({ node: 1 }, { kind: 'sparkle' as never, bind: {} })).toEqual(
			noHighlights
		);
		expect(highlightsFor(null, hint('highlightNode', { node: 'node' }))).toEqual(noHighlights);
		expect(highlightsFor({ node: 'x' }, hint('highlightNode', { node: 'node' }))).toEqual(
			noHighlights
		);
		expect(highlightsFor({ node: 1.5 }, hint('highlightNode', { node: 'node' }))).toEqual(
			noHighlights
		);
		expect(highlightsFor({ from: 1 }, hint('highlightEdge', { from: 'from', to: 'to' }))).toEqual(
			noHighlights
		);
		expect(highlightsFor({ nodes: 7 }, hint('highlightNodes', { nodes: 'nodes' })).nodes).toEqual(
			[]
		);
	});

	it('skips non-integer entries in a list', () => {
		expect(
			highlightsFor({ nodes: [1, 'a', null, 2.5, 3] }, hint('highlightNodes', { nodes: 'nodes' }))
				.nodes
		).toEqual([1, 3]);
	});
});

describe('mergeHighlights', () => {
	it('adds without repeating, treating an edge the same either way round', () => {
		const a = {
			...noHighlights,
			nodes: [1, 2],
			edges: [[1, 2]] as [number, number][],
			cells: [[0, 0]] as [number, number][]
		};
		const b = {
			...noHighlights,
			nodes: [2, 3],
			edges: [[2, 1]] as [number, number][],
			cells: [[0, 1]] as [number, number][]
		};
		const merged = mergeHighlights(a, b);

		expect(merged.nodes).toEqual([1, 2, 3]);
		expect(merged.edges).toEqual([[1, 2]]);
		expect(merged.cells).toEqual([
			[0, 0],
			[0, 1]
		]);
	});

	it('does not change its inputs', () => {
		const a = { ...noHighlights, nodes: [1] };
		mergeHighlights(a, { ...noHighlights, nodes: [2] });
		expect(a.nodes).toEqual([1]);
	});
});
