<script lang="ts">
	import type { Effect, OperationDescriptor } from '../operations/descriptors';
	import { Tag } from '../ui/index.js';
	import OperationForm from '../forms/OperationForm.svelte';
	import ShapeView from './ShapeView.svelte';

	interface Props {
		operation: OperationDescriptor;
	}

	let { operation }: Props = $props();

	type Tone = 'plain' | 'sand' | 'mint' | 'violet' | 'orange';

	const effectText: Record<Effect, { tone: Tone; text: string }> = {
		readOnly: { tone: 'mint', text: 'read only' },
		replacesState: { tone: 'orange', text: 'changes the dataset' },
		producesNewDataset: { tone: 'violet', text: 'makes a new dataset' },
		producesValue: { tone: 'sand', text: 'returns a value' },
		replacesStateAndProducesValue: {
			tone: 'orange',
			text: 'changes the dataset and returns a value'
		}
	};

	const effect = $derived(operation.effect ? effectText[operation.effect] : null);
</script>

<article class="flex flex-col gap-5">
	<header class="flex flex-col gap-3">
		<div class="text-[12px] text-muted">
			{operation.datasetType} <span class="px-1">/</span>
			{operation.category}
		</div>
		<h1 class="text-2xl leading-tight font-extrabold tracking-tight">{operation.label}</h1>
		<div class="flex flex-wrap gap-2">
			<Tag tone="violet">{operation.datasetType}</Tag>
			{#if effect}<Tag tone={effect.tone}>{effect.text}</Tag>{/if}
			<Tag tone="sand"
				>{operation.steps.length} step type{operation.steps.length === 1 ? '' : 's'}</Tag
			>
		</div>
		<p class="max-w-prose text-[13px] text-ink-2">{operation.description}</p>
		<code class="text-[11px] text-muted">{operation.id}</code>
	</header>

	{#key operation.id}
		<OperationForm {operation} />
	{/key}

	<section class="flex flex-col gap-3 panel p-4">
		<h2 class="text-[11px] font-bold tracking-wide text-muted uppercase">Returns</h2>
		{#if operation.returns}
			<p class="text-[13px] text-ink-2">{operation.returns.description}</p>
			<ShapeView shape={operation.returns.value} />
		{:else}
			<p class="text-[12px] text-muted">No value. The effect is on the dataset and in the steps.</p>
		{/if}
	</section>

	<section class="flex flex-col gap-3 panel p-4">
		<h2 class="text-[11px] font-bold tracking-wide text-muted uppercase">Steps it narrates</h2>
		{#if operation.steps.length === 0}
			<p class="text-[12px] text-muted">This operation emits no steps.</p>
		{:else}
			<ul class="flex flex-col divide-y divide-line-soft">
				{#each operation.steps as step (step.type)}
					<li class="flex flex-col gap-1.5 py-2 first:pt-0 last:pb-0">
						<div class="flex flex-wrap items-center gap-2">
							<code class="font-semibold">{step.type}</code>
							<Tag tone={step.visual.kind === 'none' ? 'plain' : 'mint'}>{step.visual.kind}</Tag>
						</div>
						<p class="text-[12px] text-ink-2">{step.description}</p>
						{#if step.payload.length}
							<div class="text-[11px] text-muted">
								payload: {step.payload.map((field) => field.name).join(', ')}
							</div>
						{/if}
					</li>
				{/each}
			</ul>
		{/if}
	</section>
</article>
