<script lang="ts">
	import type { RawItem } from './optionValues';
	import { PopButton } from '../ui/index.js';

	interface Props {
		items: RawItem[];
		label: string;
	}

	let { items = $bindable(), label }: Props = $props();

	function add(): void {
		const nextId = items.reduce((max, item) => Math.max(max, Number(item.id) || 0), 0) + 1;
		items = [...items, { id: String(nextId), width: '1', height: '1' }];
	}

	function remove(index: number): void {
		items = items.filter((_, i) => i !== index);
	}
</script>

<div class="flex flex-col gap-2">
	{#each items as item, index (index)}
		<div class="flex items-center gap-2">
			{#each [['id', 'Id'], ['width', 'Width'], ['height', 'Height']] as const as [key, name] (key)}
				<label class="flex min-w-0 flex-1 flex-col gap-0.5">
					<span class="text-[10px] text-muted">{name}</span>
					<input
						class="h-8 min-w-0 pop bg-card px-2 text-[12px]"
						inputmode="numeric"
						aria-label="{label}, item {index + 1}, {name.toLowerCase()}"
						bind:value={item[key]}
					/>
				</label>
			{/each}
			<PopButton
				class="mt-4 size-8 px-0"
				aria-label="Remove item {index + 1}"
				onclick={() => remove(index)}
			>
				×
			</PopButton>
		</div>
	{/each}
	<div>
		<PopButton class="h-8 px-3 text-[12px]" onclick={add}>Add item</PopButton>
	</div>
</div>
