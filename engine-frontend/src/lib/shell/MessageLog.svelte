<script lang="ts">
	import { messageLog } from '../stores/connection';
	import { PopButton } from '../ui/index.js';

	const MAX_SHOWN = 200;
	const shown = $derived($messageLog.slice(-MAX_SHOWN));

	function tone(type: string): string {
		switch (type) {
			case 'stepEvent':
				return 'text-ink-2';
			case 'operationComplete':
			case 'sessionReady':
				return 'text-green-strong';
			case 'error':
			case 'operationFailed':
				return 'text-rust';
			default:
				return 'text-muted';
		}
	}
</script>

<details class="group panel" open>
	<summary class="flex cursor-pointer items-center gap-3 p-3 select-none">
		<span class="text-[11px] font-bold tracking-wide text-muted uppercase">Live log</span>
		<span class="text-[11px] text-muted"
			>{$messageLog.length} message{$messageLog.length === 1 ? '' : 's'}</span
		>
		<PopButton
			class="ml-auto h-7 px-2 text-[11px]"
			onclick={(event: MouseEvent) => {
				event.preventDefault();
				messageLog.set([]);
			}}
		>
			Clear
		</PopButton>
	</summary>
	<div class="max-h-72 overflow-y-auto border-t border-line-soft p-3 font-mono text-[11.5px]">
		{#each shown as message, index (index)}
			<div class="break-all {tone(message.type)}">{JSON.stringify(message)}</div>
		{:else}
			<p class="text-muted">Nothing yet. Connect, start a session and run an operation.</p>
		{/each}
	</div>
</details>
