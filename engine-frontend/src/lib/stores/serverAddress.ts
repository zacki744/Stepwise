import { writable } from 'svelte/store';
import { DEFAULT_SERVER } from '../config';

const KEY = 'stepwise.server';

function initial(): string {
	try {
		return localStorage.getItem(KEY) || DEFAULT_SERVER;
	} catch {
		return DEFAULT_SERVER;
	}
}

/** HTTP base of the engine, e.g. http://localhost:5053. The WebSocket URL is derived from it. */
export const serverBase = writable<string>(
	typeof localStorage === 'undefined' ? DEFAULT_SERVER : initial()
);

serverBase.subscribe((value) => {
	try {
		localStorage.setItem(KEY, value);
	} catch {
		// private mode or storage disabled: the setting just won't persist
	}
});
