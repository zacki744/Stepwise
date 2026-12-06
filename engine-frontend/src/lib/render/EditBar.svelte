<script lang="ts">
	import { onDestroy } from 'svelte';
	import {
		addNodeEdit,
		applyClick,
		defaultSettings,
		insertValueEdit,
		operationsNeeded,
		toolInfo,
		toolsFor,
		type EditSettings,
		type Pending,
		type ToolId
	} from '../editing/tools';
	import type { Pick } from '../forms/pick';
	import type { DatasetType } from '../operations/descriptors';
	import { editHandler } from '../stores/picker';
	import { operationsState } from '../stores/operations';
	import { runEdit } from '../stores/workflow';
	import { PopButton } from '../ui/index.js';

	interface Props {
		datasetType: DatasetType;
	}

	let { datasetType }: Props = $props();

	let tool = $state<ToolId | null>(null);
	let pending = $state<Pending>(null);
	let settings = $state<EditSettings>({ ...defaultSettings });
	let insertText = $state('');
	let problem = $state<string | null>(null);

	const listed = $derived(new Set($operationsState.operations.map((o) => o.id)));
	const available = (ids: string[]) => ids.every((id) => listed.has(id));

	// Only tools whose operations the engine lists are offered.
	const tools = $derived(
		toolsFor(datasetType).filter((info) => available(operationsNeeded(info.id)))
	);
	const canAddNode = $derived(datasetType === 'graph' && available(['add-node']));
	const canInsert = $derived(datasetType === 'tree' && available(['insert-node']));

	function onPick(pick: Pick): void {
		if (!tool) return;
		const result = applyClick(tool, pending, settings, pick);
		pending = result.pending;
		if (result.edit) runEdit(datasetType, result.edit);
	}

	function choose(id: ToolId): void {
		tool = tool === id ? null : id;
		pending = null;
	}

	$effect(() => {
		editHandler.set(tool ? onPick : null);
	});

	// A tool belongs to one dataset type; switching type (a new session) switches it off.
	$effect(() => {
		void datasetType;
		tool = null;
		pending = null;
	});

	onDestroy(() => editHandler.set(null));

	function insert(event: SubmitEvent): void {
		event.preventDefault();
		const edit = insertValueEdit(insertText);
		if (!edit) {
			problem = 'Type a whole number to insert.';
			return;
		}
		problem = null;
		runEdit(datasetType, edit);
		insertText = '';
	}
</script>

<svelte:window onkeydown={(event) => event.key === 'Escape' && ((pending = null), (tool = null))} />

{#if tools.length > 0 || canAddNode || canInsert}
	<div
		class="flex flex-col gap-2 border-t border-line pt-3"
		aria-label="Edit the dataset"
		role="group"
	>
		<div class="flex flex-wrap items-center gap-2">
			<span class="text-[11px] font-bold tracking-wide text-muted uppercase">Edit</span>
			{#each tools as info (info.id)}
				<PopButton
					class="h-8 px-3 {tool === info.id ? 'bg-green' : ''}"
					aria-pressed={tool === info.id}
					onclick={() => choose(info.id)}
				>
					{info.label}
				</PopButton>
			{/each}
			{#if canAddNode}
				<PopButton class="h-8 px-3" onclick={() => runEdit(datasetType, addNodeEdit())}>
					Add node
				</PopButton>
			{/if}
		</div>

		{#if tool === 'paint'}
			<label class="flex items-center gap-2 text-[12px]">
				Value
				<input
					type="number"
					step="1"
					class="h-8 w-24 pop bg-card px-2"
					value={settings.value}
					oninput={(event) => (settings.value = Math.trunc(Number(event.currentTarget.value) || 0))}
				/>
			</label>
		{/if}

		{#if tool === 'connect' || tool === 'disconnect'}
			<div class="flex flex-wrap items-center gap-3 text-[12px]">
				{#if tool === 'connect'}
					<label class="flex items-center gap-2">
						Weight
						<input
							type="number"
							step="any"
							class="h-8 w-24 pop bg-card px-2"
							value={settings.weight}
							oninput={(event) => (settings.weight = Number(event.currentTarget.value) || 0)}
						/>
					</label>
				{/if}
				<label class="flex items-center gap-2">
					<input type="checkbox" class="size-4 accent-ink" bind:checked={settings.oneWay} />
					One-way (first to second)
				</label>
			</div>
		{/if}

		{#if tool}
			<p class="text-[12px] text-ink-2" role="status">
				{#if pending !== null}
					Node <span class="font-bold">{pending}</span> picked. Click the second node, or the same one
					to cancel.
				{:else}
					{toolInfo(tool).hint}
				{/if}
				<span class="text-muted">Esc turns the tool off.</span>
			</p>
		{/if}

		{#if canInsert}
			<form class="flex flex-wrap items-center gap-2" onsubmit={insert}>
				<input
					class="h-8 w-28 pop bg-card px-2 text-[12px]"
					placeholder="value"
					aria-label="Value to insert"
					inputmode="numeric"
					bind:value={insertText}
				/>
				<PopButton type="submit" class="h-8 px-3">Insert</PopButton>
				{#if problem}<span class="text-[12px] text-rust" role="alert">{problem}</span>{/if}
			</form>
		{/if}
	</div>
{/if}
