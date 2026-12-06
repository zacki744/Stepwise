<script lang="ts">
	import { MAX_ROWS, type ResultDisplay } from './describe';

	interface Props {
		display: ResultDisplay;
	}

	let { display }: Props = $props();
</script>

{#if display.kind === 'none'}
	<p class="text-[12px] text-muted">No value.</p>
{:else if display.kind === 'scalar'}
	<p class="text-3xl font-extrabold tracking-tight break-all" data-testid="result-scalar">
		{display.text}
	</p>
{:else if display.kind === 'list'}
	<div class="flex flex-wrap gap-1.5" data-testid="result-list">
		{#each display.items as item, i (i)}
			<span class="pop bg-sheet px-2 py-0.5 text-[12px] font-bold">{item}</span>
		{:else}
			<span class="text-[12px] text-muted">The list is empty.</span>
		{/each}
	</div>
	{#if display.total > MAX_ROWS}
		<p class="text-[11px] text-muted">First {MAX_ROWS} of {display.total} shown.</p>
	{/if}
{:else if display.kind === 'fields'}
	<dl class="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1 text-[13px]" data-testid="result-fields">
		{#each display.entries as [name, text] (name)}
			<dt class="text-muted">{name}</dt>
			<dd class="font-bold break-all">{text}</dd>
		{/each}
	</dl>
{:else if display.kind === 'table'}
	<div class="max-h-72 overflow-auto border border-line" data-testid="result-table">
		<table class="w-full text-left text-[12px]">
			<thead class="sticky top-0 bg-sheet">
				<tr>
					{#each display.columns as column (column)}
						<th class="px-2 py-1 font-bold">{column}</th>
					{/each}
				</tr>
			</thead>
			<tbody>
				{#each display.rows as row, r (r)}
					<tr class="border-t border-line">
						{#each row as cell, c (c)}
							<td class="px-2 py-1">{cell}</td>
						{/each}
					</tr>
				{/each}
			</tbody>
		</table>
	</div>
	{#if display.total > MAX_ROWS}
		<p class="text-[11px] text-muted">First {MAX_ROWS} of {display.total} rows shown.</p>
	{/if}
{:else}
	<pre
		class="max-h-72 overflow-auto bg-sheet p-3 text-[11px] leading-relaxed"
		data-testid="result-json">{display.text}</pre>
	{#if display.truncated}
		<p class="text-[11px] text-muted">The value is long; only the start is shown.</p>
	{/if}
{/if}
