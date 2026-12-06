<script lang="ts">
	import { toSocketUrl } from '../config';
	import type { OperationDescriptor } from '../operations/descriptors';
	import { connect, connectionStatus, disconnect, sessionId } from '../stores/connection';
	import { serverBase } from '../stores/serverAddress';
	import { sessionDataset } from '../stores/session';
	import { newSession as startSession } from '../stores/workflow';
	import { PopButton } from '../ui/index.js';

	interface Props {
		operation: OperationDescriptor | null;
	}

	let { operation }: Props = $props();

	const connected = $derived($connectionStatus === 'connected');
	const hasMatchingSession = $derived(
		operation !== null && $sessionId !== null && $sessionDataset === operation.datasetType
	);

	function startConnection(): void {
		try {
			connect(toSocketUrl($serverBase));
		} catch {
			// an unparsable server address: the status stays "disconnected"
		}
	}

	function newSession(): void {
		if (operation) startSession(operation.datasetType);
	}
</script>

<div class="flex flex-wrap items-center gap-3 panel p-3">
	{#if !connected}
		<PopButton
			variant="green"
			onclick={startConnection}
			disabled={$connectionStatus === 'connecting'}
		>
			Connect
		</PopButton>
		<span class="text-[12px] text-muted">Connect to run operations on a live session.</span>
	{:else}
		<PopButton onclick={newSession} disabled={!operation}>
			New {operation?.datasetType ?? 'dataset'} session
		</PopButton>
		<PopButton onclick={disconnect} class="ml-auto">Disconnect</PopButton>
		{#if operation && !hasMatchingSession}
			<span class="w-full text-[12px] text-muted">
				Start a {operation.datasetType} session first. It uses a small sample dataset.
			</span>
		{/if}
	{/if}
</div>
