import type { DatasetType } from './descriptors';

/**
 * Sample datasets for creating a session without typing JSON. They match what the operation examples assume:
 * a 6x8 matrix, an 8-node weighted undirected graph and the tree 50, 30, 70, 20, 40, 60, 80.
 * (Editing the dataset properly comes later; see docs/ROADMAP.md, phase 8.)
 */
function undirected(edges: [number, number, number][]): [number, number, number][] {
	return edges.flatMap(([a, b, w]) => [
		[a, b, w],
		[b, a, w]
	]);
}

export const samplePayloads: Record<DatasetType, Record<string, unknown>> = {
	matrix: { rows: 6, columns: 8 },
	graph: {
		nodeCount: 8,
		edges: undirected([
			[0, 1, 4],
			[0, 2, 1],
			[1, 3, 2],
			[2, 3, 5],
			[3, 4, 3],
			[4, 5, 1],
			[5, 6, 2],
			[6, 7, 4],
			[4, 7, 6],
			[1, 5, 7]
		])
	},
	tree: { values: [50, 30, 70, 20, 40, 60, 80] }
};
