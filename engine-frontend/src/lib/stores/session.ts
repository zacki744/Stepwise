import { writable } from 'svelte/store';
import type { DatasetType } from '../operations/descriptors';

/** Which dataset type the current session holds, so a graph operation is not sent to a matrix session. */
export const sessionDataset = writable<DatasetType | null>(null);
