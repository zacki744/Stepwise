import type { OperationDescriptor } from './descriptors';

/** Every word in the query must appear in the operation's id, label, category or description. */
export function matchesQuery(operation: OperationDescriptor, query: string): boolean {
	const words = query.toLowerCase().split(/\s+/).filter(Boolean);
	if (words.length === 0) return true;
	const haystack =
		`${operation.id} ${operation.label} ${operation.category} ${operation.description}`.toLowerCase();
	return words.every((word) => haystack.includes(word));
}
