import { derived, get, writable } from 'svelte/store';
import type { Pick } from '../forms/pick';

/**
 * Who receives clicks on the picture. The open operation form sets this while it is on screen; the views call
 * it with a node or a cell, so clicking the picture fills in a node, row or column option.
 */
export const pickHandler = writable<((pick: Pick) => void) | null>(null);

/** The option the next click would fill, so the picture can say so. */
export const pickTarget = writable<{ label: string; kind: string } | null>(null);

/** Set while an edit tool is on; it gets the clicks instead of the form. */
export const editHandler = writable<((pick: Pick) => void) | null>(null);

/** True when a click on the picture does something, so the views show a crosshair. */
export const pickActive = derived([pickHandler, editHandler], ([pickForm, edit]) =>
	Boolean(pickForm || edit)
);

/** What the views call on a click: the edit tool when one is on, otherwise the open form. */
export function routePick(pick: Pick): void {
	(get(editHandler) ?? get(pickHandler))?.(pick);
}
