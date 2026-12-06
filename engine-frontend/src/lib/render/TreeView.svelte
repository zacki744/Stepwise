<script lang="ts">
	import { pickActive, routePick } from '../stores/picker';
	import { layoutTree } from './treeLayout';
	import { noHighlights, type Highlights, type TreeSnapshot } from './snapshots';

	interface Props {
		tree: TreeSnapshot;
		highlights?: Highlights;
		trail?: Highlights;
	}

	let { tree, highlights = noHighlights, trail = noHighlights }: Props = $props();

	const MAX_DRAWN_NODES = 600;
	const gapX = 46;
	const gapY = 64;
	const margin = 28;
	const radius = 16;

	const tooBig = $derived(tree.nodes.length > MAX_DRAWN_NODES);
	const layout = $derived(tooBig ? { nodes: [], columns: 0, levels: 0 } : layoutTree(tree));
	const bySlot = $derived(new Map(layout.nodes.map((node) => [node.slot, node])));
	const lit = $derived(slotSet(highlights));
	const seen = $derived(slotSet(trail));

	function slotSet(source: Highlights): ReadonlySet<number> {
		return new Set([...source.slots, ...source.nodes]);
	}

	const width = $derived(Math.max(240, (layout.columns - 1) * gapX + 2 * margin));
	const height = $derived(Math.max(120, (layout.levels - 1) * gapY + 2 * margin));

	const x = (column: number) => margin + column * gapX;
	const y = (depth: number) => margin + depth * gapY;
</script>

<div class="flex flex-col gap-2">
	{#if tooBig}
		<p class="rounded-pop border border-line bg-card p-4 text-[12px] text-muted">
			This tree has {tree.nodes.length} nodes, more than the {MAX_DRAWN_NODES} that can be drawn legibly.
			Operations still work on it; read their results in the log.
		</p>
	{:else if layout.nodes.length === 0}
		<p class="rounded-pop border border-line bg-card p-4 text-[12px] text-muted">
			The tree is empty.
		</p>
	{:else}
		<div class="max-h-[30rem] overflow-auto rounded-pop border border-line bg-stage">
			<svg
				{width}
				{height}
				viewBox="0 0 {width} {height}"
				role="img"
				aria-label="Tree with {layout.nodes.length} nodes"
				class="block"
			>
				{#each layout.nodes as node (node.slot)}
					{#each [node.left, node.right] as child, side (side)}
						{#if child !== null && bySlot.has(child)}
							{@const target = bySlot.get(child)!}
							<line
								x1={x(node.column)}
								y1={y(node.depth)}
								x2={x(target.column)}
								y2={y(target.depth)}
								stroke="var(--edge)"
								stroke-width="1.5"
								stroke-opacity="0.6"
							/>
						{/if}
					{/each}
				{/each}
				{#each layout.nodes as node (node.slot)}
					<!-- svelte-ignore a11y_click_events_have_key_events -->
					<!-- svelte-ignore a11y_no_static_element_interactions -->
					<g
						class={$pickActive ? 'cursor-crosshair' : ''}
						onclick={() => routePick({ value: node.value })}
					>
						<circle
							cx={x(node.column)}
							cy={y(node.depth)}
							r={radius}
							fill={lit.has(node.slot)
								? 'var(--green-strong)'
								: seen.has(node.slot)
									? 'var(--green)'
									: 'var(--sheet)'}
							stroke="var(--ink)"
							stroke-width="1.5"
						/>
						<text
							x={x(node.column)}
							y={y(node.depth)}
							text-anchor="middle"
							dominant-baseline="central"
							font-size="11"
							font-weight="700"
							fill={lit.has(node.slot) ? '#1d1b18' : 'var(--ink)'}>{node.value}</text
						>
					</g>
				{/each}
			</svg>
		</div>
		<p class="text-[11.5px] text-muted">
			{layout.nodes.length} node{layout.nodes.length === 1 ? '' : 's'}, {layout.levels} level{layout.levels ===
			1
				? ''
				: 's'}
		</p>
	{/if}
</div>
