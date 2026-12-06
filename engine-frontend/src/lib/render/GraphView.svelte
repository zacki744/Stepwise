<script lang="ts">
	import { pickActive, routePick } from '../stores/picker';
	import { layoutGraph } from './graphLayout';
	import { buildLinks, litEdgeKeys, missingPairs, pairKey, type Link } from './graphLinks';
	import { noHighlights, type GraphSnapshot, type Highlights } from './snapshots';

	interface Props {
		graph: GraphSnapshot;
		highlights?: Highlights;
		/** What earlier steps touched, drawn lighter. */
		trail?: Highlights;
	}

	let { graph, highlights = noHighlights, trail = noHighlights }: Props = $props();

	/** Beyond this the picture would be a hairball; the numbers are still in the log and the results. */
	const MAX_DRAWN_NODES = 600;
	const height = 440;

	let width = $state(640);
	let hovered = $state<number | null>(null);

	const tooBig = $derived(graph.nodeCount > MAX_DRAWN_NODES);
	const points = $derived(tooBig ? [] : layoutGraph(graph.nodeCount, graph.edges, width, height));

	const links = $derived(buildLinks(graph.edges));
	const loops = $derived(graph.edges.filter(([from, to]) => from === to).map(([from]) => from));
	const showWeights = $derived(links.length <= 150 && links.some((link) => link.weight !== 1));

	function litNodeSet(nodes: number[], path: number[]): ReadonlySet<number> {
		return new Set([...nodes, ...path]);
	}

	const radius = $derived(graph.nodeCount <= 60 ? 14 : graph.nodeCount <= 200 ? 8 : 4);

	const litNodes = $derived(litNodeSet(highlights.nodes, highlights.path));
	const trailNodes = $derived(litNodeSet(trail.nodes, trail.path));
	const litEdges = $derived(litEdgeKeys(highlights.edges, highlights.path));
	const trailEdges = $derived(litEdgeKeys(trail.edges, trail.path));
	const ghosts = $derived(
		missingPairs(links, new Set([...trailEdges, ...litEdges]), graph.nodeCount).map(
			([from, to]) => ({
				from,
				to,
				now: litEdges.has(pairKey(from, to))
			})
		)
	);

	function isLit(link: Link): boolean {
		return litEdges.has(pairKey(link.from, link.to));
	}

	/** The line stops at the node's edge so an arrow head stays visible. */
	function trimmed(link: Link) {
		const a = points[link.from];
		const b = points[link.to];
		const length = Math.hypot(b.x - a.x, b.y - a.y) || 1;
		const ux = (b.x - a.x) / length;
		const uy = (b.y - a.y) / length;
		return {
			x1: a.x,
			y1: a.y,
			x2: link.oneWay ? b.x - ux * (radius + 2) : b.x,
			y2: link.oneWay ? b.y - uy * (radius + 2) : b.y
		};
	}

	const degree = $derived.by(() => {
		const counts = new Array<number>(graph.nodeCount).fill(0);
		for (const [from, to] of graph.edges) if (from !== to) counts[from]++;
		return counts;
	});
</script>

<div class="flex flex-col gap-2">
	{#if tooBig}
		<p class="rounded-pop border border-line bg-card p-4 text-[12px] text-muted">
			This graph has {graph.nodeCount} nodes, more than the {MAX_DRAWN_NODES} that can be drawn legibly.
			Operations still work on it; read their results in the log.
		</p>
	{:else}
		<div bind:clientWidth={width} class="rounded-pop border border-line bg-stage">
			<svg
				{width}
				{height}
				viewBox="0 0 {width} {height}"
				role="img"
				aria-label="Graph with {graph.nodeCount} nodes"
				class="block"
			>
				<defs>
					<marker
						id="arrow"
						viewBox="0 0 10 10"
						refX="9"
						refY="5"
						markerWidth="7"
						markerHeight="7"
						orient="auto-start-reverse"
					>
						<path d="M0 0L10 5L0 10z" fill="currentColor" />
					</marker>
				</defs>

				{#each links as link (`${link.from}-${link.to}`)}
					{@const line = trimmed(link)}
					{@const lit = isLit(link)}
					{@const seen = !lit && trailEdges.has(pairKey(link.from, link.to))}
					<line
						{...line}
						stroke={lit || seen ? 'var(--green-strong)' : 'var(--edge)'}
						stroke-width={lit ? 4 : seen ? 3 : 1.5}
						stroke-opacity={lit ? 1 : seen ? 0.6 : 0.55}
						color={lit || seen ? 'var(--green-strong)' : 'var(--edge)'}
						marker-end={link.oneWay ? 'url(#arrow)' : undefined}
					/>
					{#if showWeights}
						<text
							x={(line.x1 + line.x2) / 2}
							y={(line.y1 + line.y2) / 2 - 4}
							text-anchor="middle"
							font-size="10"
							fill="var(--muted)">{link.weight}</text
						>
					{/if}
				{/each}

				{#each ghosts as ghost (`${ghost.from}-${ghost.to}`)}
					<line
						x1={points[ghost.from].x}
						y1={points[ghost.from].y}
						x2={points[ghost.to].x}
						y2={points[ghost.to].y}
						stroke="var(--green-strong)"
						stroke-width={ghost.now ? 4 : 3}
						stroke-opacity={ghost.now ? 1 : 0.6}
						stroke-dasharray={ghost.now ? undefined : '5 4'}
					/>
				{/each}

				{#each loops as node (node)}
					<circle
						cx={points[node].x}
						cy={points[node].y - radius - 3}
						r="5"
						fill="none"
						stroke="var(--edge)"
						stroke-width="1.5"
					/>
				{/each}

				{#each points as point, node (node)}
					<!-- svelte-ignore a11y_click_events_have_key_events -->
					<!-- svelte-ignore a11y_no_static_element_interactions -->
					<g
						class={$pickActive ? 'cursor-crosshair' : ''}
						onclick={() => routePick({ node })}
						onmouseenter={() => (hovered = node)}
						onmouseleave={() => (hovered = null)}
					>
						<circle
							cx={point.x}
							cy={point.y}
							r={radius}
							fill={litNodes.has(node)
								? 'var(--green-strong)'
								: trailNodes.has(node)
									? 'var(--green)'
									: 'var(--sheet)'}
							stroke="var(--ink)"
							stroke-width={hovered === node ? 3 : 1.5}
						/>
						{#if radius >= 8}
							<text
								x={point.x}
								y={point.y}
								text-anchor="middle"
								dominant-baseline="central"
								font-size={radius >= 14 ? 11 : 8}
								font-weight="700"
								fill={litNodes.has(node) ? '#1d1b18' : 'var(--ink)'}
								pointer-events="none">{node}</text
							>
						{/if}
					</g>
				{/each}
			</svg>
		</div>
		<p class="h-4 text-[11.5px] text-muted">
			{#if hovered !== null}node {hovered}, {degree[hovered]} outgoing edge{degree[hovered] === 1
					? ''
					: 's'}{/if}
		</p>
	{/if}
</div>
