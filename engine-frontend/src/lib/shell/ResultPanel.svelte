<script lang="ts">
	import ResultView from '../results/ResultView.svelte';
	import { describeResult } from '../results/describe';
	import { history, selectedEntry } from '../stores/history';
	import { operationsState } from '../stores/operations';
	import { Tag } from '../ui/index.js';

	const entry = $derived.by(() => {
		const entries = $history?.entries ?? [];
		return entries.find((e) => e.id === $selectedEntry) ?? entries.at(-1) ?? null;
	});

	const returns = $derived(
		$operationsState.operations.find((o) => o.id === entry?.operationId)?.returns ?? null
	);

	const display = $derived(
		entry ? describeResult(entry.resultSummary, returns?.value ?? null) : null
	);
</script>

{#if entry && display}
	<section class="flex flex-col gap-3 panel p-4" aria-label="Result">
		<div class="flex flex-wrap items-center gap-2">
			<h2 class="text-[11px] font-bold tracking-wide text-muted uppercase">Result</h2>
			<span class="text-[13px] font-bold">{entry.label}</span>
			{#if entry.status === 'running'}<Tag tone="sand">running</Tag>{/if}
			{#if entry.status === 'failed'}<Tag tone="orange">failed</Tag>{/if}
		</div>

		{#if entry.status === 'failed'}
			<p class="text-[12px] text-rust" role="alert">{entry.failure}</p>
		{:else if entry.status === 'running'}
			<p class="text-[12px] text-muted">Waiting for the engine...</p>
		{:else}
			{#if returns}<p class="text-[12px] text-ink-2">{returns.description}</p>{/if}
			{#if display.kind === 'none'}
				<p class="text-[12px] text-muted">
					No value. The effect is on the dataset and in the steps.
				</p>
			{:else}
				<ResultView {display} />
			{/if}
			{#if entry.stats}
				<div class="flex flex-wrap gap-2">
					<Tag tone="plain">{entry.stats.steps} step{entry.stats.steps === 1 ? '' : 's'}</Tag>
					<Tag tone="plain">{entry.stats.workUnits} work units</Tag>
					<Tag tone="plain">{entry.stats.elapsedMs.toFixed(1)} ms</Tag>
				</div>
			{/if}
		{/if}
	</section>
{/if}
