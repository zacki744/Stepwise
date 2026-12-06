<script lang="ts">
	import type { Snippet } from 'svelte';
	import type { HTMLButtonAttributes } from 'svelte/elements';

	type Variant = 'plain' | 'green' | 'orange';

	interface Props extends HTMLButtonAttributes {
		variant?: Variant;
		children: Snippet;
	}

	let { variant = 'plain', class: className = '', children, ...rest }: Props = $props();

	// Full class names so Tailwind can see them.
	const fills: Record<Variant, string> = {
		plain: 'bg-sheet text-ink',
		green: 'bg-green text-ink',
		orange: 'bg-orange text-ink'
	};
</script>

<button
	type="button"
	class="inline-flex h-9 pop-pressable cursor-pointer items-center justify-center gap-2 pop px-4 text-[13px] font-bold {fills[
		variant
	]} {className}"
	{...rest}
>
	{@render children()}
</button>
