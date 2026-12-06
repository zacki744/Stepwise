import type { DatasetType } from '../operations/descriptors';
import type { LoggedOperationDto } from '../protocol/messages';
import { replayLog, type SessionRecord } from './log';

export const FILE_FORMAT = 'stepwise-session';
export const FILE_VERSION = 1;

const DATASET_TYPES: DatasetType[] = ['matrix', 'graph', 'tree'];

export interface SessionFile {
	format: typeof FILE_FORMAT;
	version: typeof FILE_VERSION;
	datasetType: DatasetType;
	initialPayload: unknown;
	opLog: LoggedOperationDto[];
}

/** The session as a file the user can keep: its starting dataset and the operations that changed it. */
export function serializeSession(record: SessionRecord): string {
	const file: SessionFile = {
		format: FILE_FORMAT,
		version: FILE_VERSION,
		datasetType: record.datasetType,
		initialPayload: record.initialPayload,
		opLog: replayLog(record)
	};
	return JSON.stringify(file, null, 2);
}

export type ParsedSession = { ok: true; file: SessionFile } | { ok: false; error: string };

function isRecord(value: unknown): value is Record<string, unknown> {
	return typeof value === 'object' && value !== null && !Array.isArray(value);
}

/** Checks a file the user picked. Nothing from it is sent to the engine unless it passes. */
export function parseSessionFile(text: string): ParsedSession {
	let data: unknown;
	try {
		data = JSON.parse(text);
	} catch {
		return { ok: false, error: 'This is not a JSON file.' };
	}
	if (!isRecord(data) || data.format !== FILE_FORMAT)
		return { ok: false, error: 'This is not a Stepwise session file.' };
	if (data.version !== FILE_VERSION)
		return { ok: false, error: `Unsupported session file version: ${String(data.version)}.` };
	if (!DATASET_TYPES.includes(data.datasetType as DatasetType))
		return { ok: false, error: 'The file names a dataset type this app does not know.' };
	if (!isRecord(data.initialPayload))
		return { ok: false, error: 'The file has no starting dataset.' };
	if (!Array.isArray(data.opLog)) return { ok: false, error: 'The file has no operation log.' };

	const opLog: LoggedOperationDto[] = [];
	for (const [index, item] of data.opLog.entries()) {
		if (!isRecord(item) || typeof item.operationId !== 'string' || !isRecord(item.options))
			return { ok: false, error: `Operation ${index + 1} in the log is malformed.` };
		opLog.push({ operationId: item.operationId, options: item.options });
	}

	return {
		ok: true,
		file: {
			format: FILE_FORMAT,
			version: FILE_VERSION,
			datasetType: data.datasetType as DatasetType,
			initialPayload: data.initialPayload,
			opLog
		}
	};
}
