<script lang="ts">
	import type { Shape } from '../operations/descriptors';
	import Self from './ShapeView.svelte';

	interface Props {
		shape: Shape;
		depth?: number;
	}

	let { shape, depth = 0 }: Props = $props();

	const label = $derived(
		shape.type === 'list'
			? `list of ${shape.item?.type ?? 'any'}`
			: shape.type === 'map'
				? `map of ${shape.item?.type ?? 'any'}`
				: shape.type
	);
</script>

<div class="font-mono text-[12px] leading-relaxed">
	{#if shape.name}<span class="font-semibold text-ink">{shape.name}</span>{/if}
	<span class="text-muted">{label}{shape.nullable ? ' or null' : ''}</span>

	{#if shape.type === 'object' && shape.fields?.length}
		<div class="ml-2 border-l border-line pl-3">
			{#each shape.fields as field (field.name)}
				<Self shape={field} depth={depth + 1} />
			{/each}
		</div>
	{:else if (shape.type === 'list' || shape.type === 'map') && shape.item && (shape.item.type === 'object' || shape.item.type === 'list' || shape.item.type === 'map')}
		<div class="ml-2 border-l border-line pl-3">
			<Self shape={shape.item} depth={depth + 1} />
		</div>
	{/if}
</div>
