<script lang="ts">
	import {
		currentRun,
		goTo,
		playerIndex,
		playerView,
		playing,
		SPEED_MS,
		speed,
		stepBack,
		stepForward,
		toEnd,
		togglePlay,
		type SpeedName
	} from '../stores/playback';
	import { PopButton, Tag } from '../ui/index.js';

	const view = $derived($playerView);
	const run = $derived($currentRun);
	const next = $derived(run && view.index + 1 < view.total ? run.steps[view.index + 1] : null);

	// While playing, advance after the chosen delay. Reading the index restarts the timer for every step.
	$effect(() => {
		if (!$playing) return;
		void $playerIndex;
		const timer = setTimeout(stepForward, SPEED_MS[$speed]);
		return () => clearTimeout(timer);
	});

	const speeds: SpeedName[] = ['slow', 'normal', 'fast'];
</script>

{#if run && run.status === 'running'}
	<p class="text-[12px] text-muted" aria-live="polite">Running...</p>
{:else if run && run.status === 'failed'}
	<p class="text-[12px] text-rust" role="alert">Failed: {run.failure}</p>
{:else if run?.coalesced}
	<div class="flex flex-col gap-2 rounded-pop border border-line bg-card p-3 text-[12px]">
		<p>
			<span class="font-semibold">{run.coalesced.totalSteps} steps</span> is too many to replay one by
			one, so the engine sent a summary. The final dataset is shown.
		</p>
		<div class="flex flex-wrap gap-2">
			{#each Object.entries(run.coalesced.countsByType) as [type, count] (type)}
				<Tag tone="sand">{type} x {count}</Tag>
			{/each}
		</div>
	</div>
{:else if run && view.total > 0}
	<div class="flex flex-col gap-3" role="group" aria-label="Step player">
		<div class="min-h-10 text-[12.5px]" aria-live="polite">
			{#if view.step}
				<div class="flex flex-wrap items-center gap-2">
					<span class="text-muted">Step {view.index + 1} of {view.total}</span>
					<Tag tone="mint">{view.step.stepType}</Tag>
				</div>
				<p class="mt-1 text-ink-2">{view.step.description}</p>
			{:else}
				<span class="font-semibold">Done.</span>
				<span class="text-muted"
					>{view.total} step{view.total === 1 ? '' : 's'} played; this is the dataset now.</span
				>
			{/if}
		</div>

		<div class="flex items-center gap-2">
			<PopButton onclick={stepBack} disabled={view.index === 0}>Back</PopButton>
			<PopButton onclick={togglePlay}>
				{$playing ? 'Pause' : view.atEnd ? 'Replay' : 'Play'}
			</PopButton>
			<PopButton
				variant="green"
				class="min-w-0 flex-1 justify-start overflow-hidden"
				onclick={stepForward}
				disabled={view.atEnd}
			>
				<span class="truncate">
					{#if next}Next: {next.stepType}{:else if view.step}Finish{:else}Done{/if}
				</span>
			</PopButton>
		</div>

		<div class="flex items-center gap-3 text-[11.5px] text-muted">
			<input
				type="range"
				min="0"
				max={view.total}
				value={view.index}
				class="min-w-0 flex-1 accent-[var(--green-strong)]"
				aria-label="Position in the run"
				oninput={(event) => goTo(Number(event.currentTarget.value))}
			/>
			<span class="tabular-nums">{view.index}/{view.total}</span>
			<select
				class="h-7 pop bg-card px-1 text-[11.5px]"
				aria-label="Playback speed"
				bind:value={$speed}
			>
				{#each speeds as name (name)}<option value={name}>{name}</option>{/each}
			</select>
			<button type="button" class="cursor-pointer underline" onclick={toEnd} disabled={view.atEnd}
				>skip to end</button
			>
		</div>
	</div>
{/if}
