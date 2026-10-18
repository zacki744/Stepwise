using Engine.Domain.Datasets;
using Engine.Domain.Tracing;

namespace Engine.Domain.Operations;

public sealed record TreePathResult(bool Found, int Depth, IReadOnlyList<int> Values, IReadOnlyList<int> Slots, bool Truncated);
public sealed record NodeHeightsPayload(int NodeIndex, int LeftHeight, int RightHeight);
public sealed record BalanceResult(bool Balanced, int Height, int? UnbalancedNode);
public sealed record TreeDiameterResult(int Edges, int? ApexNode);

/// <summary>
/// The route from the root to a value, following the search rules. Depth counts edges (root = 0). When the
/// value is absent, Found is false, Depth is -1 and the lists hold the route the search walked before it fell off.
/// </summary>
public sealed class TreePathOperation(int value) : IOperation<Tree>
{
    public OperationMetadata Metadata { get; } = new("tree-path", StateEffect.ProducesValue);

    public OperationExecutionResult Execute(Tree input, OperationContext context)
    {
        var trace = new TraceRecorder(context);
        var values = new List<int>();
        var slots = new List<int>();
        int length = 0;
        bool found = false;
        int? current = input.RootIndex;

        while (current is int node)
        {
            int nodeValue = input.GetValue(node);
            trace.Add(new DomainStepEvent("NodeCompared", $"Compared {value} with {nodeValue} at {node}",
                new NodeComparedPayload(node, nodeValue)));
            length++;
            if (values.Count < DatasetLimits.MaxReturnedItems) { values.Add(nodeValue); slots.Add(node); }

            if (nodeValue == value) { found = true; break; }
            current = value < nodeValue ? input.LeftChild(node) : input.RightChild(node);
        }

        if (!found) trace.Add(new DomainStepEvent("NotFound", $"{value} is not in the tree"));
        var result = new TreePathResult(found, found ? length - 1 : -1, values, slots, length > values.Count);
        return new OperationExecutionResult(true, null, result, trace, null);
    }
}

internal static class TreeHeights
{
    /// <summary>Slots in an order where every node comes after its children (reverse pre-order). Iterative.</summary>
    public static List<int> ChildrenFirst(Tree tree, OperationContext context)
    {
        var order = new List<int>();
        if (tree.RootIndex is not int root) return order;

        var stack = new Stack<int>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            context.Checkpoint(1);
            int node = stack.Pop();
            order.Add(node);
            if (tree.LeftChild(node) is int left) stack.Push(left);
            if (tree.RightChild(node) is int right) stack.Push(right);
        }
        order.Reverse();
        return order;
    }
}

/// <summary>
/// Height-balanced check: at every node the two subtrees' heights (in levels, an empty side is 0) differ by at most 1.
/// Nodes are measured bottom-up; UnbalancedNode is the first node found that breaks the rule.
/// </summary>
public sealed class TreeIsBalancedOperation : IOperation<Tree>
{
    public OperationMetadata Metadata { get; } = new("tree-is-balanced", StateEffect.ProducesValue);

    public OperationExecutionResult Execute(Tree input, OperationContext context)
    {
        var trace = new TraceRecorder(context);
        var height = new int[input.SlotCount];
        int? unbalanced = null;

        foreach (var node in TreeHeights.ChildrenFirst(input, context))
        {
            int left = input.LeftChild(node) is int l ? height[l] : 0;
            int right = input.RightChild(node) is int r ? height[r] : 0;
            height[node] = Math.Max(left, right) + 1;
            trace.Add(new DomainStepEvent("NodeMeasured", $"Node {node}: left {left}, right {right}",
                new NodeHeightsPayload(node, left, right)));
            if (unbalanced is null && Math.Abs(left - right) > 1) unbalanced = node;
        }

        int rootHeight = input.RootIndex is int root ? height[root] : 0;
        return new OperationExecutionResult(true, null, new BalanceResult(unbalanced is null, rootHeight, unbalanced), trace, null);
    }
}

/// <summary>
/// The longest path between any two nodes, counted in edges. ApexNode is the highest node on that path
/// (the first one found if several paths tie). An empty tree has diameter 0 and no apex.
/// </summary>
public sealed class TreeDiameterOperation : IOperation<Tree>
{
    public OperationMetadata Metadata { get; } = new("tree-diameter", StateEffect.ProducesValue);

    public OperationExecutionResult Execute(Tree input, OperationContext context)
    {
        var trace = new TraceRecorder(context);
        var height = new int[input.SlotCount];
        int best = 0;
        int? apex = null;

        foreach (var node in TreeHeights.ChildrenFirst(input, context))
        {
            int left = input.LeftChild(node) is int l ? height[l] : 0;
            int right = input.RightChild(node) is int r ? height[r] : 0;
            height[node] = Math.Max(left, right) + 1;
            trace.Add(new DomainStepEvent("NodeMeasured", $"Node {node}: left {left}, right {right}",
                new NodeHeightsPayload(node, left, right)));
            if (apex is null || left + right > best) { best = left + right; apex = node; }
        }

        return new OperationExecutionResult(true, null, new TreeDiameterResult(best, apex), trace, null);
    }
}
