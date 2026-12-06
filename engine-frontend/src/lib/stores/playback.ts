import { derived, get, writable } from 'svelte/store';
import type { VisualHint } from '../operations/descriptors';
import type { ServerMessage } from '../protocol/messages';
import { applyMessage, startRun, type Run } from '../player/runs';
import { clampIndex, computeView, type PlayerView } from '../player/view';
import { dataset } from './dataset';
import { operationsState } from './operations';

export type SpeedName = 'slow' | 'normal' | 'fast';
export const SPEED_MS: Record<SpeedName, number> = { slow: 900, normal: 450, fast: 120 };

/** The run being shown: the latest operation, with its recorded steps. */
export const currentRun = writable<Run | null>(null);
export const playerIndex = writable(0);
export const playing = writable(false);
export const speed = writable<SpeedName>('normal');

function visualFor(operationId: string, stepType: string): VisualHint | undefined {
	return get(operationsState)
		.operations.find((operation) => operation.id === operationId)
		?.steps.find((step) => step.type === stepType)?.visual;
}

/** What the picture shows right now: the dataset, the current step's highlights and the trail behind it. */
export const playerView = derived(
	[currentRun, playerIndex, dataset, operationsState],
	([run, index, current]): PlayerView => computeView(run, index, current, visualFor)
);

function prefersReducedMotion(): boolean {
	return (
		typeof window !== 'undefined' && window.matchMedia('(prefers-reduced-motion: reduce)').matches
	);
}

/** Call just before sending an operation, so its steps are recorded against the dataset as it is now. */
export function beginRun(requestId: string, operationId: string): void {
	currentRun.set(startRun(requestId, operationId, get(dataset)));
	playerIndex.set(0);
	playing.set(false);
}

/** Feed every server message here. When a run finishes, its steps start playing from the first one. */
export function handleRunMessage(message: ServerMessage): void {
	const previous = get(currentRun);
	const next = applyMessage(previous, message);
	if (next === previous) return;
	currentRun.set(next);
	if (previous?.status === 'running' && next?.status === 'complete') {
		const playable = next.steps.length > 0 && !next.coalesced;
		playerIndex.set(playable ? 0 : next.steps.length);
		playing.set(playable && !prefersReducedMotion());
	}
}

function total(): number {
	return get(currentRun)?.steps.length ?? 0;
}

export function goTo(index: number): void {
	const end = total();
	const at = clampIndex(index, end);
	playerIndex.set(at);
	if (at >= end) playing.set(false);
}

export function stepForward(): void {
	goTo(get(playerIndex) + 1);
}

export function stepBack(): void {
	playing.set(false);
	goTo(get(playerIndex) - 1);
}

export function toEnd(): void {
	goTo(total());
}

export function togglePlay(): void {
	if (get(playing)) {
		playing.set(false);
		return;
	}
	if (get(playerIndex) >= total()) playerIndex.set(0);
	playing.set(total() > 0);
}

export function clearRun(): void {
	currentRun.set(null);
	playerIndex.set(0);
	playing.set(false);
}
