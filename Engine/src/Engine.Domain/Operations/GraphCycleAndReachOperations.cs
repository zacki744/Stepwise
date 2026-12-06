using Engine.Domain.Datasets;
using Engine.Domain.Tracing;

namespace Engine.Domain.Operations;

public sealed record GirthCyclePayload(IReadOnlyList<int> Nodes);
public sealed record GirthResult(bool HasCycle, int? Girth, IReadOnlyList<int> Cycle);
public sealed record SourceClosedPayload(int Node, int Reachable);
public sealed record ClosureResult(int EdgesBefore, int EdgesAfter, int EdgesAdded);

/// <summary>
/// Length of the shortest cycle (the girth) on the undirected structure, with one such cycle listed in order.
/// Parallel edges, both stored directions of one connection and self-loops are ignored, so the smallest possible
/// answer is 3. A breadth-first search from every node, stopped as soon as it cannot beat the best cycle so far:
/// O(V x (V + E)) in the worst case.
/// </summary>
public sealed class GirthOperation : IOperation<Graph>
{
    public OperationMetadata Metadata { get; } = new("girth", StateEffect.ProducesValue);

    public OperationExecutionResult Execute(Graph input, OperationContext context)
    {
        var adjacency = SimpleAdjacency.Build(input, context);
        int n = input.NodeCount;
        context.Checkpoint(n * ((long)n + input.EdgeCount));

        var distance = new int[n];
        var parent = new int[n];
        var queue = new int[n];
        int best = int.MaxValue;
        List<int> bestCycle = [];

        for (int root = 0; root < n; root++)
        {
            Array.Fill(distance, -1);
            int head = 0, tail = 0;
            distance[root] = 0;
            parent[root] = -1;
            queue[tail++] = root;

            while (head < tail)
            {
                int u = queue[head++];
                if (2L * distance[u] >= best) break; // no cycle closed from here on can be shorter
                foreach (int v in adjacency[u])
                {
                    if (distance[v] == -1)
                    {
                        distance[v] = distance[u] + 1;
                        parent[v] = u;
                        queue[tail++] = v;
                    }
                    else if (v != parent[u])
                    {
                        int length = distance[u] + distance[v] + 1;
                        if (length >= best) continue;
                        best = length;
                        var cycle = new List<int>();
                        for (int x = u; x != -1; x = parent[x]) cycle.Add(x);
                        var back = new List<int>();
                        for (int x = v; x != root; x = parent[x]) back.Add(x);
                        back.Reverse();
                        cycle.AddRange(back);
                        bestCycle = cycle;
                    }
                }
            }
        }

        var trace = new TraceRecorder(context);
        if (best == int.MaxValue)
        {
            trace.Add(new DomainStepEvent("NoCycle", "The graph has no cycle"));
            return new OperationExecutionResult(true, null, new GirthResult(false, null, []), trace, null);
        }

        trace.Add(new DomainStepEvent("ShortestCycleFound", $"Shortest cycle has {best} nodes", new GirthCyclePayload(bestCycle)));
        return new OperationExecutionResult(true, null, new GirthResult(true, best, bestCycle), trace, null);
    }
}

/// <summary>
/// Replaces the graph with its transitive closure: an edge u -> v (weight 1) for every v that u can reach by
/// following one or more edges as stored. A node on a cycle therefore gets a self-loop. The original weights are not
/// kept. Fails if the closure would have more than DatasetLimits.MaxEdges edges. A breadth-first search per node.
/// </summary>
public sealed class TransitiveClosureOperation : IOperation<Graph>
{
    public OperationMetadata Metadata { get; } = new("transitive-closure", StateEffect.ReplacesStateAndProducesValue);

    public OperationExecutionResult Execute(Graph input, OperationContext context)
    {
        int n = input.NodeCount;
        context.Checkpoint(n * ((long)n + input.EdgeCount));

        var trace = new TraceRecorder(context);
        var edges = new List<(int From, int To, double Weight)>();
        var stamp = new int[n];
        var queue = new int[n];

        for (int source = 0; source < n; source++)
        {
            int mark = source + 1;
            int head = 0, tail = 0;
            int before = edges.Count;
            for (int i = 0; i < input.Degree(source); i++)
            {
                int v = input.NeighborAt(source, i);
                if (stamp[v] != mark) { stamp[v] = mark; queue[tail++] = v; }
            }
            while (head < tail)
            {
                int u = queue[head++];
                edges.Add((source, u, 1.0));
                if (edges.Count > DatasetLimits.MaxEdges)
                    throw new ArgumentException($"the closure would have more than {DatasetLimits.MaxEdges} edges");
                for (int i = 0; i < input.Degree(u); i++)
                {
                    int v = input.NeighborAt(u, i);
                    if (stamp[v] != mark) { stamp[v] = mark; queue[tail++] = v; }
                }
            }
            trace.Add(new DomainStepEvent("SourceClosed", $"{source} reaches {edges.Count - before} node(s)",
                new SourceClosedPayload(source, edges.Count - before)));
        }

        var result = new ClosureResult(input.EdgeCount, edges.Count, Math.Max(0, edges.Count - input.EdgeCount));
        return new OperationExecutionResult(true, new Graph(n, edges), result, trace, null);
    }
}
