import { writable } from 'svelte/store';
import type { ServerMessage } from '../protocol/messages';
import { applyMessage, type SessionRecord } from '../history/log';

/** The current session's starting dataset and the operations run on it. null before the first session. */
export const history = writable<SessionRecord | null>(null);

/** The entry whose result is shown; null means the latest one. */
export const selectedEntry = writable<string | null>(null);

/** Feed every server message here; it finishes the entry of the run that ended. */
export function recordMessage(message: ServerMessage): void {
	history.update((record) => (record ? applyMessage(record, message) : record));
}
