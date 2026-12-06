import { writable } from 'svelte/store';
import type { DatasetSnapshot } from '../render/snapshots';

/**
 * The session's current dataset as the engine last reported it (a `state` message, or the finalState of an
 * operation). null when there is no session or it has not been fetched yet.
 */
export const dataset = writable<DatasetSnapshot | null>(null);
