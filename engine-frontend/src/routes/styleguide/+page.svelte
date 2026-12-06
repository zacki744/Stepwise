<script lang="ts">
	import { PopButton, Tag, Tile } from '#lib/ui/index.js';

	let dark = $state(false);
	$effect(() => {
		document.documentElement.dataset.theme = dark ? 'dark' : 'light';
	});
</script>

<main class="mx-auto flex max-w-3xl flex-col gap-8 p-6">
	<header class="flex items-center justify-between">
		<h1 class="text-xl font-extrabold tracking-tight">Stepwise style guide</h1>
		<PopButton onclick={() => (dark = !dark)}>{dark ? 'Light' : 'Dark'} theme</PopButton>
	</header>

	<section class="flex flex-col gap-3 panel p-4">
		<h2 class="text-xs font-bold text-muted uppercase">Buttons</h2>
		<div class="flex flex-wrap gap-3">
			<PopButton>Back</PopButton>
			<PopButton variant="green">Next: Resolve the domain</PopButton>
			<PopButton variant="orange">Run operation</PopButton>
			<PopButton disabled>Disabled</PopButton>
		</div>
	</section>

	<section class="flex flex-col gap-3 panel p-4">
		<h2 class="text-xs font-bold text-muted uppercase">Tags</h2>
		<div class="flex flex-wrap gap-2">
			<Tag>graph</Tag>
			<Tag tone="sand">producesValue</Tag>
			<Tag tone="mint">readOnly</Tag>
			<Tag tone="violet">7 steps</Tag>
			<Tag tone="orange">replacesState</Tag>
		</div>
	</section>

	<section class="flex flex-col gap-3 panel p-4">
		<h2 class="text-xs font-bold text-muted uppercase">Tiles</h2>
		<div class="flex flex-wrap gap-2">
			<Tile label="Distance" value={14} active />
			<Tile label="Path length" value={5} />
			<Tile label="Reached" />
		</div>
	</section>
</main>
