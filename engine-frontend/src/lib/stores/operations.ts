import { writable } from 'svelte/store';
import { fetchOperations, type OperationDescriptor } from '../operations/descriptors';

export type OperationsState =
	| { status: 'idle' | 'loading'; operations: OperationDescriptor[] }
	| { status: 'ready'; operations: OperationDescriptor[] }
	| { status: 'error'; operations: OperationDescriptor[]; error: string };

export const operationsState = writable<OperationsState>({ status: 'idle', operations: [] });

let latest = 0;

/** Loads the descriptors from GET /operations. A newer call wins if two overlap. */
export async function loadOperations(httpBase: string): Promise<void> {
	const ticket = ++latest;
	operationsState.update((s) => ({ status: 'loading', operations: s.operations }));
	try {
		const operations = await fetchOperations(httpBase);
		if (ticket === latest) operationsState.set({ status: 'ready', operations });
	} catch (error) {
		if (ticket === latest)
			operationsState.update((s) => ({
				status: 'error',
				operations: s.operations,
				error: error instanceof Error ? error.message : String(error)
			}));
	}
}
