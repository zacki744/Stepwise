import type { DatasetType, Effect } from '../operations/descriptors';
import type { ExecutionStats, LoggedOperationDto, ServerMessage } from '../protocol/messages';

export type EntryStatus = 'running' | 'done' | 'failed';

/** One operation the user ran in this session. */
export interface HistoryEntry {
	/** The request id of the run; also the key for the entry. */
	id: string;
	operationId: string;
	label: string;
	options: Record<string, unknown>;
	effect: Effect | null;
	status: EntryStatus;
	resultSummary: unknown;
	stats: ExecutionStats | null;
	failure: string | null;
}

/** Everything needed to rebuild the session: the dataset it started from and what was run on it. */
export interface SessionRecord {
	datasetType: DatasetType;
	initialPayload: unknown;
	entries: HistoryEntry[];
}

export function startRecord(datasetType: DatasetType, initialPayload: unknown): SessionRecord {
	return { datasetType, initialPayload, entries: [] };
}

/** True when running the operation leaves the session with a different dataset. */
export function changesState(effect: Effect | null): boolean {
	return (
		effect === 'replacesState' ||
		effect === 'producesNewDataset' ||
		effect === 'replacesStateAndProducesValue'
	);
}

/** An entry the engine has to replay to get back to the same dataset. */
export function isReplayable(entry: HistoryEntry): boolean {
	return entry.status === 'done' && changesState(entry.effect);
}

/** The op log to hand to rehydrateSession. */
export function replayLog(record: SessionRecord): LoggedOperationDto[] {
	return record.entries
		.filter(isReplayable)
		.map((entry) => ({ operationId: entry.operationId, options: entry.options }));
}

export function addEntry(record: SessionRecord, entry: HistoryEntry): SessionRecord {
	return { ...record, entries: [...record.entries, entry] };
}

export function newEntry(
	id: string,
	operationId: string,
	label: string,
	options: Record<string, unknown>,
	effect: Effect | null
): HistoryEntry {
	return {
		id,
		operationId,
		label,
		options,
		effect,
		status: 'running',
		resultSummary: null,
		stats: null,
		failure: null
	};
}

function update(record: SessionRecord, id: string, change: Partial<HistoryEntry>): SessionRecord {
	if (!record.entries.some((entry) => entry.id === id)) return record;
	return {
		...record,
		entries: record.entries.map((entry) => (entry.id === id ? { ...entry, ...change } : entry))
	};
}

/** Folds the end of a run into its entry. Other messages leave the record as it is. */
export function applyMessage(record: SessionRecord, message: ServerMessage): SessionRecord {
	if (message.type === 'operationComplete')
		return update(record, message.requestId, {
			status: 'done',
			resultSummary: message.resultSummary,
			stats: message.stats ?? null
		});
	if (message.type === 'operationFailed')
		return update(record, message.requestId, { status: 'failed', failure: message.reason });
	return record;
}

export function isBusy(record: SessionRecord): boolean {
	return record.entries.some((entry) => entry.status === 'running');
}

/**
 * Drops the last dataset-changing operation, and everything after it (those runs saw the dataset it made).
 * null when there is nothing to undo.
 */
export function undoLast(record: SessionRecord): SessionRecord | null {
	for (let i = record.entries.length - 1; i >= 0; i--) {
		if (isReplayable(record.entries[i])) return { ...record, entries: record.entries.slice(0, i) };
	}
	return null;
}

export interface ComparisonRow {
	label: string;
	a: string;
	b: string;
	/** The side with the smaller number, null on a tie or when a side has no number. */
	better: 'a' | 'b' | null;
}

export interface Comparison {
	rows: ComparisonRow[];
	/** Whether both returned the same value; null when either has not finished. */
	sameResult: boolean | null;
}

function lower(a: number | undefined, b: number | undefined): 'a' | 'b' | null {
	if (a === undefined || b === undefined || a === b) return null;
	return a < b ? 'a' : 'b';
}

function show(value: number | undefined): string {
	if (value === undefined) return '-';
	return Number.isInteger(value) ? String(value) : value.toFixed(2);
}

/** Puts the cost of two runs side by side, e.g. two shortest-path algorithms on the same dataset. */
export function compareEntries(a: HistoryEntry, b: HistoryEntry): Comparison {
	const metrics: [string, keyof ExecutionStats][] = [
		['steps', 'steps'],
		['work units', 'workUnits'],
		['milliseconds', 'elapsedMs']
	];
	const rows = metrics.map(([label, key]) => {
		const x = a.stats?.[key];
		const y = b.stats?.[key];
		return { label, a: show(x), b: show(y), better: lower(x, y) };
	});
	const finished = a.status === 'done' && b.status === 'done';
	return {
		rows,
		sameResult: finished
			? JSON.stringify(a.resultSummary) === JSON.stringify(b.resultSummary)
			: null
	};
}
