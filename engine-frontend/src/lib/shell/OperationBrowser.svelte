<script lang="ts">
	import {
		groupByCategory,
		type DatasetType,
		type OperationDescriptor
	} from '../operations/descriptors';
	import { matchesQuery } from '../operations/search';

	interface Props {
		operations: OperationDescriptor[];
		selectedId: string | null;
		onselect: (id: string) => void;
	}

	let { operations, selectedId, onselect }: Props = $props();

	const datasets: { type: DatasetType; label: string; swatch: string }[] = [
		{ type: 'matrix', label: 'Matrix', swatch: 'bg-green' },
		{ type: 'graph', label: 'Graph', swatch: 'bg-violet' },
		{ type: 'tree', label: 'Tree', swatch: 'bg-orange' }
	];

	let query = $state('');
	let expanded = $state<Record<DatasetType, boolean>>({ matrix: false, graph: true, tree: false });

	const selectedDataset = $derived(operations.find((o) => o.id === selectedId)?.datasetType);
	const searching = $derived(query.trim().length > 0);

	const folders = $derived(
		datasets.map((dataset) => {
			const inFolder = operations.filter((o) => o.datasetType === dataset.type);
			const shown = inFolder.filter((o) => matchesQuery(o, query));
			return { ...dataset, total: inFolder.length, shown, categories: groupByCategory(shown) };
		})
	);

	const matchCount = $derived(folders.reduce((sum, folder) => sum + folder.shown.length, 0));

	function isOpen(type: DatasetType): boolean {
		return searching || expanded[type] || selectedDataset === type;
	}
</script>

<div class="flex min-h-0 flex-1 flex-col gap-3">
	<label class="relative block">
		<span class="sr-only">Search operations</span>
		<input
			type="search"
			bind:value={query}
			placeholder="Search operations"
			class="h-9 w-full pop bg-card px-3 text-[13px] placeholder:text-muted"
		/>
	</label>

	<nav class="flex min-h-0 flex-1 flex-col gap-1 overflow-y-auto pr-1" aria-label="Operations">
		{#each folders as folder (folder.type)}
			{#if !searching || folder.shown.length > 0}
				<section>
					<button
						type="button"
						class="flex w-full cursor-pointer items-center gap-2 rounded-pop px-2 py-2 text-left hover:bg-card"
						aria-expanded={isOpen(folder.type)}
						onclick={() => (expanded[folder.type] = !expanded[folder.type])}
					>
						<svg
							viewBox="0 0 16 16"
							class="size-3 shrink-0 transition-transform {isOpen(folder.type) ? 'rotate-90' : ''}"
							fill="none"
							stroke="currentColor"
							stroke-width="2"
							aria-hidden="true"><path d="M5 2l6 6-6 6" /></svg
						>
						<span class="size-4 shrink-0 rounded-[4px] border border-ink-2 {folder.swatch}"></span>
						<span class="flex-1 font-bold">{folder.label}</span>
						<span class="text-[11px] text-muted">
							{searching ? folder.shown.length : folder.total}
						</span>
					</button>

					{#if isOpen(folder.type)}
						<div class="mt-1 ml-3 flex flex-col gap-3 border-l border-line pb-2 pl-3">
							{#each [...folder.categories] as [category, items] (category)}
								<div class="flex flex-col gap-0.5">
									<h3 class="px-2 text-[10px] font-semibold tracking-wide text-muted uppercase">
										{category}
									</h3>
									{#each items as operation (operation.id)}
										<button
											type="button"
											class="cursor-pointer rounded-pop border px-2 py-1.5 text-left text-[12.5px] {operation.id ===
											selectedId
												? 'pop border-ink bg-green font-semibold'
												: 'border-transparent hover:bg-card'}"
											aria-current={operation.id === selectedId ? 'page' : undefined}
											onclick={() => onselect(operation.id)}
										>
											{operation.label}
										</button>
									{/each}
								</div>
							{/each}
						</div>
					{/if}
				</section>
			{/if}
		{/each}

		{#if searching && matchCount === 0}
			<p class="px-2 py-4 text-[12px] text-muted">Nothing matches "{query.trim()}".</p>
		{/if}
	</nav>
</div>
