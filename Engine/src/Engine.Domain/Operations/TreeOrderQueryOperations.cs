using Engine.Domain.Datasets;
using Engine.Domain.Tracing;

namespace Engine.Domain.Operations;

public enum TreeBoundKind { Floor, Ceiling, Predecessor, Successor }

public sealed record TreeBoundResult(bool Found, int? Value, int? NodeIndex, int Comparisons);
public sealed record NodeInRangePayload(int NodeIndex, int Value);
public sealed record RangeListResult(IReadOnlyList<int> Values, int TotalCount, bool Truncated);

/// <summary>
/// The neighbour of a value in sorted order, found by walking one search path (so O(height), and the value
/// does not have to be in the tree).
/// Floor = largest value ≤ v. Ceiling = smallest value ≥ v. Predecessor = largest value &lt; v. Successor = smallest value &gt; v.
/// Found=false means there is no such value (for example the ceiling of something above the maximum).
/// </summary>
public sealed class TreeBoundOperation : IOperation<Tree>
{
    private readonly int _value;
    private readonly TreeBoundKind _kind;

    public TreeBoundOperation(int value, TreeBoundKind kind)
    {
        if (!Enum.IsDefined(kind)) throw new ArgumentException($"Unknown bound '{kind}'");
        _value = value;
        _kind = kind;
        Metadata = new(IdOf(kind), StateEffect.ProducesValue);
    }

    public OperationMetadata Metadata { get; }

    public static string IdOf(TreeBoundKind kind) => kind switch
    {
        TreeBoundKind.Floor => "tree-floor",
        TreeBoundKind.Ceiling => "tree-ceiling",
        TreeBoundKind.Predecessor => "tree-predecessor",
        _ => "tree-successor"
    };

    public OperationExecutionResult Execute(Tree input, OperationContext context)
    {
        bool lower = _kind is TreeBoundKind.Floor or TreeBoundKind.Predecessor; // looking below the value?
        bool inclusive = _kind is TreeBoundKind.Floor or TreeBoundKind.Ceiling; // may the value itself count?

        var trace = new TraceRecorder(context);
        int comparisons = 0;
        int? best = null;
        int? current = input.RootIndex;

        while (current is int node)
        {
            comparisons++;
            int nodeValue = input.GetValue(node);
            trace.Add(new DomainStepEvent("NodeCompared", $"Compared {_value} with {nodeValue} at {node}",
                new NodeComparedPayload(node, nodeValue)));

            if (inclusive && nodeValue == _value) { best = node; break; }

            bool qualifies = lower ? nodeValue < _value : nodeValue > _value;
            if (qualifies) best = node;
            // A qualifying node is a candidate; a better one can only lie further towards the value.
            current = lower == qualifies ? input.RightChild(node) : input.LeftChild(node);
        }

        if (best is not int found)
        {
            trace.Add(new DomainStepEvent("NoBound", $"No value in the tree satisfies {Metadata.OperationId} of {_value}"));
            return new OperationExecutionResult(true, null, new TreeBoundResult(false, null, null, comparisons), trace, null);
        }

        return new OperationExecutionResult(true, null,
            new TreeBoundResult(true, input.GetValue(found), found, comparisons), trace, null);
    }
}

/// <summary>
/// Walks only the part of the tree that can hold values in [low, high], in ascending order. Everything
/// to the left of a node is strictly smaller and everything to the right is at least as large, so whole
/// subtrees are skipped. Iterative, and charges the budget once per step.
/// </summary>
internal static class TreeRange
{
    public static IEnumerable<int> Slots(Tree tree, long low, long high, OperationContext context)
    {
        var stack = new Stack<int>();
        int? current = tree.RootIndex;

        while (current is not null || stack.Count > 0)
        {
            context.Checkpoint(1);
            if (current is int node)
            {
                if (tree.GetValue(node) < low) current = tree.RightChild(node); // node and its left subtree are too small
                else { stack.Push(node); current = tree.LeftChild(node); }
            }
            else
            {
                int next = stack.Pop();
                if (tree.GetValue(next) > high) yield break; // ascending order: nothing later can be in range
                yield return next;
                current = tree.RightChild(next);
            }
        }
    }
}

/// <summary>How many values lie in [low, high] (both ends included, duplicates counted).</summary>
public sealed class TreeRangeCountOperation : IOperation<Tree>
{
    private readonly int _low, _high;

    public TreeRangeCountOperation(int low, int high)
    {
        if (low > high) throw new ArgumentException($"low must not exceed high (got {low} > {high})");
        _low = low;
        _high = high;
    }

    public OperationMetadata Metadata { get; } = new("tree-range-count", StateEffect.ProducesValue);

    public OperationExecutionResult Execute(Tree input, OperationContext context)
    {
        var trace = new TraceRecorder(context);
        int count = 0;
        foreach (var slot in TreeRange.Slots(input, _low, _high, context))
        {
            count++;
            int value = input.GetValue(slot);
            trace.Add(new DomainStepEvent("NodeInRange", $"{value} is in [{_low}, {_high}]", new NodeInRangePayload(slot, value)));
        }
        return new OperationExecutionResult(true, null, count, trace, null);
    }
}

/// <summary>The values in [low, high] in ascending order, capped at DatasetLimits.MaxReturnedItems (TotalCount is still exact).</summary>
public sealed class TreeRangeListOperation : IOperation<Tree>
{
    private readonly int _low, _high;

    public TreeRangeListOperation(int low, int high)
    {
        if (low > high) throw new ArgumentException($"low must not exceed high (got {low} > {high})");
        _low = low;
        _high = high;
    }

    public OperationMetadata Metadata { get; } = new("tree-range-list", StateEffect.ProducesValue);

    public OperationExecutionResult Execute(Tree input, OperationContext context)
    {
        var trace = new TraceRecorder(context);
        var values = new List<int>();
        int total = 0;
        foreach (var slot in TreeRange.Slots(input, _low, _high, context))
        {
            total++;
            int value = input.GetValue(slot);
            if (values.Count < DatasetLimits.MaxReturnedItems) values.Add(value);
            trace.Add(new DomainStepEvent("NodeInRange", $"{value} is in [{_low}, {_high}]", new NodeInRangePayload(slot, value)));
        }
        return new OperationExecutionResult(true, null, new RangeListResult(values, total, total > values.Count), trace, null);
    }
}

/// <summary>Rank: how many values are strictly smaller than the given one (the value does not have to be in the tree).</summary>
public sealed class TreeRankOperation(int value) : IOperation<Tree>
{
    public OperationMetadata Metadata { get; } = new("tree-rank", StateEffect.ProducesValue);

    public OperationExecutionResult Execute(Tree input, OperationContext context)
    {
        var trace = new TraceRecorder(context);
        int smaller = 0;
        foreach (var slot in TreeRange.Slots(input, long.MinValue, (long)value - 1, context))
        {
            smaller++;
            int v = input.GetValue(slot);
            trace.Add(new DomainStepEvent("NodeInRange", $"{v} is smaller than {value}", new NodeInRangePayload(slot, v)));
        }
        return new OperationExecutionResult(true, null, smaller, trace, null);
    }
}
