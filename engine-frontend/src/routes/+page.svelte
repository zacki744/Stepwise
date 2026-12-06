<script lang="ts">
	import { goto } from '$app/navigation';
	import { page } from '$app/state';
	import { onMount } from 'svelte';
	import HistoryPanel from '../lib/shell/HistoryPanel.svelte';
	import ImportPanel from '../lib/shell/ImportPanel.svelte';
	import MessageLog from '../lib/shell/MessageLog.svelte';
	import OperationBrowser from '../lib/shell/OperationBrowser.svelte';
	import OperationDetail from '../lib/shell/OperationDetail.svelte';
	import ResultPanel from '../lib/shell/ResultPanel.svelte';
	import SessionBar from '../lib/shell/SessionBar.svelte';
	import Stage from '../lib/render/Stage.svelte';
	import TopBar from '../lib/shell/TopBar.svelte';
	import { loadOperations, operationsState } from '../lib/stores/operations';
	import { serverBase } from '../lib/stores/serverAddress';
	import { PopButton, Tag } from '../lib/ui/index.js';

	let drawerOpen = $state(false);

	const selectedId = $derived(page.url.searchParams.get('op'));
	const selected = $derived($operationsState.operations.find((o) => o.id === selectedId) ?? null);

	function select(id: string): void {
		drawerOpen = false;
		const url = new URL(page.url.href);
		url.searchParams.set('op', id);
		goto(url, { replace: true, reset: false });
	}

	function reload(): void {
		loadOperations($serverBase);
	}

	onMount(reload);
</script>

<svelte:window onkeydown={(event) => event.key === 'Escape' && (drawerOpen = false)} />

<TopBar onmenu={() => (drawerOpen = true)} />

{#if drawerOpen}
	<button
		type="button"
		class="fixed inset-0 z-30 cursor-default bg-ink/40 lg:hidden"
		aria-label="Close the operation list"
		onclick={() => (drawerOpen = false)}
	></button>
{/if}

<div class="grid lg:grid-cols-[21rem_1fr]">
	<aside
		class="fixed inset-y-0 left-0 z-40 flex w-[min(21rem,88vw)] flex-col gap-3 border-r border-line bg-paper p-4 transition-transform lg:sticky lg:top-14 lg:z-0 lg:h-[calc(100vh-3.5rem)] lg:w-auto lg:translate-x-0 {drawerOpen
			? 'translate-x-0'
			: '-translate-x-full'}"
	>
		<div class="flex items-center justify-between lg:hidden">
			<span class="font-extrabold">Operations</span>
			<PopButton
				class="size-8 px-0"
				aria-label="Close the operation list"
				onclick={() => (drawerOpen = false)}
			>
				×
			</PopButton>
		</div>

		{#if $operationsState.status === 'error'}
			<div class="flex flex-col gap-2 panel p-3 text-[12px]">
				<Tag tone="orange">cannot reach the engine</Tag>
				<p class="text-muted">{$operationsState.error}</p>
			</div>
		{:else if $operationsState.status !== 'ready' && $operationsState.operations.length === 0}
			<p class="text-[12px] text-muted">Loading operations...</p>
		{/if}

		<OperationBrowser operations={$operationsState.operations} {selectedId} onselect={select} />

		<div class="flex flex-col gap-2 border-t border-line pt-3">
			<label class="text-[10px] font-semibold tracking-wide text-muted uppercase" for="server">
				Server
			</label>
			<div class="flex gap-2">
				<input
					id="server"
					bind:value={$serverBase}
					class="h-9 min-w-0 flex-1 pop bg-card px-2 text-[12px]"
					spellcheck="false"
				/>
				<PopButton onclick={reload} class="px-3">Load</PopButton>
			</div>
			<p class="text-[11px] text-muted">
				{$operationsState.operations.length} operations
			</p>
		</div>
	</aside>

	<main class="flex min-w-0 flex-col gap-5 p-4 lg:p-8">
		<SessionBar operation={selected} />
		<ImportPanel suggested={selected?.datasetType ?? null} />

		<div class="grid min-w-0 items-start gap-5 xl:grid-cols-[minmax(0,1fr)_minmax(0,28rem)]">
			<div class="flex min-w-0 flex-col gap-5 xl:sticky xl:top-20 xl:order-2">
				<Stage />
			</div>

			<div class="flex min-w-0 flex-col gap-5 xl:order-1">
				{#if selected}
					<OperationDetail operation={selected} />
				{:else}
					<section class="flex flex-col gap-3 panel p-6">
						<h1 class="text-2xl font-extrabold tracking-tight">Pick an operation</h1>
						<p class="max-w-prose text-[13px] text-ink-2">
							Everything here is built from what the engine says about itself: its operations, what
							each one takes, what it returns and which steps it narrates. Choose one from the list
							to read its description, then connect, start a session and run it.
						</p>
					</section>
				{/if}

				<ResultPanel />
				<HistoryPanel />
			</div>
		</div>

		<MessageLog />
	</main>
</div>
