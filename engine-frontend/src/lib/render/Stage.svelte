<script lang="ts">
	import { dataset } from '../stores/dataset';
	import { pickTarget } from '../stores/picker';
	import { Tag } from '../ui/index.js';
	import GraphView from './GraphView.svelte';
	import MatrixView from './MatrixView.svelte';
	import { noHighlights, type DatasetSnapshot, type Highlights } from './snapshots';
	import TreeView from './TreeView.svelte';

	interface Props {
		highlights?: Highlights;
	}

	let { highlights = noHighlights }: Props = $props();

	function summary(snapshot: DatasetSnapshot): string {
		switch (snapshot.datasetType) {
			case 'matrix':
				return `${snapshot.payload.rows} x ${snapshot.payload.columns}`;
			case 'graph':
				return `${snapshot.payload.nodeCount} nodes, ${snapshot.payload.edges.length} edges`;
			case 'tree':
				return `${snapshot.payload.nodes.length} nodes`;
		}
	}
</script>

<section class="flex flex-col gap-3 panel p-4" aria-label="Dataset">
	<div class="flex flex-wrap items-center gap-2">
		<h2 class="text-[11px] font-bold tracking-wide text-muted uppercase">Dataset</h2>
		{#if $dataset}
			<Tag tone="violet">{$dataset.datasetType}</Tag>
			<span class="text-[11.5px] text-muted">{summary($dataset)}</span>
		{/if}
	</div>

	{#if $dataset?.datasetType === 'matrix'}
		<MatrixView matrix={$dataset.payload} {highlights} />
	{:else if $dataset?.datasetType === 'graph'}
		<GraphView graph={$dataset.payload} {highlights} />
	{:else if $dataset?.datasetType === 'tree'}
		<TreeView tree={$dataset.payload} {highlights} />
	{:else}
		<p class="rounded-pop border border-dashed border-line p-6 text-center text-[12px] text-muted">
			No dataset yet. Connect and start a session to see it here.
		</p>
	{/if}

	{#if $pickTarget && $dataset}
		<p class="text-[12px] text-ink-2">
			Click the picture to fill in <span class="font-semibold">{$pickTarget.label}</span>.
		</p>
	{/if}
</section>
