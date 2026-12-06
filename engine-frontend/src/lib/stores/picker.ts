import { writable } from 'svelte/store';
import type { Pick } from '../forms/pick';

/**
 * Who receives clicks on the picture. The open operation form sets this while it is on screen; the views call
 * it with a node or a cell, so clicking the picture fills in a node, row or column option.
 */
export const pickHandler = writable<((pick: Pick) => void) | null>(null);

/** The option the next click would fill, so the picture can say so. */
export const pickTarget = writable<{ label: string; kind: string } | null>(null);
