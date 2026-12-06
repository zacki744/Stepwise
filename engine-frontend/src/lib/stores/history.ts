import { writable } from 'svelte/store';
import type { ServerMessage } from '../protocol/messages';
import { applyMessage, type SessionRecord } from '../history/log';
import { clearRun } from './playback';
import { sessionDataset } from './session';

/** The current session's starting dataset and the operations run on it. null before the first session. */
export const history = writable<SessionRecord | null>(null);

/** The entry whose result is shown; null means the latest one. */
export const selectedEntry = writable<string | null>(null);

/** Feed every server message here; it finishes the entry of the run that ended. */
export function recordMessage(message: ServerMessage): void {
	history.update((record) => (record ? applyMessage(record, message) : record));
}

// A session that was asked for (new, rebuilt or loaded) replaces the history only once the engine says it is
// ready. If the engine refuses it, for example because pasted text has a mistake, the old session carries on.
let pending: SessionRecord | null = null;

/** Remembers the record of the session that has been requested. */
export function stageSession(record: SessionRecord): void {
	pending = record;
}

/** The engine confirmed the session: its record becomes the history. */
export function confirmSession(): void {
	if (!pending) return;
	history.set(pending);
	selectedEntry.set(null);
	sessionDataset.set(pending.datasetType);
	clearRun();
	pending = null;
}

/** The engine refused the session. */
export function discardSession(): void {
	pending = null;
}
