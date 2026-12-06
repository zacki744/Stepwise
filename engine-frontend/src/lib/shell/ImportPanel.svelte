<script lang="ts">
	import { importPayload, type ImportOptions } from '../editing/tools';
	import type { DatasetType } from '../operations/descriptors';
	import { connectionStatus, statusMessage } from '../stores/connection';
	import { newSession } from '../stores/workflow';
	import { PopButton } from '../ui/index.js';

	interface Props {
		/** The dataset type of the open operation, used as the first choice. */
		suggested: DatasetType | null;
	}

	let { suggested }: Props = $props();

	// svelte-ignore state_referenced_locally
	let datasetType = $state<DatasetType>(suggested ?? 'graph');
	let text = $state('');
	let format = $state<ImportOptions['format']>('edgeList');
	let directed = $state(false);
	let empty = $state(false);

	$effect(() => {
		if (suggested) datasetType = suggested;
	});

	const examples: Record<DatasetType, string> = {
		matrix: 'One row per line, values separated by spaces or commas:\n1 0 0\n0 1 0',
		graph:
			'Edge list: "from to" or "from to weight", one connection per line:\n0 1 4\n1 2 2.5\nOr "node: neighbour neighbour" lines with the adjacency format.',
		tree: 'Whole numbers, inserted in the order given:\n50 30 70 20 40'
	};

	function start(event: SubmitEvent): void {
		event.preventDefault();
		const payload = importPayload(datasetType, text, { format, directed });
		empty = payload === null;
		if (payload) {
			statusMessage.set(null);
			newSession(datasetType, payload);
		}
	}
</script>

{#if $connectionStatus === 'connected'}
	<details class="panel p-3">
		<summary class="cursor-pointer text-[13px] font-bold">Import a dataset from text</summary>
		<form class="mt-3 flex flex-col gap-3" onsubmit={start}>
			<div class="flex flex-wrap items-center gap-3 text-[12px]">
				<label class="flex items-center gap-2">
					Type
					<select class="h-8 pop bg-card px-2" bind:value={datasetType}>
						<option value="matrix">matrix</option>
						<option value="graph">graph</option>
						<option value="tree">tree</option>
					</select>
				</label>
				{#if datasetType === 'graph'}
					<label class="flex items-center gap-2">
						Format
						<select class="h-8 pop bg-card px-2" bind:value={format}>
							<option value="edgeList">edge list</option>
							<option value="adjacencyList">adjacency list</option>
						</select>
					</label>
					<label class="flex items-center gap-2">
						<input type="checkbox" class="size-4 accent-ink" bind:checked={directed} />
						Directed
					</label>
				{/if}
			</div>

			<textarea
				class="min-h-32 pop bg-card p-2 font-mono text-[12px]"
				aria-label="Dataset text"
				spellcheck="false"
				placeholder="# Lines starting with # are comments"
				bind:value={text}></textarea>
			<p class="text-[11px] whitespace-pre-line text-muted">{examples[datasetType]}</p>

			<div class="flex flex-wrap items-center gap-3">
				<PopButton type="submit" variant="green">Start session from text</PopButton>
				{#if empty}<span class="text-[12px] text-rust" role="alert">Paste some text first.</span
					>{/if}
				{#if $statusMessage}
					<span class="text-[12px] text-rust" role="alert">{$statusMessage.text}</span>
				{/if}
			</div>
		</form>
	</details>
{/if}
