import type { OperationDescriptor, OptionDescriptor } from '../operations/descriptors';

/** One row of an `itemList` option, kept as text while the user types. */
export interface RawItem {
	id: string;
	width: string;
	height: string;
}

/** What the form holds for one option: text for most kinds, a boolean for `bool`, rows for `itemList`. */
export type RawValue = string | boolean | RawItem[];
export type RawValues = Record<string, RawValue>;

export type BuildResult =
	{ ok: true; options: Record<string, unknown> } | { ok: false; errors: Record<string, string> };

const INT32_MIN = -2_147_483_648;
const INT32_MAX = 2_147_483_647;

function isRecord(value: unknown): value is Record<string, unknown> {
	return typeof value === 'object' && value !== null && !Array.isArray(value);
}

function toRaw(option: OptionDescriptor, value: unknown): RawValue {
	if (option.kind === 'bool') return value === true;
	if (option.kind === 'itemList') {
		if (!Array.isArray(value)) return [];
		return value.map((entry) => {
			const item = isRecord(entry) ? entry : {};
			return {
				id: String(item.id ?? ''),
				width: String(item.width ?? ''),
				height: String(item.height ?? '')
			};
		});
	}
	if (option.kind === 'nodeList') return Array.isArray(value) ? value.join(', ') : '';
	if (value === null || value === undefined) return '';
	return String(value);
}

/**
 * The starting values of a form: the example option when there is one (it is a complete valid set), else the
 * option's default, else empty.
 */
export function initialValues(operation: OperationDescriptor): RawValues {
	const values: RawValues = {};
	for (const option of operation.options) {
		const fromExample = operation.exampleOptions?.[option.name];
		const source = fromExample !== undefined && fromExample !== null ? fromExample : option.default;
		values[option.name] = toRaw(option, source);
	}
	return values;
}

function parseInteger(text: string, min: number, max: number): number | string {
	if (!/^[+-]?\d+$/.test(text)) return 'must be a whole number';
	const value = Number(text);
	if (!Number.isSafeInteger(value) || value < min || value > max)
		return `must be between ${min} and ${max}`;
	return value;
}

function parseOne(
	option: OptionDescriptor,
	raw: RawValue
): { value?: unknown; skip?: true; error?: string } {
	if (option.kind === 'bool') return { value: raw === true };

	if (option.kind === 'itemList') {
		const rows = Array.isArray(raw) ? raw : [];
		if (rows.length === 0)
			return option.required ? { error: 'add at least one item' } : { skip: true };
		const items: { id: number; width: number; height: number }[] = [];
		for (const [index, row] of rows.entries()) {
			const id = parseInteger(row.id.trim(), INT32_MIN, INT32_MAX);
			const width = parseInteger(row.width.trim(), 1, INT32_MAX);
			const height = parseInteger(row.height.trim(), 1, INT32_MAX);
			if (typeof id === 'string') return { error: `item ${index + 1}: id ${id}` };
			if (typeof width === 'string') return { error: `item ${index + 1}: width ${width}` };
			if (typeof height === 'string') return { error: `item ${index + 1}: height ${height}` };
			items.push({ id, width, height });
		}
		return { value: items };
	}

	const text = typeof raw === 'string' ? raw.trim() : '';
	if (text === '') return option.required ? { error: 'required' } : { skip: true };

	switch (option.kind) {
		case 'int':
		case 'seed': {
			const parsed = parseInteger(text, INT32_MIN, INT32_MAX);
			return typeof parsed === 'string' ? { error: parsed } : { value: parsed };
		}
		case 'row':
		case 'column':
		case 'node': {
			const parsed = parseInteger(text, 0, INT32_MAX);
			return typeof parsed === 'string' ? { error: parsed } : { value: parsed };
		}
		case 'number': {
			const value = Number(text);
			return Number.isFinite(value) ? { value } : { error: 'must be a number' };
		}
		case 'choice':
			return option.choices?.includes(text)
				? { value: text }
				: { error: `must be one of ${option.choices?.join(', ')}` };
		case 'nodeList': {
			const nodes: number[] = [];
			for (const part of text.split(/[\s,]+/).filter(Boolean)) {
				const parsed = parseInteger(part, 0, INT32_MAX);
				if (typeof parsed === 'string') return { error: `"${part}" ${parsed}` };
				nodes.push(parsed);
			}
			return { value: nodes };
		}
		default:
			return { error: `unsupported option kind "${option.kind}"` };
	}
}

/**
 * Turns the form's text into the options object the engine expects, or says what is wrong with which option.
 * Empty optional options are left out so the engine's own default applies.
 */
export function buildOptions(operation: OperationDescriptor, values: RawValues): BuildResult {
	const options: Record<string, unknown> = {};
	const errors: Record<string, string> = {};
	for (const option of operation.options) {
		const result = parseOne(option, values[option.name] ?? '');
		if (result.error) errors[option.name] = result.error;
		else if (!result.skip) options[option.name] = result.value;
	}
	return Object.keys(errors).length > 0 ? { ok: false, errors } : { ok: true, options };
}
