import { get } from 'svelte/store';
import { parseSessionFile, serializeSession } from '../history/file';
import {
	addEntry,
	isBusy,
	newEntry,
	replayLog,
	startRecord,
	undoLast,
	type SessionRecord
} from '../history/log';
import { samplePayloads } from '../operations/initialPayloads';
import type { DatasetType, OperationDescriptor } from '../operations/descriptors';
import type { ClientMessage } from '../protocol/messages';
import { expectStateChange, send, sendLarge, statusMessage } from './connection';
import type { Edit } from '../editing/tools';
import { history, selectedEntry, stageSession } from './history';
import { beginRun } from './playback';
import { operationsState } from './operations';

/** Asks the engine for a session; the history is replaced when it confirms. */
function request(record: SessionRecord, message: ClientMessage): void {
	stageSession(record);
	sendLarge(message);
}

/** Starts a fresh session, on the sample dataset unless a payload is given (see importPayload). */
export function newSession(
	datasetType: DatasetType,
	initialPayload: unknown = samplePayloads[datasetType]
): void {
	request(startRecord(datasetType, initialPayload), {
		type: 'createSession',
		datasetType,
		initialPayload
	});
}

/** Sends an operation and records it in the history. Returns the request id. */
export function runOperation(
	operation: OperationDescriptor,
	options: Record<string, unknown>
): string {
	const requestId = crypto.randomUUID();
	statusMessage.set(null);
	beginRun(requestId, operation.id);
	history.update((record) =>
		record
			? addEntry(
					record,
					newEntry(requestId, operation.id, operation.label, options, operation.effect)
				)
			: record
	);
	selectedEntry.set(null);
	if (operation.effect && operation.effect !== 'readOnly' && operation.effect !== 'producesValue')
		expectStateChange(requestId);
	send({ type: 'executeOperation', requestId, operationId: operation.id, options });
	return requestId;
}

function rebuild(record: SessionRecord): void {
	request(record, {
		type: 'rehydrateSession',
		datasetType: record.datasetType,
		initialPayload: record.initialPayload,
		opLog: replayLog(record)
	});
}

export function canUndo(record: SessionRecord | null): boolean {
	return record !== null && !isBusy(record) && undoLast(record) !== null;
}

/** Takes back the last dataset-changing operation by rebuilding the session without it. */
export function undo(): void {
	const record = get(history);
	if (!record || isBusy(record)) return;
	const next = undoLast(record);
	if (!next) return;
	rebuild(next);
}

/** The session as the text of a file the user can save. null when there is no session. */
export function sessionFileText(): string | null {
	const record = get(history);
	return record ? serializeSession(record) : null;
}

/** Rebuilds a session from a saved file. Returns an error message, or null when it was sent. */
export function loadSessionText(text: string): string | null {
	const parsed = parseSessionFile(text);
	if (!parsed.ok) return parsed.error;
	const { file } = parsed;
	const known = get(operationsState).operations;
	let record = startRecord(file.datasetType, file.initialPayload);
	for (const [index, item] of file.opLog.entries()) {
		const operation = known.find((o) => o.id === item.operationId);
		record = addEntry(record, {
			...newEntry(
				`loaded-${index}`,
				item.operationId,
				operation?.label ?? item.operationId,
				item.options,
				operation?.effect ?? 'replacesState'
			),
			status: 'done'
		});
	}
	rebuild(record);
	return null;
}

/** Runs an edit made by pointing at the picture. false when the engine does not list the operation. */
export function runEdit(datasetType: DatasetType, edit: Edit): boolean {
	const operation = get(operationsState).operations.find(
		(o) => o.id === edit.operationId && o.datasetType === datasetType
	);
	if (!operation) return false;
	runOperation(operation, edit.options);
	return true;
}
