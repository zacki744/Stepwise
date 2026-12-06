<script lang="ts">
	import type { OptionDescriptor } from '../operations/descriptors';
	import { PopButton } from '../ui/index.js';
	import ItemListField from './ItemListField.svelte';
	import type { RawItem, RawValue } from './optionValues';

	interface Props {
		option: OptionDescriptor;
		value: RawValue;
		error?: string;
		/** The option the next click on the picture would fill. */
		active?: boolean;
		onactivate?: () => void;
	}

	let { option, value = $bindable(), error, active = false, onactivate }: Props = $props();

	const id = $props.id();
	const text = $derived(typeof value === 'string' ? value : '');

	const hints: Partial<Record<OptionDescriptor['kind'], string>> = {
		node: 'node number, 0 or more',
		row: 'row number, 0 or more',
		column: 'column number, 0 or more',
		nodeList: 'node numbers separated by commas',
		seed: 'whole number; same seed, same result'
	};
</script>

<div class="flex flex-col gap-1">
	<div class="flex flex-wrap items-baseline gap-x-2">
		<label class="font-semibold" for="{id}-input">{option.label}</label>
		{#if option.required}<span class="text-[10px] font-semibold text-rust uppercase">required</span
			>{/if}
		<span class="text-[11px] text-muted">{hints[option.kind] ?? option.kind}</span>
	</div>

	{#if option.kind === 'bool'}
		<label class="flex items-center gap-2">
			<input
				id="{id}-input"
				type="checkbox"
				class="size-4 accent-[var(--green-strong)]"
				checked={value === true}
				onchange={(event) => (value = event.currentTarget.checked)}
			/>
			<span class="text-[12px] text-ink-2">{value === true ? 'on' : 'off'}</span>
		</label>
	{:else if option.kind === 'choice'}
		<select
			id="{id}-input"
			class="h-9 pop bg-card px-2 text-[13px]"
			value={text}
			onchange={(event) => (value = event.currentTarget.value)}
		>
			{#if !option.required}<option value="">(default)</option>{/if}
			{#each option.choices ?? [] as choice (choice)}
				<option value={choice}>{choice}</option>
			{/each}
		</select>
	{:else if option.kind === 'itemList'}
		<ItemListField label={option.label} bind:items={value as RawItem[]} />
	{:else}
		<div class="flex gap-2">
			<input
				id="{id}-input"
				class="h-9 min-w-0 flex-1 pop bg-card px-3 text-[13px] {error ? 'border-rust!' : ''} {active
					? 'ring-2 ring-green-strong'
					: ''}"
				inputmode={option.kind === 'nodeList' ? 'text' : 'numeric'}
				placeholder={option.default !== null && option.default !== undefined
					? `default ${JSON.stringify(option.default)}`
					: ''}
				value={text}
				aria-invalid={error ? 'true' : undefined}
				aria-describedby={error ? `${id}-error` : undefined}
				oninput={(event) => (value = event.currentTarget.value)}
				onfocus={onactivate}
			/>
			{#if option.kind === 'seed'}
				<PopButton onclick={() => (value = String(Math.floor(Math.random() * 1_000_000)))}
					>Random</PopButton
				>
			{/if}
		</div>
	{/if}

	{#if error}
		<p id="{id}-error" class="text-[11.5px] text-rust" role="alert">{error}</p>
	{/if}
</div>
