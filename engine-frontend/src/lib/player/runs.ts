import type { ExecutionStats, ServerMessage, StepEventMessage } from '../protocol/messages';
import type { DatasetSnapshot } from '../render/snapshots';

export type RunStatus = 'running' | 'complete' | 'failed';

export interface Coalesced {
	totalSteps: number;
	countsByType: Record<string, number>;
}

/** One execution of an operation: what the dataset was, every step it narrated and how it ended. */
export interface Run {
	requestId: string;
	operationId: string;
	/** The dataset when the run started; steps are drawn on it. */
	before: DatasetSnapshot | null;
	steps: StepEventMessage[];
	/** Set instead of steps when the trace was too long to stream. */
	coalesced: Coalesced | null;
	status: RunStatus;
	resultSummary: unknown;
	stats: ExecutionStats | null;
	failure: string | null;
}

export function startRun(
	requestId: string,
	operationId: string,
	before: DatasetSnapshot | null
): Run {
	return {
		requestId,
		operationId,
		before,
		steps: [],
		coalesced: null,
		status: 'running',
		resultSummary: null,
		stats: null,
		failure: null
	};
}

function isCoalesced(payload: unknown): payload is Coalesced {
	return (
		typeof payload === 'object' &&
		payload !== null &&
		typeof (payload as Coalesced).totalSteps === 'number' &&
		typeof (payload as Coalesced).countsByType === 'object'
	);
}

/**
 * Folds one server message into the run. Step events carry no request id, so while a run is in progress they
 * belong to it; the engine finishes one operation before starting the next. Anything else is left alone.
 */
export function applyMessage(run: Run | null, message: ServerMessage): Run | null {
	if (!run) return run;

	switch (message.type) {
		case 'stepEvent':
			if (run.status !== 'running') return run;
			if (message.stepType === 'TraceCoalesced' && isCoalesced(message.payload))
				return { ...run, coalesced: message.payload };
			return { ...run, steps: [...run.steps, message] };
		case 'operationComplete':
			if (message.requestId !== run.requestId) return run;
			return {
				...run,
				status: 'complete',
				resultSummary: message.resultSummary,
				stats: message.stats ?? null
			};
		case 'operationFailed':
			if (message.requestId !== run.requestId) return run;
			return { ...run, status: 'failed', failure: message.reason };
		default:
			return run;
	}
}
