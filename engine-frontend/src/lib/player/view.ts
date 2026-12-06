import type { VisualHint } from '../operations/descriptors';
import type { StepEventMessage } from '../protocol/messages';
import { noHighlights, type DatasetSnapshot, type Highlights } from '../render/snapshots';
import { highlightsFor, mergeHighlights } from './highlights';
import type { Run } from './runs';

export interface PlayerView {
	/** What to draw: the dataset before the run while its steps play, the current one at the end. */
	dataset: DatasetSnapshot | null;
	/** The step being shown, strongly. */
	highlights: Highlights;
	/** Everything the earlier steps touched, lightly, so the walk leaves a trail. */
	trail: Highlights;
	step: StepEventMessage | null;
	/** 0-based position; equals `total` at the end. */
	index: number;
	total: number;
	/** True at the end of the run (or when there is nothing to step through): the final dataset is shown. */
	atEnd: boolean;
}

export function clampIndex(index: number, total: number): number {
	return Math.max(0, Math.min(total, Math.floor(index)));
}

/**
 * What the picture should show for a run at a position. `visualFor` looks up how a step type is drawn.
 */
export function computeView(
	run: Run | null,
	index: number,
	current: DatasetSnapshot | null,
	visualFor: (operationId: string, stepType: string) => VisualHint | undefined
): PlayerView {
	const idle: PlayerView = {
		dataset: current,
		highlights: noHighlights,
		trail: noHighlights,
		step: null,
		index: 0,
		total: 0,
		atEnd: true
	};
	if (!run) return idle;

	const total = run.steps.length;
	if (run.status === 'running')
		return { ...idle, dataset: run.before ?? current, total, index: 0, atEnd: false };
	if (run.status === 'failed' || run.coalesced || total === 0) return { ...idle, total };

	const at = clampIndex(index, total);
	if (at >= total) return { ...idle, index: total, total };

	let trail = noHighlights;
	for (let i = 0; i < at; i++) {
		const earlier = run.steps[i];
		trail = mergeHighlights(
			trail,
			highlightsFor(earlier.payload, visualFor(run.operationId, earlier.stepType))
		);
	}
	const step = run.steps[at];
	return {
		dataset: run.before ?? current,
		highlights: highlightsFor(step.payload, visualFor(run.operationId, step.stepType)),
		trail,
		step,
		index: at,
		total,
		atEnd: false
	};
}
