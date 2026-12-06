import { writable } from 'svelte/store';

export type Theme = 'light' | 'dark';

const KEY = 'stepwise.theme';
const COLORS: Record<Theme, string> = { light: '#f4ebe0', dark: '#1c1a17' };

export const theme = writable<Theme>('light');

function apply(value: Theme): void {
	document.documentElement.dataset.theme = value;
	document.querySelector('meta[name="theme-color"]')?.setAttribute('content', COLORS[value]);
}

/** Call once on mount: saved choice first, then the operating system's preference. */
export function initTheme(): void {
	let saved: string | null = null;
	try {
		saved = localStorage.getItem(KEY);
	} catch {
		// ignore
	}
	const value: Theme =
		saved === 'dark' || saved === 'light'
			? saved
			: window.matchMedia('(prefers-color-scheme: dark)').matches
				? 'dark'
				: 'light';
	theme.set(value);
	apply(value);
}

export function toggleTheme(): void {
	theme.update((current) => {
		const next: Theme = current === 'dark' ? 'light' : 'dark';
		apply(next);
		try {
			localStorage.setItem(KEY, next);
		} catch {
			// ignore
		}
		return next;
	});
}
