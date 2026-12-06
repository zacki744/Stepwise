export interface Point {
	x: number;
	y: number;
}

export type Edge = readonly [number, number, number?];

/** A graph drawn as a w x h grid: node i sits at column i % w, row floor(i / w). */
export function detectGrid(
	nodeCount: number,
	edges: readonly Edge[]
): { width: number; height: number } | null {
	if (nodeCount < 4 || edges.length === 0) return null;
	const steps = new Set<number>();
	for (const [from, to] of edges) steps.add(Math.abs(to - from));
	steps.delete(0);

	const bigSteps = [...steps].filter((step) => step > 1);
	if (bigSteps.length !== 1) return null;
	const width = bigSteps[0];
	if (width < 2 || nodeCount % width !== 0) return null;
	for (const step of steps) if (step !== 1 && step !== width) return null;

	// a step of 1 must not wrap from the end of one row to the start of the next
	for (const [from, to] of edges) {
		if (Math.abs(to - from) === 1 && Math.floor(from / width) !== Math.floor(to / width))
			return null;
	}
	return { width, height: nodeCount / width };
}

function fit(points: Point[], width: number, height: number, padding: number): Point[] {
	let minX = Infinity,
		maxX = -Infinity,
		minY = Infinity,
		maxY = -Infinity;
	for (const p of points) {
		minX = Math.min(minX, p.x);
		maxX = Math.max(maxX, p.x);
		minY = Math.min(minY, p.y);
		maxY = Math.max(maxY, p.y);
	}
	const spanX = maxX - minX || 1;
	const spanY = maxY - minY || 1;
	const scale = Math.min((width - 2 * padding) / spanX, (height - 2 * padding) / spanY);
	const offsetX = (width - spanX * scale) / 2;
	const offsetY = (height - spanY * scale) / 2;
	return points.map((p) => ({
		x: offsetX + (p.x - minX) * scale,
		y: offsetY + (p.y - minY) * scale
	}));
}

function circle(count: number): Point[] {
	return Array.from({ length: count }, (_, i) => {
		const angle = (2 * Math.PI * i) / count - Math.PI / 2;
		return { x: Math.cos(angle), y: Math.sin(angle) };
	});
}

/** Fruchterman-Reingold, started from a circle so the result is the same every time. */
function force(nodeCount: number, edges: readonly Edge[], iterations: number): Point[] {
	const start = circle(nodeCount);
	const x = Float64Array.from(start, (p) => p.x * 100);
	const y = Float64Array.from(start, (p) => p.y * 100);
	const pairs = new Set<number>();
	for (const [from, to] of edges) {
		if (from === to) continue;
		pairs.add(Math.min(from, to) * nodeCount + Math.max(from, to));
	}
	const links = [...pairs].map((key) => [Math.floor(key / nodeCount), key % nodeCount] as const);
	const k = 60;
	const dx = new Float64Array(nodeCount);
	const dy = new Float64Array(nodeCount);

	for (let step = 0; step < iterations; step++) {
		const temperature = 40 * (1 - step / iterations) + 1;
		dx.fill(0);
		dy.fill(0);
		for (let i = 0; i < nodeCount; i++) {
			for (let j = i + 1; j < nodeCount; j++) {
				let ex = x[i] - x[j];
				let ey = y[i] - y[j];
				let distance = Math.hypot(ex, ey);
				if (distance < 0.01) {
					ex = (i - j) * 0.01;
					ey = 0.01;
					distance = Math.hypot(ex, ey);
				}
				const push = (k * k) / distance / distance;
				dx[i] += ex * push;
				dy[i] += ey * push;
				dx[j] -= ex * push;
				dy[j] -= ey * push;
			}
		}
		for (const [a, b] of links) {
			const ex = x[a] - x[b];
			const ey = y[a] - y[b];
			const distance = Math.hypot(ex, ey) || 0.01;
			const pull = distance / k;
			dx[a] -= ex * pull;
			dy[a] -= ey * pull;
			dx[b] += ex * pull;
			dy[b] += ey * pull;
		}
		for (let i = 0; i < nodeCount; i++) {
			const length = Math.hypot(dx[i], dy[i]) || 1;
			const move = Math.min(length, temperature);
			x[i] += (dx[i] / length) * move;
			y[i] += (dy[i] / length) * move;
		}
	}
	return Array.from(x, (value, i) => ({ x: value, y: y[i] }));
}

/** Largest graph that is laid out by force; bigger ones go on a circle. */
export const MAX_FORCE_NODES = 400;

/**
 * Positions for every node inside width x height. Grids (such as a maze) keep their grid shape; other graphs
 * are laid out by force when small and on a circle when large. Deterministic.
 */
export function layoutGraph(
	nodeCount: number,
	edges: readonly Edge[],
	width: number,
	height: number,
	padding = 28
): Point[] {
	if (nodeCount === 0) return [];
	if (nodeCount === 1) return [{ x: width / 2, y: height / 2 }];

	const grid = detectGrid(nodeCount, edges);
	if (grid) {
		const points = Array.from({ length: nodeCount }, (_, i) => ({
			x: i % grid.width,
			y: Math.floor(i / grid.width)
		}));
		return fit(points, width, height, padding);
	}

	const iterations = nodeCount <= 100 ? 250 : nodeCount <= 250 ? 120 : 50;
	const raw =
		nodeCount <= MAX_FORCE_NODES ? force(nodeCount, edges, iterations) : circle(nodeCount);
	return fit(raw, width, height, padding);
}
