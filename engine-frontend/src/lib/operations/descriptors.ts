// Mirrors GET /operations (Engine.Gateway Program.cs, OperationDescriptors.cs, OperationOutput.cs).
// The descriptor is the only thing the UI knows about operations: how to ask for input, what comes back, and
// which highlights each step of the trace should draw. Nothing in the frontend is written per operation.

export type DatasetType = 'matrix' | 'graph' | 'tree';

export type OptionKind =
	| 'int' // plain integer
	| 'number' // any number
	| 'bool'
	| 'choice' // one of `choices`
	| 'row' // a grid row index
	| 'column' // a grid column index
	| 'node' // a graph node index
	| 'nodeList' // array of node indices
	| 'seed' // random seed
	| 'itemList'; // array of {id, width, height}

export interface OptionDescriptor {
	name: string;
	kind: OptionKind;
	label: string;
	required: boolean;
	/** Value the server uses when the option is left out. null = "not set". */
	default: unknown | null;
	/** Only for kind 'choice'. */
	choices: string[] | null;
}

/** What an operation does to the session: decides whether the canvas redraws and whether a value is shown. */
export type Effect =
	| 'readOnly'
	| 'replacesState'
	| 'producesNewDataset'
	| 'producesValue'
	| 'replacesStateAndProducesValue';

export type ShapeType = 'int' | 'number' | 'bool' | 'text' | 'list' | 'map' | 'object' | 'any';

/** The JSON shape of a value, derived from the real C# type on the server. */
export interface Shape {
	name?: string;
	type: ShapeType;
	nullable: boolean;
	/** For 'object': its fields, camelCase as on the wire. */
	fields?: Shape[];
	/** For 'list' and 'map': the element. */
	item?: Shape;
}

export interface ReturnsDescriptor {
	description: string;
	value: Shape;
}

export type VisualKind =
	| 'none'
	| 'highlightNode'
	| 'highlightNodes'
	| 'highlightPath'
	| 'highlightEdge'
	| 'highlightCell'
	| 'highlightRange'
	| 'highlightSlot';

/** `bind` maps a role the renderer understands (node, from, to, row, ...) to a field of the step's payload. */
export interface VisualHint {
	kind: VisualKind;
	bind: Record<string, string>;
}

export interface StepDescriptor {
	type: string;
	description: string;
	visual: VisualHint;
	payload: Shape[];
}

export interface OperationDescriptor {
	id: string;
	datasetType: DatasetType;
	label: string;
	category: string;
	description: string;
	effect: Effect | null;
	options: OptionDescriptor[];
	returns: ReturnsDescriptor | null;
	steps: StepDescriptor[];
	/** A complete valid options object, including every optional key. */
	exampleOptions: Record<string, unknown>;
}

export async function fetchOperations(httpBase: string): Promise<OperationDescriptor[]> {
	const response = await fetch(`${httpBase}/operations`);
	if (!response.ok) throw new Error(`GET /operations failed: ${response.status}`);
	return (await response.json()) as OperationDescriptor[];
}

export function groupByDataset(
	operations: OperationDescriptor[]
): Record<DatasetType, OperationDescriptor[]> {
	const groups: Record<DatasetType, OperationDescriptor[]> = { matrix: [], graph: [], tree: [] };
	for (const operation of operations) groups[operation.datasetType]?.push(operation);
	return groups;
}

export function groupByCategory(
	operations: OperationDescriptor[]
): Map<string, OperationDescriptor[]> {
	const groups = new Map<string, OperationDescriptor[]>();
	for (const operation of operations) {
		const list = groups.get(operation.category) ?? [];
		list.push(operation);
		groups.set(operation.category, list);
	}
	return groups;
}
