using Engine.Domain.Datasets;
using Engine.Domain.Tracing;

namespace Engine.Domain.Operations;

public sealed record CommonNeighborPayload(int Node);
public sealed record CommonNeighborsResult(IReadOnlyList<int> Common, int UnionSize, double Jaccard, bool Truncated);
public sealed record NeighborhoodNodePayload(int Node, int Hops);
public sealed record NeighborhoodResult(IReadOnlyList<int> Nodes, int Count, bool Truncated);
public sealed record EulerOddNodePayload(int Node, int Degree);
public sealed record EulerCheckResult(
    bool HasCircuit, bool HasPath, bool ConnectedIgnoringIsolated, int OddNodeCount, IReadOnlyList<int> OddNodes, bool Truncated);

/// <summary>
/// Nodes that both a and b are joined to (undirected structure; parallel edges, direction and self-loops ignored).
/// UnionSize counts the distinct neighbours of either node; Jaccard = common / union (0 when both have none).
/// </summary>
public sealed class CommonNeighborsOperation(int a, int b) : IOperation<Graph>
{
    public OperationMetadata Metadata { get; } = new("common-neighbors", StateEffect.ProducesValue);

    public OperationExecutionResult Execute(Graph input, OperationContext context)
    {
        input.EnsureNode(a, nameof(a));
        input.EnsureNode(b, nameof(b));
        var adjacency = SimpleAdjacency.Build(input, context);
        var left = adjacency[a];
        var right = adjacency[b];
        context.Checkpoint(left.Length + (long)right.Length);

        var trace = new TraceRecorder(context);
        var common = new List<int>();
        int i = 0, j = 0, union = 0;
        while (i < left.Length || j < right.Length)
        {
            union++;
            if (j == right.Length || (i < left.Length && left[i] < right[j])) i++;
            else if (i == left.Length || right[j] < left[i]) j++;
            else
            {
                common.Add(left[i]);
                trace.Add(new DomainStepEvent("CommonNeighborFound", $"{left[i]} is next to both {a} and {b}",
                    new CommonNeighborPayload(left[i])));
                i++; j++;
            }
        }

        int listed = Math.Min(common.Count, DatasetLimits.MaxReturnedItems);
        double jaccard = union == 0 ? 0 : (double)common.Count / union;
        return new OperationExecutionResult(true, null,
            new CommonNeighborsResult(common.Take(listed).ToArray(), union, jaccard, common.Count > listed), trace, null);
    }
}

/// <summary>
/// Every node within `hops` edges of `start`, following edges as stored (so on a one-way graph this is the set the
/// start can reach in that many steps). Listed in breadth-first order, the start first. hops = 0 gives just the start.
/// </summary>
public sealed class KHopNeighborhoodOperation(int start, int hops) : IOperation<Graph>
{
    public OperationMetadata Metadata { get; } = new("k-hop-neighborhood", StateEffect.ProducesValue);

    public OperationExecutionResult Execute(Graph input, OperationContext context)
    {
        input.EnsureNode(start, nameof(start));
        if (hops < 0) throw new ArgumentOutOfRangeException(nameof(hops), "hops cannot be negative");
        context.Checkpoint(input.NodeCount + (long)input.EdgeCount);

        var trace = new TraceRecorder(context);
        var distance = new int[input.NodeCount];
        Array.Fill(distance, -1);
        var order = new List<int> { start };
        distance[start] = 0;
        trace.Add(new DomainStepEvent("NeighborhoodNode", $"{start} is the start", new NeighborhoodNodePayload(start, 0)));

        for (int head = 0; head < order.Count; head++)
        {
            int u = order[head];
            if (distance[u] == hops) continue;
            for (int i = 0; i < input.Degree(u); i++)
            {
                int v = input.NeighborAt(u, i);
                if (distance[v] != -1) continue;
                distance[v] = distance[u] + 1;
                order.Add(v);
                trace.Add(new DomainStepEvent("NeighborhoodNode", $"{v} is {distance[v]} hop(s) away",
                    new NeighborhoodNodePayload(v, distance[v])));
            }
        }

        int listed = Math.Min(order.Count, DatasetLimits.MaxReturnedItems);
        return new OperationExecutionResult(true, null,
            new NeighborhoodResult(order.Take(listed).ToArray(), order.Count, order.Count > listed), trace, null);
    }
}

/// <summary>
/// Does an Eulerian circuit (walk every connection once and return) or path (walk every connection once) exist?
/// On the undirected structure with parallel edges, direction and self-loops ignored: a circuit needs every degree
/// even, a path needs zero or two odd degrees, and in both the nodes that have connections must be joined together.
/// A graph with no connections counts as having both. OddNodes lists the nodes of odd degree.
/// </summary>
public sealed class EulerCheckOperation : IOperation<Graph>
{
    public OperationMetadata Metadata { get; } = new("euler-check", StateEffect.ProducesValue);

    public OperationExecutionResult Execute(Graph input, OperationContext context)
    {
        var adjacency = SimpleAdjacency.Build(input, context);
        int n = input.NodeCount;
        context.Checkpoint(n + (long)input.EdgeCount);

        var trace = new TraceRecorder(context);
        var odd = new List<int>();
        int firstWithEdges = -1, withEdges = 0;
        for (int u = 0; u < n; u++)
        {
            int degree = adjacency[u].Length;
            if (degree > 0) { withEdges++; if (firstWithEdges < 0) firstWithEdges = u; }
            if (degree % 2 == 1)
            {
                odd.Add(u);
                trace.Add(new DomainStepEvent("OddDegreeNode", $"{u} has odd degree {degree}", new EulerOddNodePayload(u, degree)));
            }
        }

        bool connected = true;
        if (firstWithEdges >= 0)
        {
            var seen = new bool[n];
            var stack = new Stack<int>();
            seen[firstWithEdges] = true;
            stack.Push(firstWithEdges);
            int reached = 1;
            while (stack.Count > 0)
            {
                int u = stack.Pop();
                foreach (int v in adjacency[u])
                    if (!seen[v]) { seen[v] = true; reached++; stack.Push(v); }
            }
            connected = reached == withEdges;
        }

        int listed = Math.Min(odd.Count, DatasetLimits.MaxReturnedItems);
        var result = new EulerCheckResult(connected && odd.Count == 0, connected && (odd.Count == 0 || odd.Count == 2),
            connected, odd.Count, odd.Take(listed).ToArray(), odd.Count > listed);
        return new OperationExecutionResult(true, null, result, trace, null);
    }
}
