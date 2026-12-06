<script lang="ts">
	import type { Snippet } from 'svelte';

	type Tone = 'plain' | 'sand' | 'mint' | 'violet' | 'orange';

	interface Props {
		tone?: Tone;
		class?: string;
		children: Snippet;
	}

	let { tone = 'plain', class: className = '', children }: Props = $props();

	const fills: Record<Tone, string> = {
		plain: 'bg-sheet',
		sand: 'bg-sand',
		mint: 'bg-mint',
		violet: 'bg-violet',
		orange: 'bg-orange'
	};
</script>

<span
	class="inline-flex h-[26px] items-center gap-1.5 rounded-pill border-[0.8px] border-ink-2 px-2.5 text-[11.5px] font-semibold text-ink shadow-[inset_0_1px_0_var(--shine),0_1.5px_0_var(--ink-2)] {fills[
		tone
	]} {className}"
>
	{@render children()}
</span>
