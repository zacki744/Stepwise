import type { Shape } from '../operations/descriptors';

/** What the result panel draws. Anything the matchers do not recognise ends up as `json`. */
export type ResultDisplay =
	| { kind: 'none' }
	| { kind: 'scalar'; text: string }
	| { kind: 'list'; items: string[]; total: number }
	| { kind: 'fields'; entries: [string, string][] }
	| { kind: 'table'; columns: string[]; rows: string[][]; total: number }
	| { kind: 'json'; text: string; truncated: boolean };

export const MAX_ROWS = 200;
export const MAX_COLUMNS = 12;
export const MAX_JSON_CHARS = 20_000;

type Scalar = string | number | boolean | null;

function isScalar(value: unknown): value is Scalar {
	return (
		value === null ||
		typeof value === 'string' ||
		typeof value === 'number' ||
		typeof value === 'boolean'
	);
}

function isRecord(value: unknown): value is Record<string, unknown> {
	return typeof value === 'object' && value !== null && !Array.isArray(value);
}

export function formatScalar(value: Scalar): string {
	if (value === null) return 'none';
	if (typeof value === 'number' && !Number.isInteger(value))
		return String(Number(value.toFixed(6)));
	return String(value);
}

type Matcher = (value: unknown, shape: Shape | null) => ResultDisplay | null;

const scalar: Matcher = (value) =>
	isScalar(value) ? { kind: 'scalar', text: formatScalar(value) } : null;

const scalarList: Matcher = (value) => {
	if (!Array.isArray(value) || !value.every(isScalar)) return null;
	return { kind: 'list', items: value.slice(0, MAX_ROWS).map(formatScalar), total: value.length };
};

const fields: Matcher = (value) => {
	if (!isRecord(value)) return null;
	const entries = Object.entries(value);
	if (entries.length === 0 || !entries.every(([, v]) => isScalar(v))) return null;
	return { kind: 'fields', entries: entries.map(([k, v]) => [k, formatScalar(v as Scalar)]) };
};

/** A list of objects with scalar fields. The shape, when there is one, decides the column order. */
const objectTable: Matcher = (value, shape) => {
	if (!Array.isArray(value) || value.length === 0 || !value.every(isRecord)) return null;
	const names: string[] = [];
	for (const field of shape?.item?.fields ?? []) if (field.name) names.push(field.name);
	for (const row of value)
		for (const key of Object.keys(row)) if (!names.includes(key)) names.push(key);
	if (names.length === 0 || names.length > MAX_COLUMNS) return null;
	if (!value.every((row) => Object.values(row).every(isScalar))) return null;
	return {
		kind: 'table',
		columns: names,
		rows: value
			.slice(0, MAX_ROWS)
			.map((row) => names.map((name) => (name in row ? formatScalar(row[name] as Scalar) : ''))),
		total: value.length
	};
};

/** A list of lists of scalars, such as paths or components, one row each. */
const nestedTable: Matcher = (value) => {
	if (!Array.isArray(value) || value.length === 0) return null;
	if (!value.every((row) => Array.isArray(row) && row.every(isScalar))) return null;
	const width = Math.max(...value.map((row: unknown[]) => row.length));
	if (width === 0 || width > MAX_COLUMNS) return null;
	return {
		kind: 'table',
		columns: Array.from({ length: width }, (_, i) => String(i + 1)),
		rows: value.slice(0, MAX_ROWS).map((row: Scalar[]) => row.map(formatScalar)),
		total: value.length
	};
};

/** Tried in order; the first that recognises the value wins. Add a matcher here to give a result its own look. */
export const matchers: Matcher[] = [scalar, scalarList, fields, objectTable, nestedTable];

function asJson(value: unknown): ResultDisplay {
	const text = JSON.stringify(value, null, 2) ?? String(value);
	return text.length > MAX_JSON_CHARS
		? { kind: 'json', text: text.slice(0, MAX_JSON_CHARS), truncated: true }
		: { kind: 'json', text, truncated: false };
}

export function describeResult(value: unknown, shape: Shape | null): ResultDisplay {
	if (value === null || value === undefined) return { kind: 'none' };
	for (const matcher of matchers) {
		const display = matcher(value, shape);
		if (display) return display;
	}
	return asJson(value);
}
