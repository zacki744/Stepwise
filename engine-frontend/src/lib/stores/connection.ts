import { writable, type Writable } from 'svelte/store';
import type { ClientMessage, ServerMessage } from '../protocol/messages';
import { chunkMessage, needsChunking } from '../protocol/upload';
import { dataset } from './dataset';
import { confirmSession, discardSession, recordMessage } from './history';
import { handleRunMessage } from './playback';

export type ConnectionStatus = 'disconnected' | 'connecting' | 'connected';

export const connectionStatus: Writable<ConnectionStatus> = writable('disconnected');

// The single source of truth for the current session: everything that
// reads sessionId reacts automatically when a new session is created or
// rehydrated, without any component needing to track it manually.
export const sessionId: Writable<string | null> = writable(null);

// Every ServerMessage ever received, in order — this is the frontend's own
// append-only log, independent of the backend's trace/op-log. It's what
// the change-log UI (and eventually undo/redo) will read from.
export const messageLog: Writable<ServerMessage[]> = writable([]);

// The most recent message alone, for anything that only cares about "what
// just happened" rather than the full history (e.g. canvas draw calls).
export const latestMessage: Writable<ServerMessage | null> = writable(null);

let socket: WebSocket | null = null;

export function connect(url: string): void {
	if (socket) {
		socket.close();
	}

	connectionStatus.set('connecting');
	socket = new WebSocket(url);

	socket.onopen = () => {
		connectionStatus.set('connected');
	};

	socket.onclose = () => {
		connectionStatus.set('disconnected');
		sessionId.set(null);
		dataset.set(null);
		expectedStateChange.clear();
	};

	socket.onerror = () => {
		// The browser's WebSocket error event carries no useful detail by
		// design (security reasons) — onclose fires right after this with
		// whatever information is actually available, so there's nothing
		// meaningful to surface here beyond letting that handler run.
	};

	socket.onmessage = (event: MessageEvent<string>) => {
		const message = JSON.parse(event.data) as ServerMessage;
		if (message.type === 'error') {
			discardSession();
			statusMessage.set({ kind: 'error', text: `${message.code}: ${message.message}` });
		}
		if (message.type === 'operationFailed') {
			statusMessage.set({ kind: 'operation-failed', text: message.reason });
		}
		if (message.type === 'sessionReady') {
			confirmSession();
			sessionId.set(message.sessionId);
			statusMessage.set(null);
			requestState();
		}
		if (message.type === 'operationComplete') {
			statusMessage.set(null);
			if (message.finalState) dataset.set(message.finalState);
			else if (expectedStateChange.delete(message.requestId)) requestState();
		}
		if (message.type === 'state') {
			dataset.set(message.state);
		}
		handleRunMessage(message);
		recordMessage(message);
		messageLog.update((log) => [...log, message]);
		latestMessage.set(message);

		if (message.type === 'sessionReady') {
			sessionId.set(message.sessionId);
		}
	};
}

// Operations that change the dataset, by request id. Their result carries the new dataset when it is small;
// when it does not, the dataset is fetched with getState.
const expectedStateChange = new Set<string>();

/** Call before sending an operation that changes the dataset, so the picture is refreshed when it finishes. */
export function expectStateChange(requestId: string): void {
	expectedStateChange.add(requestId);
}

/** Asks the engine for the current dataset; the answer arrives as a `state` message. */
export function requestState(): void {
	send({ type: 'getState', requestId: crypto.randomUUID() });
}

export function send(message: ClientMessage): void {
	if (!socket || socket.readyState !== WebSocket.OPEN) {
		throw new Error('Cannot send: socket is not connected');
	}
	socket.send(JSON.stringify(message));
}

/** Like send(), but splits createSession/rehydrateSession messages that are too big for one frame. */
export function sendLarge(message: ClientMessage): void {
	if (!needsChunking(message)) {
		send(message);
		return;
	}
	for (const chunk of chunkMessage(message)) send(chunk);
}

export function disconnect(): void {
	socket?.close();
	socket = null;
}
export interface StatusMessage {
	kind: 'error' | 'operation-failed';
	text: string;
}

export const statusMessage: Writable<StatusMessage | null> = writable(null);
