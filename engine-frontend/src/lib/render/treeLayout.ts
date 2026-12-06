import type { TreeSnapshot } from './snapshots';

export interface TreeNodeLayout {
	slot: number;
	value: number;
	/** 0 at the root. */
	depth: number;
	/** Left to right position: the node's place in sorted (in-order) sequence. */
	column: number;
	left: number | null;
	right: number | null;
}

export interface TreeLayout {
	nodes: TreeNodeLayout[];
	columns: number;
	levels: number;
}

/** In-order positions for a drawing: each node's column is its rank among all nodes, its row is its depth. */
export function layoutTree(tree: TreeSnapshot): TreeLayout {
	const bySlot = new Map<number, [number, number, number, number]>();
	for (const node of tree.nodes) bySlot.set(node[0], node);
	if (tree.root < 0 || !bySlot.has(tree.root)) return { nodes: [], columns: 0, levels: 0 };

	const out: TreeNodeLayout[] = [];
	const visited = new Set<number>();
	const stack: { slot: number; depth: number }[] = [];
	let current: { slot: number; depth: number } | null = { slot: tree.root, depth: 0 };
	let column = 0;
	let levels = 0;

	while ((current !== null || stack.length > 0) && out.length < tree.nodes.length) {
		while (current !== null && bySlot.has(current.slot) && !visited.has(current.slot)) {
			visited.add(current.slot);
			stack.push(current);
			const left: number = bySlot.get(current.slot)![2];
			current = left >= 0 ? { slot: left, depth: current.depth + 1 } : null;
		}
		const next = stack.pop();
		if (!next) break;
		const [slot, value, left, right] = bySlot.get(next.slot)!;
		out.push({
			slot,
			value,
			depth: next.depth,
			column: column++,
			left: left >= 0 && bySlot.has(left) ? left : null,
			right: right >= 0 && bySlot.has(right) ? right : null
		});
		levels = Math.max(levels, next.depth + 1);
		current = right >= 0 ? { slot: right, depth: next.depth + 1 } : null;
	}
	return { nodes: out, columns: column, levels };
}
