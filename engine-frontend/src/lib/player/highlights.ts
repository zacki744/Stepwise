import type { VisualHint } from '../operations/descriptors';
import { noHighlights, type Highlights } from '../render/snapshots';

function record(payload: unknown): Record<string, unknown> {
	return typeof payload === 'object' && payload !== null && !Array.isArray(payload)
		? (payload as Record<string, unknown>)
		: {};
}

function whole(value: unknown): number | undefined {
	return typeof value === 'number' && Number.isInteger(value) ? value : undefined;
}

function wholeList(value: unknown): number[] {
	return Array.isArray(value) ? value.filter((v): v is number => whole(v) !== undefined) : [];
}

/**
 * What one step wants drawn. The descriptor's `visual` names a highlight kind and says which payload field supplies
 * each role (node, from, to, row, ...). Missing or malformed fields draw nothing rather than failing.
 */
export function highlightsFor(payload: unknown, visual: VisualHint | undefined): Highlights {
	if (!visual || visual.kind === 'none') return noHighlights;
	const data = record(payload);
	const field = (role: string): unknown =>
		visual.bind[role] === undefined ? undefined : data[visual.bind[role]];

	switch (visual.kind) {
		case 'highlightNode': {
			const node = whole(field('node'));
			return node === undefined ? noHighlights : { ...noHighlights, nodes: [node] };
		}
		case 'highlightNodes':
			return { ...noHighlights, nodes: wholeList(field('nodes')) };
		case 'highlightPath':
			return { ...noHighlights, path: wholeList(field('path')) };
		case 'highlightEdge': {
			const from = whole(field('from'));
			const to = whole(field('to'));
			return from === undefined || to === undefined
				? noHighlights
				: { ...noHighlights, edges: [[from, to]] };
		}
		case 'highlightCell': {
			const row = whole(field('row'));
			const column = whole(field('column'));
			return row === undefined || column === undefined
				? noHighlights
				: { ...noHighlights, cells: [[row, column]] };
		}
		case 'highlightRange': {
			const row = whole(field('row'));
			const column = whole(field('column'));
			const height = whole(field('height'));
			const width = whole(field('width'));
			return row === undefined ||
				column === undefined ||
				height === undefined ||
				width === undefined
				? noHighlights
				: { ...noHighlights, ranges: [{ row, column, height, width }] };
		}
		case 'highlightSlot': {
			const slot = whole(field('slot'));
			return slot === undefined ? noHighlights : { ...noHighlights, slots: [slot] };
		}
		default:
			return noHighlights;
	}
}

/** Adds `extra` to `base`, leaving out anything already there so a long trail stays small. */
export function mergeHighlights(base: Highlights, extra: Highlights): Highlights {
	const unique = <T>(items: T[], key: (item: T) => string): T[] => {
		const seen = new Set<string>();
		return items.filter((item) => {
			const k = key(item);
			if (seen.has(k)) return false;
			seen.add(k);
			return true;
		});
	};
	return {
		nodes: unique([...base.nodes, ...extra.nodes], String),
		edges: unique(
			[...base.edges, ...extra.edges],
			([a, b]) => `${Math.min(a, b)}-${Math.max(a, b)}`
		),
		path: unique([...base.path, ...extra.path], String),
		cells: unique([...base.cells, ...extra.cells], ([r, c]) => `${r},${c}`),
		ranges: unique(
			[...base.ranges, ...extra.ranges],
			(r) => `${r.row},${r.column},${r.height},${r.width}`
		),
		slots: unique([...base.slots, ...extra.slots], String)
	};
}
