import type { OperationDescriptor, OptionDescriptor } from '../operations/descriptors';
import type { RawValues } from './optionValues';

/** What a click on the picture can supply: a graph node, a row and a column, or the value of a tree node. */
export interface Pick {
	node?: number;
	row?: number;
	column?: number;
	value?: number;
}

type PickKind = 'node' | 'row' | 'column';
const PICKABLE: readonly string[] = ['node', 'row', 'column'];

export function pickableOptions(operation: OperationDescriptor): OptionDescriptor[] {
	return operation.options.filter((option) => PICKABLE.includes(option.kind));
}

function component(pick: Pick, kind: string): number | undefined {
	return pick[kind as PickKind];
}

function complementary(a: string, b: string): boolean {
	return (a === 'row' && b === 'column') || (a === 'column' && b === 'row');
}

/**
 * Fills the form from a click on the picture. The active option takes the matching part of the click. A cell click
 * carries both a row and a column, so an option of the other kind right after it is filled too. The next
 * option then becomes active, so two clicks fill two nodes. Returns the same values when nothing matches.
 */
export function applyPick(
	operation: OperationDescriptor,
	values: RawValues,
	activeName: string | null,
	pick: Pick
): { values: RawValues; active: string | null } {
	const pickables = pickableOptions(operation);
	let index = pickables.findIndex((option) => option.name === activeName);
	if (index === -1)
		index = pickables.findIndex((option) => component(pick, option.kind) !== undefined);
	if (index === -1) return { values, active: activeName };

	const first = pickables[index];
	const firstValue = component(pick, first.kind);
	if (firstValue === undefined) return { values, active: activeName };

	const next = { ...values, [first.name]: String(firstValue) };
	let last = index;

	const following = pickables[index + 1];
	if (following && complementary(first.kind, following.kind)) {
		const followingValue = component(pick, following.kind);
		if (followingValue !== undefined) {
			next[following.name] = String(followingValue);
			last = index + 1;
		}
	}

	const advance = pickables[last + 1];
	return { values: next, active: (advance ?? pickables[last]).name };
}
