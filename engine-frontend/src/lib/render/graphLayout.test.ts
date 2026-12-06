import { describe, expect, it } from 'vitest';
import { detectGrid, layoutGraph } from './graphLayout';

const both = (pairs: [number, number][]) =>
	pairs.flatMap(([a, b]) => [[a, b, 1] as const, [b, a, 1] as const]);

function gridEdges(width: number, height: number) {
	const pairs: [number, number][] = [];
	for (let r = 0; r < height; r++)
		for (let c = 0; c < width; c++) {
			const i = r * width + c;
			if (c + 1 < width) pairs.push([i, i + 1]);
			if (r + 1 < height) pairs.push([i, i + width]);
		}
	return both(pairs);
}

describe('detectGrid', () => {
	it('recognises a full grid and a maze (a subset of the grid)', () => {
		expect(detectGrid(12, gridEdges(4, 3))).toEqual({ width: 4, height: 3 });
		expect(detectGrid(12, gridEdges(4, 3).slice(0, 10))).toEqual({ width: 4, height: 3 });
	});

	it('does not mistake a chain or a ring for a grid', () => {
		expect(
			detectGrid(
				5,
				both([
					[0, 1],
					[1, 2],
					[2, 3],
					[3, 4]
				])
			)
		).toBeNull();
		expect(
			detectGrid(
				6,
				both([
					[0, 1],
					[1, 2],
					[2, 3],
					[3, 4],
					[4, 5],
					[5, 0]
				])
			)
		).toBeNull();
	});

	it('rejects a step of 1 that wraps to the next row', () => {
		expect(
			detectGrid(
				8,
				both([
					[3, 4],
					[0, 4]
				])
			)
		).toBeNull();
	});

	it('needs at least four nodes and some edges', () => {
		expect(detectGrid(3, gridEdges(3, 1))).toBeNull();
		expect(detectGrid(9, [])).toBeNull();
	});
});

describe('layoutGraph', () => {
	const inside = (points: { x: number; y: number }[], w: number, h: number) =>
		points.every(
			(p) =>
				Number.isFinite(p.x) && Number.isFinite(p.y) && p.x >= 0 && p.x <= w && p.y >= 0 && p.y <= h
		);

	it('handles empty and single-node graphs', () => {
		expect(layoutGraph(0, [], 400, 300)).toEqual([]);
		expect(layoutGraph(1, [], 400, 300)).toEqual([{ x: 200, y: 150 }]);
	});

	it('keeps every node inside the area, for small, large and edgeless graphs', () => {
		expect(
			inside(
				layoutGraph(
					8,
					both([
						[0, 1],
						[1, 2],
						[2, 3],
						[3, 0],
						[4, 5]
					]),
					500,
					400
				),
				500,
				400
			)
		).toBe(true);
		expect(inside(layoutGraph(30, [], 500, 400), 500, 400)).toBe(true);
		expect(inside(layoutGraph(700, [], 500, 400), 500, 400)).toBe(true);
	});

	it('is deterministic', () => {
		const edges = both([
			[0, 1],
			[1, 2],
			[2, 3],
			[0, 3],
			[1, 3]
		]);
		expect(layoutGraph(6, edges, 500, 400)).toEqual(layoutGraph(6, edges, 500, 400));
	});

	it('gives each node of a connected graph its own position', () => {
		const points = layoutGraph(
			6,
			both([
				[0, 1],
				[1, 2],
				[2, 3],
				[3, 4],
				[4, 5]
			]),
			500,
			400
		);
		const keys = new Set(points.map((p) => `${p.x.toFixed(2)},${p.y.toFixed(2)}`));
		expect(keys.size).toBe(6);
	});

	it('lays a grid out on a grid', () => {
		const points = layoutGraph(12, gridEdges(4, 3), 400, 300);
		expect(points[1].x).toBeGreaterThan(points[0].x);
		expect(points[0].y).toBeCloseTo(points[1].y);
		expect(points[4].y).toBeGreaterThan(points[0].y);
		expect(points[4].x).toBeCloseTo(points[0].x);
	});

	it('survives self-loops and nodes at the same place', () => {
		expect(
			inside(
				layoutGraph(
					3,
					[
						[0, 0, 1],
						[1, 2, 1]
					],
					300,
					300
				),
				300,
				300
			)
		).toBe(true);
	});
});
