export interface Link {
	from: number;
	to: number;
	/** true when only from -> to is stored, so an arrow is drawn */
	oneWay: boolean;
	weight: number;
}

export function pairKey(a: number, b: number): string {
	return a < b ? `${a}-${b}` : `${b}-${a}`;
}

/**
 * Collapses stored directed edges into drawable links: both directions of one connection become one line,
 * a single stored direction stays an arrow, self-loops are left out (drawn separately).
 */
export function buildLinks(edges: readonly (readonly number[])[]): Link[] {
	const byPair = new Map<string, Link>();
	for (const [from, to, weight = 1] of edges) {
		if (from === to) continue;
		const key = pairKey(from, to);
		const existing = byPair.get(key);
		if (existing) existing.oneWay = false;
		else byPair.set(key, { from, to, oneWay: true, weight });
	}
	return [...byPair.values()];
}

/** The pairs a step wants lit: its explicit edges plus every consecutive pair along its path. */
export function litEdgeKeys(
	edges: readonly (readonly [number, number])[],
	path: readonly number[]
): Set<string> {
	const keys = new Set<string>();
	for (const [a, b] of edges) keys.add(pairKey(a, b));
	for (let i = 0; i + 1 < path.length; i++) keys.add(pairKey(path[i], path[i + 1]));
	return keys;
}

/**
 * Pairs a step lights up that are not drawn as links, such as an edge that is being added or carved. They are drawn
 * as ghost lines so the step is still visible. Only pairs between existing nodes count.
 */
export function missingPairs(
	links: readonly Link[],
	keys: ReadonlySet<string>,
	nodeCount: number
): [number, number][] {
	const drawn = new Set(links.map((link) => pairKey(link.from, link.to)));
	const missing: [number, number][] = [];
	for (const key of keys) {
		if (drawn.has(key)) continue;
		const match = /^(\d+)-(\d+)$/.exec(key);
		if (!match) continue;
		const a = Number(match[1]);
		const b = Number(match[2]);
		if (a < nodeCount && b < nodeCount && a !== b) missing.push([a, b]);
	}
	return missing;
}
