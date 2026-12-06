import { describe, expect, it } from 'vitest';
import { buildLinks, litEdgeKeys, missingPairs, pairKey } from './graphLinks';

describe('buildLinks', () => {
	it('merges both stored directions into one line', () => {
		expect(
			buildLinks([
				[0, 1, 4],
				[1, 0, 4]
			])
		).toEqual([{ from: 0, to: 1, oneWay: false, weight: 4 }]);
	});

	it('keeps a single direction as an arrow', () => {
		expect(buildLinks([[2, 1, 3]])).toEqual([{ from: 2, to: 1, oneWay: true, weight: 3 }]);
	});

	it('leaves out self-loops and defaults the weight to 1', () => {
		expect(
			buildLinks([
				[0, 0, 5],
				[0, 1]
			])
		).toEqual([{ from: 0, to: 1, oneWay: true, weight: 1 }]);
	});

	it('collapses parallel edges', () => {
		expect(
			buildLinks([
				[0, 1, 1],
				[0, 1, 2]
			])
		).toHaveLength(1);
	});
});

describe('litEdgeKeys', () => {
	it('treats a pair the same in either direction', () => {
		expect(pairKey(3, 1)).toBe(pairKey(1, 3));
	});

	it('includes explicit edges and consecutive path pairs', () => {
		const keys = litEdgeKeys([[5, 4]], [0, 1, 2]);
		expect(keys).toEqual(new Set([pairKey(4, 5), pairKey(0, 1), pairKey(1, 2)]));
	});

	it('is empty for no highlights', () => {
		expect(litEdgeKeys([], []).size).toBe(0);
		expect(litEdgeKeys([], [7]).size).toBe(0);
	});
});

describe('missingPairs', () => {
	const links = buildLinks([
		[0, 1, 1],
		[1, 0, 1]
	]);

	it('returns lit pairs that have no drawn link', () => {
		expect(missingPairs(links, new Set([pairKey(0, 1), pairKey(2, 3)]), 4)).toEqual([[2, 3]]);
	});

	it('ignores pairs outside the graph and self pairs', () => {
		expect(missingPairs(links, new Set(['0-9', '2-2', '-1-2', 'x-y']), 4)).toEqual([]);
	});
});
