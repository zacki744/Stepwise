<script lang="ts">
	import { compareEntries } from '../history/log';
	import { connectionStatus } from '../stores/connection';
	import { history, selectedEntry } from '../stores/history';
	import { canUndo, loadSessionText, sessionFileText, undo } from '../stores/workflow';
	import { PopButton, Tag } from '../ui/index.js';

	let picked = $state<string[]>([]);
	let fileError = $state<string | null>(null);
	let fileInput: HTMLInputElement | undefined = $state();

	const entries = $derived($history?.entries ?? []);
	const shown = $derived([...entries].reverse());
	const connected = $derived($connectionStatus === 'connected');

	const pair = $derived.by(() => {
		const [a, b] = picked.map((id) => entries.find((e) => e.id === id));
		return a && b ? { a, b, ...compareEntries(a, b) } : null;
	});

	function togglePick(id: string): void {
		picked = picked.includes(id) ? picked.filter((p) => p !== id) : [...picked.slice(-1), id];
	}

	function optionsText(options: Record<string, unknown>): string {
		const text = JSON.stringify(options);
		return text.length > 60 ? `${text.slice(0, 57)}...` : text;
	}

	function save(): void {
		const text = sessionFileText();
		if (!text) return;
		const url = URL.createObjectURL(new Blob([text], { type: 'application/json' }));
		const link = document.createElement('a');
		link.href = url;
		link.download = 'stepwise-session.json';
		link.click();
		URL.revokeObjectURL(url);
	}

	async function load(event: Event): Promise<void> {
		const input = event.currentTarget as HTMLInputElement;
		const file = input.files?.[0];
		if (!file) return;
		fileError = loadSessionText(await file.text());
		picked = [];
		input.value = '';
	}
</script>

<section class="flex flex-col gap-3 panel p-4" aria-label="History">
	<div class="flex flex-wrap items-center gap-2">
		<h2 class="mr-auto text-[11px] font-bold tracking-wide text-muted uppercase">History</h2>
		<PopButton
			class="h-8 px-3"
			disabled={!connected || !canUndo($history)}
			onclick={() => {
				picked = [];
				undo();
			}}
		>
			Undo
		</PopButton>
		<PopButton class="h-8 px-3" disabled={!$history} onclick={save}>Save</PopButton>
		<PopButton class="h-8 px-3" disabled={!connected} onclick={() => fileInput?.click()}>
			Load
		</PopButton>
		<input
			bind:this={fileInput}
			type="file"
			accept="application/json,.json"
			class="hidden"
			aria-label="Load a session file"
			onchange={load}
		/>
	</div>

	{#if fileError}
		<p class="text-[12px] text-rust" role="alert">{fileError}</p>
	{/if}

	{#if shown.length === 0}
		<p class="text-[12px] text-muted">
			Operations you run appear here. Undo rebuilds the session without the last change. Save keeps
			the starting dataset and the changes as a file.
		</p>
	{:else}
		<ol class="flex flex-col divide-y divide-line text-[12px]">
			{#each shown as entry (entry.id)}
				<li class="flex flex-wrap items-center gap-2 py-1.5">
					<input
						type="checkbox"
						class="size-4 accent-ink"
						aria-label="Compare {entry.label}"
						checked={picked.includes(entry.id)}
						onchange={() => togglePick(entry.id)}
					/>
					<button
						type="button"
						class="cursor-pointer text-left font-bold underline-offset-2 hover:underline"
						onclick={() => selectedEntry.set(entry.id)}
					>
						{entry.label}
					</button>
					<code class="min-w-0 truncate text-muted">{optionsText(entry.options)}</code>
					{#if entry.status === 'running'}<Tag tone="sand">running</Tag>{/if}
					{#if entry.status === 'failed'}<Tag tone="orange">failed</Tag>{/if}
					{#if entry.stats}
						<span class="ml-auto text-muted"
							>{entry.stats.steps} step{entry.stats.steps === 1 ? '' : 's'}</span
						>
					{/if}
				</li>
			{/each}
		</ol>
		<p class="text-[11px] text-muted">Tick two runs to compare their cost.</p>
	{/if}

	{#if pair}
		<div class="flex flex-col gap-2 border border-line bg-sheet p-3" data-testid="compare">
			<table class="w-full text-left text-[12px]">
				<thead>
					<tr>
						<th class="py-1 text-muted"></th>
						<th class="py-1 font-bold">{pair.a.label}</th>
						<th class="py-1 font-bold">{pair.b.label}</th>
					</tr>
				</thead>
				<tbody>
					{#each pair.rows as row (row.label)}
						<tr class="border-t border-line">
							<td class="py-1 text-muted">{row.label}</td>
							<td class="py-1 {row.better === 'a' ? 'font-extrabold' : ''}">{row.a}</td>
							<td class="py-1 {row.better === 'b' ? 'font-extrabold' : ''}">{row.b}</td>
						</tr>
					{/each}
				</tbody>
			</table>
			{#if pair.sameResult !== null}
				<p class="text-[12px]">
					{pair.sameResult ? 'Both returned the same value.' : 'The values differ.'}
				</p>
			{/if}
			<p class="text-[11px] text-muted">Smaller is better. Bold marks the cheaper run.</p>
		</div>
	{/if}
</section>
