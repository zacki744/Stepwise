<script lang="ts">
	import { connectionStatus } from '../stores/connection';
	import { theme, toggleTheme } from '../stores/theme';
	import { Tag } from '../ui/index.js';

	interface Props {
		onmenu: () => void;
	}

	let { onmenu }: Props = $props();

	const statusTone = $derived(
		$connectionStatus === 'connected'
			? 'mint'
			: $connectionStatus === 'connecting'
				? 'sand'
				: 'plain'
	);
</script>

<header
	class="sticky top-0 z-20 flex h-14 items-center gap-3 border-b border-line bg-paper/90 px-4 backdrop-blur"
>
	<button
		type="button"
		class="grid size-9 pop-pressable cursor-pointer place-items-center pop bg-sheet lg:hidden"
		aria-label="Open the operation list"
		onclick={onmenu}
	>
		<svg viewBox="0 0 20 20" class="size-4" fill="none" stroke="currentColor" stroke-width="2">
			<path d="M3 5h14M3 10h14M3 15h14" />
		</svg>
	</button>

	<a href="/" class="flex items-center gap-2 text-[15px] font-extrabold tracking-tight">
		<span class="grid size-8 place-items-center pop bg-green" aria-hidden="true">
			<svg viewBox="0 0 20 20" class="size-4" fill="none" stroke="currentColor" stroke-width="2.2">
				<path d="M3 16h4v-4h4V8h4V4h2" />
			</svg>
		</span>
		Stepwise
	</a>

	<div class="ml-auto flex items-center gap-3">
		<Tag tone={statusTone}>{$connectionStatus}</Tag>
		<button
			type="button"
			class="grid size-9 pop-pressable cursor-pointer place-items-center pop bg-sheet"
			aria-label={$theme === 'dark' ? 'Switch to light theme' : 'Switch to dark theme'}
			onclick={toggleTheme}
		>
			{#if $theme === 'dark'}
				<svg viewBox="0 0 20 20" class="size-4" fill="none" stroke="currentColor" stroke-width="2">
					<circle cx="10" cy="10" r="3.5" />
					<path
						d="M10 2v2M10 16v2M2 10h2M16 10h2M4.5 4.5l1.4 1.4M14.1 14.1l1.4 1.4M4.5 15.5l1.4-1.4M14.1 5.9l1.4-1.4"
					/>
				</svg>
			{:else}
				<svg viewBox="0 0 20 20" class="size-4" fill="none" stroke="currentColor" stroke-width="2">
					<path d="M16 11.5A6.5 6.5 0 018.5 4 6.5 6.5 0 1016 11.5z" />
				</svg>
			{/if}
		</button>
	</div>
</header>
