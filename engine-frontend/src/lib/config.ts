/** Where the engine runs during development. The server box in the drawer overrides it and remembers it. */
export const DEFAULT_SERVER = 'http://localhost:5053';

export function toSocketUrl(httpBase: string): string {
	const url = new URL(httpBase);
	url.protocol = url.protocol === 'https:' ? 'wss:' : 'ws:';
	url.pathname = '/session';
	url.search = '';
	url.hash = '';
	return url.toString();
}
