using Engine.Domain.Datasets;
using Engine.Domain.Tracing;

namespace Engine.Domain.Operations;

public sealed record PrimResult(bool IsSpanningTree, double TotalWeight, int EdgeCount);

/// <summary>
/// Prim's algorithm: grow a tree from `start` by always taking the cheapest connection to a node not yet in it
/// (then continue from the lowest unvisited node for each further component, so a disconnected graph gives a
/// minimum spanning forest). Edges are treated as undirected. The same result as minimum-spanning-tree (Kruskal),
/// reached the other way; ties are broken by node ids for determinism. The graph is replaced by the chosen edges.
/// </summary>
public sealed class PrimOperation(int start = 0) : IOperation<Graph>
{
    public OperationMetadata Metadata { get; } = new("prim", StateEffect.ReplacesStateAndProducesValue);

    public OperationExecutionResult Execute(Graph input, OperationContext context)
    {
        int n = input.NodeCount;
        if (n > 0) input.EnsureNode(start, nameof(start));
        context.Checkpoint(n + 2L * input.EdgeCount);
        foreach (var (_, _, weight) in input.AllDirectedEdges())
            if (!double.IsFinite(weight)) throw new ArgumentException("prim needs finite edge weights");

        // symmetric weighted adjacency in compressed form
        var offsets = new int[n + 1];
        foreach (var (from, to, _) in input.AllDirectedEdges()) { offsets[from + 1]++; offsets[to + 1]++; }
        for (int i = 0; i < n; i++) offsets[i + 1] += offsets[i];
        var targets = new int[offsets[n]];
        var weights = new double[offsets[n]];
        var fill = new int[n];
        foreach (var (from, to, weight) in input.AllDirectedEdges())
        {
            targets[offsets[from] + fill[from]] = to; weights[offsets[from] + fill[from]++] = weight;
            targets[offsets[to] + fill[to]] = from; weights[offsets[to] + fill[to]++] = weight;
        }

        var trace = new TraceRecorder(context);
        var inTree = new bool[n];
        var chosen = new List<(int, int, double)>();
        var frontier = new PriorityQueue<(int From, int To, double Weight), (double, int, int)>();
        double total = 0;
        int roots = 0;

        void Grow(int root)
        {
            roots++;
            inTree[root] = true;
            Offer(root);
            while (frontier.TryDequeue(out var edge, out _))
            {
                trace.Add(new DomainStepEvent("EdgeConsidered", $"Considering {edge.From}-{edge.To} ({edge.Weight})",
                    new EdgeConsideredPayload(edge.From, edge.To, edge.Weight)));
                if (inTree[edge.To])
                {
                    trace.Add(new DomainStepEvent("EdgeRejected", $"Rejected {edge.From}-{edge.To}: both ends are already in the tree",
                        new EdgeRejectedPayload(edge.From, edge.To, edge.Weight, "cycle")));
                    continue;
                }
                inTree[edge.To] = true;
                chosen.Add((edge.From, edge.To, edge.Weight));
                total += edge.Weight;
                trace.Add(new DomainStepEvent("EdgeAdded", $"Added {edge.From}-{edge.To} ({edge.Weight})",
                    new EdgeAddedPayload(edge.From, edge.To, edge.Weight)));
                Offer(edge.To);
            }
        }

        void Offer(int node)
        {
            context.Checkpoint(1 + offsets[node + 1] - offsets[node]);
            for (int i = offsets[node]; i < offsets[node + 1]; i++)
                if (!inTree[targets[i]])
                    frontier.Enqueue((node, targets[i], weights[i]), (weights[i], targets[i], node));
        }

        if (n > 0)
        {
            Grow(start);
            for (int node = 0; node < n; node++)
                if (!inTree[node]) Grow(node);
        }

        if (!double.IsFinite(total)) throw new ArgumentException("The total weight overflowed; the weights are too large");

        var resultEdges = new List<(int, int, double)>(chosen.Count * 2);
        foreach (var (a, b, w) in chosen) { resultEdges.Add((a, b, w)); resultEdges.Add((b, a, w)); }

        return new OperationExecutionResult(true, new Graph(n, resultEdges),
            new PrimResult(roots == 1, total, chosen.Count), trace, null);
    }
}
