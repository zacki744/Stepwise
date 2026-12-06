using Engine.Domain.Datasets;
using Engine.Domain.Tracing;

namespace Engine.Domain.Operations;

public sealed record PageRankIterationPayload(int Iteration, double Change);
public sealed record PageRankResult(IReadOnlyList<double> Ranks, int Iterations, bool Converged, int? TopNode, bool Truncated);
public sealed record CondensationResult(int Components, int Edges, IReadOnlyList<int> ComponentOfNode, bool Truncated);
public sealed record ComplementBuiltPayload(int Nodes, int Connections);
public sealed record NodesMergedPayload(int Keep, int Remove, int SelfLoopsDropped);
public sealed record MergeNodesResult(int Kept, int Removed, int SelfLoopsDropped, int NewNodeCount);

/// <summary>
/// PageRank by power iteration over the edges as stored (parallel edges count each time, weights are ignored). Every
/// node starts with 1/n; each round a node keeps (1 - damping)/n and receives damping x the share its in-neighbours pass
/// on. A node with no outgoing edges shares its rank equally with everyone. Stops when the total change drops below
/// 1e-10 or after `iterations` rounds. The ranks sum to 1. TopNode is the lowest-numbered node with the highest rank.
/// </summary>
public sealed class PageRankOperation(double damping = 0.85, int iterations = 50) : IOperation<Graph>
{
    private const double Tolerance = 1e-10;
    private const int MaxIterations = 1_000;

    public OperationMetadata Metadata { get; } = new("pagerank", StateEffect.ProducesValue);

    public OperationExecutionResult Execute(Graph input, OperationContext context)
    {
        if (!(damping >= 0 && damping < 1)) throw new ArgumentOutOfRangeException(nameof(damping), "damping must be at least 0 and below 1");
        if (iterations < 1 || iterations > MaxIterations)
            throw new ArgumentOutOfRangeException(nameof(iterations), $"iterations must be between 1 and {MaxIterations}");

        int n = input.NodeCount;
        context.Checkpoint(n);
        var trace = new TraceRecorder(context);
        if (n == 0)
            return new OperationExecutionResult(true, null, new PageRankResult([], 0, true, null, false), trace, null);

        var rank = new double[n];
        var next = new double[n];
        Array.Fill(rank, 1.0 / n);
        int done = 0;
        bool converged = false;

        while (done < iterations && !converged)
        {
            context.Checkpoint(n + (long)input.EdgeCount);
            Array.Fill(next, 0.0);
            double dangling = 0;
            for (int u = 0; u < n; u++)
            {
                int degree = input.Degree(u);
                if (degree == 0) { dangling += rank[u]; continue; }
                double share = damping * rank[u] / degree;
                for (int i = 0; i < degree; i++) next[input.NeighborAt(u, i)] += share;
            }
            double baseline = (1 - damping) / n + damping * dangling / n;
            double change = 0;
            for (int v = 0; v < n; v++)
            {
                next[v] += baseline;
                change += Math.Abs(next[v] - rank[v]);
            }
            (rank, next) = (next, rank);
            done++;
            converged = change < Tolerance;
            trace.Add(new DomainStepEvent("IterationDone", $"Round {done}: total change {change:G3}",
                new PageRankIterationPayload(done, change)));
        }

        int top = 0;
        for (int v = 1; v < n; v++) if (rank[v] > rank[top]) top = v;
        int listed = Math.Min(n, DatasetLimits.MaxReturnedItems);
        return new OperationExecutionResult(true, null,
            new PageRankResult(rank.Take(listed).ToArray(), done, converged, top, n > listed), trace, null);
    }
}

/// <summary>
/// Replaces the graph with its condensation: one node per strongly connected component (numbered in order of each
/// component's smallest node, as in kosaraju-scc) and one edge of weight 1 for every pair of components that have an
/// edge between them. The result is always acyclic. The reply lists which new node each old node became.
/// </summary>
public sealed class CondensationOperation : IOperation<Graph>
{
    public OperationMetadata Metadata { get; } = new("condensation", StateEffect.ReplacesStateAndProducesValue);

    public OperationExecutionResult Execute(Graph input, OperationContext context)
    {
        int n = input.NodeCount;
        context.Checkpoint(3L * n + 3L * input.EdgeCount);

        var components = StronglyConnected.Components(input);
        var componentOf = new int[n];
        var trace = new TraceRecorder(context);
        for (int index = 0; index < components.Count; index++)
        {
            foreach (int node in components[index]) componentOf[node] = index;
            trace.Add(new DomainStepEvent("ComponentCollapsed", $"Component {index}: {components[index].Count} node(s) became one",
                new SccFoundPayload(index, components[index].Count, components[index][0])));
        }

        var seen = new HashSet<long>();
        var edges = new List<(int From, int To, double Weight)>();
        foreach (var (from, to, _) in input.AllDirectedEdges())
        {
            int a = componentOf[from], b = componentOf[to];
            if (a != b && seen.Add((long)a * components.Count + b)) edges.Add((a, b, 1.0));
        }

        int listed = Math.Min(n, DatasetLimits.MaxReturnedItems);
        var result = new CondensationResult(components.Count, edges.Count, componentOf.Take(listed).ToArray(), n > listed);
        return new OperationExecutionResult(true, new Graph(components.Count, edges), result, trace, null);
    }
}

/// <summary>
/// Replaces the graph with its complement on the undirected structure: two different nodes are joined (both ways,
/// weight 1) exactly when they were not joined before. Direction, parallel edges, weights and self-loops are dropped.
/// Returns how many connections the complement has. Fails if it would need more than DatasetLimits.MaxEdges edges.
/// </summary>
public sealed class ComplementGraphOperation : IOperation<Graph>
{
    public OperationMetadata Metadata { get; } = new("complement-graph", StateEffect.ReplacesStateAndProducesValue);

    public OperationExecutionResult Execute(Graph input, OperationContext context)
    {
        var adjacency = SimpleAdjacency.Build(input, context);
        int n = input.NodeCount;
        long existing = 0;
        foreach (var list in adjacency) existing += list.Length; // each connection twice
        long needed = (long)n * (n - 1) - existing;
        if (needed > DatasetLimits.MaxEdges)
            throw new ArgumentException($"the complement would have more than {DatasetLimits.MaxEdges} edges");
        context.Checkpoint(n + needed + existing);

        var edges = new List<(int From, int To, double Weight)>((int)needed);
        for (int u = 0; u < n; u++)
        {
            int cursor = 0;
            var row = adjacency[u];
            for (int v = 0; v < n; v++)
            {
                if (cursor < row.Length && row[cursor] == v) { cursor++; continue; }
                if (v != u) edges.Add((u, v, 1.0));
            }
        }

        var trace = new TraceRecorder(context);
        int connections = (int)(needed / 2);
        trace.Add(new DomainStepEvent("ComplementBuilt", $"Complement has {connections} connection(s)",
            new ComplementBuiltPayload(n, connections)));
        return new OperationExecutionResult(true, new Graph(n, edges), connections, trace, null);
    }
}

/// <summary>
/// Merges node `remove` into node `keep` (edge contraction when they are joined, plain merging when not). Every edge of
/// `remove` is moved to `keep`; edges that would join keep to itself because of the merge are dropped, while a
/// self-loop that already existed stays. Parallel edges stay. `remove` disappears and every higher index shifts down by
/// one, so `Kept` is the new number of the surviving node.
/// </summary>
public sealed class MergeNodesOperation(int keep, int remove) : IOperation<Graph>
{
    public OperationMetadata Metadata { get; } = new("merge-nodes", StateEffect.ReplacesStateAndProducesValue);

    public OperationExecutionResult Execute(Graph input, OperationContext context)
    {
        input.EnsureNode(keep, nameof(keep));
        input.EnsureNode(remove, nameof(remove));
        if (keep == remove) throw new ArgumentException("keep and remove must be different nodes");
        context.Checkpoint(input.NodeCount + (long)input.EdgeCount);

        int Map(int node)
        {
            int target = node == remove ? keep : node;
            return target > remove ? target - 1 : target;
        }

        var edges = new List<(int From, int To, double Weight)>();
        int dropped = 0;
        foreach (var (from, to, weight) in input.AllDirectedEdges())
        {
            int a = Map(from), b = Map(to);
            if (a == b && from != to) { dropped++; continue; }
            edges.Add((a, b, weight));
        }

        var trace = new TraceRecorder(context);
        trace.Add(new DomainStepEvent("NodesMerged", $"Merged {remove} into {keep}; {dropped} edge(s) dropped",
            new NodesMergedPayload(keep, remove, dropped)));
        int newCount = input.NodeCount - 1;
        return new OperationExecutionResult(true, new Graph(newCount, edges),
            new MergeNodesResult(Map(keep), remove, dropped, newCount), trace, null);
    }
}
