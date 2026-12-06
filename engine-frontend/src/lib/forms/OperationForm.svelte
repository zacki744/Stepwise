<script lang="ts">
	import type { OperationDescriptor } from '../operations/descriptors';
	import {
		connectionStatus,
		latestMessage,
		send,
		sessionId,
		statusMessage
	} from '../stores/connection';
	import { sessionDataset } from '../stores/session';
	import { PopButton } from '../ui/index.js';
	import OptionField from './OptionField.svelte';
	import { buildOptions, initialValues, type RawValues } from './optionValues';

	interface Props {
		operation: OperationDescriptor;
	}

	let { operation }: Props = $props();

	// The form is re-created for each operation ({#key} in OperationDetail), so the first value is the right one.
	// svelte-ignore state_referenced_locally
	let values = $state<RawValues>(initialValues(operation));
	let errors = $state<Record<string, string>>({});
	let pendingRequest = $state<string | null>(null);

	const hasSession = $derived(
		$connectionStatus === 'connected' &&
			$sessionId !== null &&
			$sessionDataset === operation.datasetType
	);

	$effect(() => {
		const message = $latestMessage;
		if (!message || pendingRequest === null) return;
		if (
			(message.type === 'operationComplete' || message.type === 'operationFailed') &&
			message.requestId === pendingRequest
		)
			pendingRequest = null;
	});

	function run(event: SubmitEvent): void {
		event.preventDefault();
		const result = buildOptions(operation, values);
		if (!result.ok) {
			errors = result.errors;
			return;
		}
		errors = {};
		statusMessage.set(null);
		const requestId = crypto.randomUUID();
		pendingRequest = requestId;
		send({
			type: 'executeOperation',
			requestId,
			operationId: operation.id,
			options: result.options
		});
	}

	function reset(): void {
		values = initialValues(operation);
		errors = {};
	}
</script>

<form class="flex flex-col gap-4 panel p-4" onsubmit={run} novalidate>
	<h2 class="text-[11px] font-bold tracking-wide text-muted uppercase">Run</h2>

	{#if operation.options.length === 0}
		<p class="text-[12px] text-muted">This operation takes no options.</p>
	{/if}

	{#each operation.options as option (option.name)}
		<OptionField {option} bind:value={values[option.name]} error={errors[option.name]} />
	{/each}

	{#if operation.returns}
		<p class="text-[12px] text-ink-2">
			<span class="font-semibold">Returns:</span>
			{operation.returns.description}
		</p>
	{/if}

	<div class="flex flex-wrap items-center gap-3">
		<PopButton type="submit" variant="orange" disabled={!hasSession || pendingRequest !== null}>
			{pendingRequest !== null ? 'Running...' : 'Run'}
		</PopButton>
		{#if operation.options.length > 0}
			<PopButton onclick={reset}>Reset to example</PopButton>
		{/if}
		{#if !hasSession}
			<span class="text-[12px] text-muted">
				Connect and start a {operation.datasetType} session above to run this.
			</span>
		{/if}
	</div>

	{#if Object.keys(errors).length > 0}
		<p class="text-[12px] text-rust" role="alert">Fix the highlighted options and run again.</p>
	{/if}
	{#if $statusMessage}
		<p class="text-[12px] text-rust" role="alert">{$statusMessage.text}</p>
	{/if}
</form>
