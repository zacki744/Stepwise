<script lang="ts">
	interface Props {
		label: string;
		/** null / undefined shows a dash, like a metric that has not been reached yet. */
		value?: string | number | null;
		/** The most recently filled-in tile gets a green edge. */
		active?: boolean;
		class?: string;
	}

	let { label, value = null, active = false, class: className = '' }: Props = $props();
</script>

<div
	class="relative min-w-28 rounded-[10px] border border-line bg-card px-3 py-2 {active
		? 'border-l-[3px] border-l-green-strong'
		: ''} {className}"
>
	<div class="text-[10px] font-medium tracking-wide text-muted uppercase">{label}</div>
	<div class="mt-0.5 text-[15px] font-bold text-ink">{value ?? '–'}</div>
</div>
