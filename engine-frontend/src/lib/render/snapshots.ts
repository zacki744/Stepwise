// The dataset shapes the engine sends in `state` messages and in operationComplete.finalState
// (Engine.Gateway/DatasetSnapshots.cs).

export interface MatrixSnapshot {
	rows: number;
	columns: number;
	/** Row-major, rows * columns values. */
	cells: number[];
}

export interface GraphSnapshot {
	nodeCount: number;
	/** Directed edges as stored: [from, to, weight]. An undirected connection appears twice. */
	edges: [number, number, number][];
}

export interface TreeSnapshot {
	/** Slot of the root, -1 for an empty tree. */
	root: number;
	slotCount: number;
	/** [slot, value, leftSlot, rightSlot]; -1 means no child. */
	nodes: [number, number, number, number][];
}

export type DatasetSnapshot =
	| { datasetType: 'matrix'; payload: MatrixSnapshot }
	| { datasetType: 'graph'; payload: GraphSnapshot }
	| { datasetType: 'tree'; payload: TreeSnapshot };

/** What a step wants drawn on top of the dataset, already resolved from the step's payload. */
export interface Highlights {
	nodes: number[];
	edges: [number, number][];
	/** Consecutive nodes joined by edges. */
	path: number[];
	cells: [number, number][];
	ranges: { row: number; column: number; height: number; width: number }[];
	slots: number[];
}

export const noHighlights: Highlights = {
	nodes: [],
	edges: [],
	path: [],
	cells: [],
	ranges: [],
	slots: []
};
