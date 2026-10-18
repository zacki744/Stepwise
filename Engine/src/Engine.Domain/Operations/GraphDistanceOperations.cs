using Engine.Domain.Datasets;
using Engine.Domain.Tracing;

namespace Engine.Domain.Operations;

public sealed record DistancesResult(IReadOnlyList<double?> Distances, IReadOnlyList<int> Previous, int Reached, bool Truncated);
public sealed record EccentricityPayload(int Node, int Eccentricity);
public sealed record GraphMetricsResult(
    bool Connected, int? Diameter, int? Radius, IReadOnlyList<int> Center, IReadOnlyList<int> Periphery, bool Truncated);
public sealed record LongestPathResult(bool Acyclic, double Length, IReadOnlyList<int> Path, bool Truncated);

/// <summary>
/// Dijkstra from one node to EVERY node. Distances[i] is the shortest distance to node i (null if unreachable) and
/// Previous[i] the node before i on that route (-1 for the start and unreachable nodes), so any route can be
/// rebuilt by following Previous. Both lists cover the first DatasetLimits.MaxReturnedItems nodes. Needs finite,
/// non-negative weights, and refuses a total that overflows. Ties are broken by ascending node id.
/// </summary>
public sealed class DijkstraAllOperation(int start) : IOperation<Graph>
{
    public OperationMetadata Metadata { get; } = new("dijkstra-all", StateEffect.ProducesValue);

    public OperationExecutionResult Execute(Graph input, OperationContext context)
    {
        input.EnsureNode(start, nameof(start));
        context.Checkpoint(input.EdgeCount);
        foreach (var (_, _, weight) in input.AllDirectedEdges())
            if (!double.IsFinite(weight) || weight < 0)
                throw new ArgumentException("dijkstra-all needs finite, non-negative edge weights");

        int n = input.NodeCount;
        var distance = new double[n];
        var previous = new int[n];
        var settled = new bool[n];
        Array.Fill(distance, double.PositiveInfinity);
        Array.Fill(previous, -1);
        distance[start] = 0;

        var trace = new TraceRecorder(context);
        var frontier = new PriorityQueue<int, (double Distance, int Node)>();
        frontier.Enqueue(start, (0, start));
        int reached = 0;

        while (frontier.TryDequeue(out int node, out var key))
        {
            if (settled[node] || key.Distance > distance[node]) continue;
            settled[node] = true;
            reached++;
            context.Checkpoint(1 + input.Degree(node));
            trace.Add(new DomainStepEvent("NodeSettled", $"Settled {node} at distance {distance[node]}",
                new NodeSettledPayload(node, distance[node])));

            for (int i = 0; i < input.Degree(node); i++)
            {
                int neighbor = input.NeighborAt(node, i);
                if (settled[neighbor]) continue;
                double candidate = distance[node] + input.WeightAt(node, i);
                if (!double.IsFinite(candidate)) throw new ArgumentException("A distance overflowed; the weights are too large");
                if (candidate < distance[neighbor])
                {
                    distance[neighbor] = candidate;
                    previous[neighbor] = node;
                    frontier.Enqueue(neighbor, (candidate, neighbor));
                }
            }
        }

        int listed = Math.Min(n, DatasetLimits.MaxReturnedItems);
        var distances = new double?[listed];
        for (int i = 0; i < listed; i++) distances[i] = double.IsPositiveInfinity(distance[i]) ? null : distance[i];

        var result = new DistancesResult(distances, previous.Take(listed).ToArray(), reached, n > listed);
        return new OperationExecutionResult(true, null, result, trace, null);
    }
}

/// <summary>
/// Hop-count eccentricity of every node, on the undirected structure (BFS from each node, so cost is
/// nodes x (nodes + edges) and the work budget limits how big a graph this accepts). Diameter = largest
/// eccentricity, radius = smallest, Center = nodes at the radius, Periphery = nodes at the diameter. Only defined
/// for a connected graph: otherwise Connected is false and the rest is empty. An empty graph is not connected.
/// </summary>
public sealed class GraphMetricsOperation : IOperation<Graph>
{
    public OperationMetadata Metadata { get; } = new("graph-metrics", StateEffect.ProducesValue);

    public OperationExecutionResult Execute(Graph input, OperationContext context)
    {
        int n = input.NodeCount;
        context.Checkpoint(n + (long)input.EdgeCount);
        var trace = new TraceRecorder(context);

        if (n == 0)
        {
            trace.Add(new DomainStepEvent("Disconnected", "An empty graph has no eccentricities"));
            return new OperationExecutionResult(true, null, new GraphMetricsResult(false, null, null, [], [], false), trace, null);
        }

        var adjacency = new UndirectedAdjacency(input);
        var eccentricity = new int[n];
        var distance = new int[n];
        var queue = new Queue<int>();

        for (int source = 0; source < n; source++)
        {
            context.Checkpoint(n + (long)input.EdgeCount);
            Array.Fill(distance, -1);
            distance[source] = 0;
            queue.Clear();
            queue.Enqueue(source);
            int reached = 0, farthest = 0;

            while (queue.Count > 0)
            {
                int node = queue.Dequeue();
                reached++;
                farthest = Math.Max(farthest, distance[node]);
                for (int i = 0; i < adjacency.Degree(node); i++)
                {
                    int neighbor = adjacency.NeighborAt(node, i);
                    if (distance[neighbor] != -1) continue;
                    distance[neighbor] = distance[node] + 1;
                    queue.Enqueue(neighbor);
                }
            }

            if (reached < n)
            {
                trace.Add(new DomainStepEvent("Disconnected", $"Node {source} reaches only {reached} of {n} node(s)"));
                return new OperationExecutionResult(true, null, new GraphMetricsResult(false, null, null, [], [], false), trace, null);
            }

            eccentricity[source] = farthest;
            trace.Add(new DomainStepEvent("EccentricityComputed", $"Node {source}: eccentricity {farthest}",
                new EccentricityPayload(source, farthest)));
        }

        int radius = eccentricity.Min(), diameter = eccentricity.Max();
        var center = Enumerable.Range(0, n).Where(i => eccentricity[i] == radius).Take(DatasetLimits.MaxReturnedItems + 1).ToList();
        var periphery = Enumerable.Range(0, n).Where(i => eccentricity[i] == diameter).Take(DatasetLimits.MaxReturnedItems + 1).ToList();
        bool truncated = center.Count > DatasetLimits.MaxReturnedItems || periphery.Count > DatasetLimits.MaxReturnedItems;
        if (center.Count > DatasetLimits.MaxReturnedItems) center.RemoveAt(center.Count - 1);
        if (periphery.Count > DatasetLimits.MaxReturnedItems) periphery.RemoveAt(periphery.Count - 1);

        return new OperationExecutionResult(true, null, new GraphMetricsResult(true, diameter, radius, center, periphery, truncated), trace, null);
    }
}

/// <summary>
/// Longest path in a directed acyclic graph, using edge weights as lengths (weights may be negative; a path
/// may start at any node, and a single node is a path of length 0). Nodes are processed in topological order
/// (smallest ready node first), and a better route replaces an earlier one only when strictly longer, so the answer
/// is deterministic. With a cycle there is no answer: Acyclic = false. Doubles as critical-path scheduling:
/// nodes are tasks, weights are the delays between them.
/// </summary>
public sealed class LongestPathDagOperation : IOperation<Graph>
{
    public OperationMetadata Metadata { get; } = new("longest-path-dag", StateEffect.ProducesValue);

    public OperationExecutionResult Execute(Graph input, OperationContext context)
    {
        int n = input.NodeCount;
        context.Checkpoint(n + (long)input.EdgeCount);
        foreach (var (_, _, weight) in input.AllDirectedEdges())
            if (!double.IsFinite(weight))
                throw new ArgumentException("longest-path-dag needs finite edge weights");

        var inDegree = new int[n];
        foreach (var (_, to, _) in input.AllDirectedEdges()) inDegree[to]++;

        var ready = new PriorityQueue<int, int>();
        for (int node = 0; node < n; node++)
            if (inDegree[node] == 0) ready.Enqueue(node, node);

        var distance = new double[n];
        var previous = new int[n];
        Array.Fill(previous, -1);
        var trace = new TraceRecorder(context);
        int sorted = 0, best = -1;

        while (ready.TryDequeue(out int u, out _))
        {
            sorted++;
            trace.Add(new DomainStepEvent("NodeOrdered", $"#{sorted}: node {u} (longest arrival {distance[u]})",
                new NodeOrderedPayload(u, sorted)));
            if (best == -1 || distance[u] > distance[best]) best = u;

            for (int i = 0; i < input.Degree(u); i++)
            {
                int v = input.NeighborAt(u, i);
                double candidate = distance[u] + input.WeightAt(u, i);
                if (!double.IsFinite(candidate)) throw new ArgumentException("A path length overflowed; the weights are too large");
                if (candidate > distance[v]) { distance[v] = candidate; previous[v] = u; }
                if (--inDegree[v] == 0) ready.Enqueue(v, v);
            }
        }

        if (sorted < n)
        {
            trace.Add(new DomainStepEvent("CycleBlocksSort", $"{n - sorted} node(s) lie on a cycle or behind one"));
            return new OperationExecutionResult(true, null, new LongestPathResult(false, 0, [], false), trace, null);
        }

        var path = new List<int>();
        for (int at = best; at != -1; at = previous[at]) path.Add(at);
        path.Reverse();
        double length = best == -1 ? 0 : distance[best];
        var listed = path.Take(DatasetLimits.MaxReturnedItems).ToList();
        return new OperationExecutionResult(true, null, new LongestPathResult(true, length, listed, path.Count > listed.Count), trace, null);
    }
}
