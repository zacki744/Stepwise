<script lang="ts">
	import { playerView } from '../stores/playback';
	import { pickTarget } from '../stores/picker';
	import { Tag } from '../ui/index.js';
	import EditBar from './EditBar.svelte';
	import GraphView from './GraphView.svelte';
	import MatrixView from './MatrixView.svelte';
	import StepBar from './StepBar.svelte';
	import type { DatasetSnapshot } from './snapshots';
	import TreeView from './TreeView.svelte';

	const view = $derived($playerView);
	const shown = $derived(view.dataset);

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
		{#if shown}
			<Tag tone="violet">{shown.datasetType}</Tag>
			<span class="text-[11.5px] text-muted">{summary(shown)}</span>
		{/if}
	</div>

	{#if shown?.datasetType === 'matrix'}
		<MatrixView matrix={shown.payload} highlights={view.highlights} trail={view.trail} />
	{:else if shown?.datasetType === 'graph'}
		<GraphView graph={shown.payload} highlights={view.highlights} trail={view.trail} />
	{:else if shown?.datasetType === 'tree'}
		<TreeView tree={shown.payload} highlights={view.highlights} trail={view.trail} />
	{:else}
		<p class="rounded-pop border border-dashed border-line p-6 text-center text-[12px] text-muted">
			No dataset yet. Connect and start a session to see it here.
		</p>
	{/if}

	{#if $pickTarget && shown}
		<p class="text-[12px] text-ink-2">
			Click the picture to fill in <span class="font-semibold">{$pickTarget.label}</span>.
		</p>
	{/if}

	{#if shown}
		<EditBar datasetType={shown.datasetType} />
	{/if}

	<StepBar />
</section>
