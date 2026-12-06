import type { DatasetType } from '../operations/descriptors';
import type { Pick } from '../forms/pick';

/**
 * Editing by pointing at the picture. A tool turns a click into one of the engine's own edit operations, so an
 * edit is recorded in the history and undone like any other run. Nothing here talks to the engine.
 */
export type ToolId = 'paint' | 'connect' | 'disconnect' | 'removeNode' | 'removeValue';

export interface ToolInfo {
	id: ToolId;
	label: string;
	/** What to do next, shown while the tool is on. */
	hint: string;
}

export interface EditSettings {
	/** The number painted into a cell. */
	value: number;
	/** The weight of a new connection. */
	weight: number;
	/** A new or removed connection goes from the first node to the second only. */
	oneWay: boolean;
}

export const defaultSettings: EditSettings = { value: 1, weight: 1, oneWay: false };

export interface Edit {
	operationId: string;
	options: Record<string, unknown>;
}

const TOOLS: Record<ToolId, ToolInfo> = {
	paint: { id: 'paint', label: 'Paint cells', hint: 'Click a cell to write the value into it.' },
	connect: {
		id: 'connect',
		label: 'Connect',
		hint: 'Click one node, then another, to connect them.'
	},
	disconnect: {
		id: 'disconnect',
		label: 'Disconnect',
		hint: 'Click one node, then another, to remove the connection between them.'
	},
	removeNode: {
		id: 'removeNode',
		label: 'Remove node',
		hint: 'Click a node to delete it. Higher node numbers shift down by one.'
	},
	removeValue: {
		id: 'removeValue',
		label: 'Remove value',
		hint: 'Click a node to remove its value.'
	}
};

const BY_DATASET: Record<DatasetType, ToolId[]> = {
	matrix: ['paint'],
	graph: ['connect', 'disconnect', 'removeNode'],
	tree: ['removeValue']
};

export function toolsFor(datasetType: DatasetType): ToolInfo[] {
	return BY_DATASET[datasetType].map((id) => TOOLS[id]);
}

export function toolInfo(id: ToolId): ToolInfo {
	return TOOLS[id];
}

/** The operation ids a tool relies on; the tool is offered only when the engine lists all of them. */
export function operationsNeeded(id: ToolId): string[] {
	switch (id) {
		case 'paint':
			return ['set-cell'];
		case 'connect':
			return ['add-connection'];
		case 'disconnect':
			return ['remove-connection'];
		case 'removeNode':
			return ['remove-graph-node'];
		case 'removeValue':
			return ['remove-node'];
	}
}

/** The first node of a two-click tool, once it has been clicked. */
export type Pending = number | null;

export interface ClickResult {
	pending: Pending;
	edit: Edit | null;
}

/** What one click on the picture does with the given tool. */
export function applyClick(
	tool: ToolId,
	pending: Pending,
	settings: EditSettings,
	pick: Pick
): ClickResult {
	switch (tool) {
		case 'paint':
			if (pick.row === undefined || pick.column === undefined) return { pending, edit: null };
			return {
				pending: null,
				edit: {
					operationId: 'set-cell',
					options: { row: pick.row, column: pick.column, value: settings.value }
				}
			};

		case 'connect':
		case 'disconnect': {
			if (pick.node === undefined) return { pending, edit: null };
			if (pending === null) return { pending: pick.node, edit: null };
			if (pending === pick.node) return { pending: null, edit: null }; // clicking the same node again cancels
			const options: Record<string, unknown> =
				tool === 'connect'
					? { from: pending, to: pick.node, weight: settings.weight, directed: settings.oneWay }
					: { from: pending, to: pick.node, directed: settings.oneWay };
			return {
				pending: null,
				edit: { operationId: tool === 'connect' ? 'add-connection' : 'remove-connection', options }
			};
		}

		case 'removeNode':
			if (pick.node === undefined) return { pending, edit: null };
			return {
				pending: null,
				edit: { operationId: 'remove-graph-node', options: { nodeIndex: pick.node } }
			};

		case 'removeValue':
			if (pick.value === undefined) return { pending, edit: null };
			return {
				pending: null,
				edit: { operationId: 'remove-node', options: { value: pick.value } }
			};
	}
}

/** "Add node" button on a graph. */
export function addNodeEdit(): Edit {
	return { operationId: 'add-node', options: { count: 1 } };
}

/** "Insert" on a tree. null when the text is not a whole number. */
export function insertValueEdit(text: string): Edit | null {
	const trimmed = text.trim();
	if (!/^-?\d+$/.test(trimmed)) return null;
	const value = Number(trimmed);
	if (!Number.isSafeInteger(value) || Math.abs(value) > 2_147_483_647) return null;
	return { operationId: 'insert-node', options: { value } };
}

export interface ImportOptions {
	/** Graph only: one line per connection ("0 1 2.5"), or "node: neighbour ..." lines. */
	format: 'edgeList' | 'adjacencyList';
	/** Graph only. */
	directed: boolean;
}

/**
 * The createSession payload for pasted text. The engine does the parsing and names the line of any mistake;
 * this only refuses an empty box.
 */
export function importPayload(
	datasetType: DatasetType,
	text: string,
	options: ImportOptions
): Record<string, unknown> | null {
	if (text.trim() === '') return null;
	if (datasetType === 'graph')
		return { text, format: options.format, ...(options.directed ? { directed: true } : {}) };
	return { text };
}
