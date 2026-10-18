using Engine.Domain.Datasets;
using Engine.Domain.Tracing;

namespace Engine.Domain.Operations;

public sealed record TriangleFoundPayload(IReadOnlyList<int> Nodes);
public sealed record TriangleResult(long Triangles, long ConnectedTriples, double Transitivity);
public sealed record NodePeeledPayload(int Node, int Core);
public sealed record CoreResult(int Degeneracy, IReadOnlyList<int> CoreNumbers, bool Truncated);

/// <summary>
/// Each node's distinct neighbours on the undirected structure, sorted, without the node itself. Parallel
/// edges, both stored directions of one connection and self-loops all collapse. Built in O(V + E log E).
/// </summary>
internal static class SimpleAdjacency
{
    public static int[][] Build(Graph graph, OperationContext context)
    {
        int n = graph.NodeCount;
        context.Checkpoint(n + 2L * graph.EdgeCount);
        var raw = new UndirectedAdjacency(graph);
        var result = new int[n][];
        for (int node = 0; node < n; node++)
        {
            var list = new List<int>(raw.Degree(node));
            for (int i = 0; i < raw.Degree(node); i++)
            {
                int neighbor = raw.NeighborAt(node, i);
                if (neighbor != node) list.Add(neighbor);
            }
            list.Sort();
            int kept = 0;
            for (int i = 0; i < list.Count; i++)
                if (i == 0 || list[i] != list[i - 1]) list[kept++] = list[i];
            result[node] = list.Take(kept).ToArray();
        }
        return result;
    }
}

/// <summary>
/// Strongly connected components by Kosaraju's two passes (finish order on the graph, then components on the
/// reversed graph). Gives the same partition as strongly-connected-components, which uses Tarjan's single pass;
/// it exists to compare the two. Components are sorted inside and ordered by their smallest node. Iterative.
/// </summary>
public sealed class KosarajuComponentsOperation : IOperation<Graph>
{
    public OperationMetadata Metadata { get; } = new("kosaraju-scc", StateEffect.ProducesValue);

    public OperationExecutionResult Execute(Graph input, OperationContext context)
    {
        int n = input.NodeCount;
        context.Checkpoint(2L * n + 2L * input.EdgeCount);

        // pass 1: finish order
        var visited = new bool[n];
        var cursor = new int[n];
        var order = new List<int>(n);
        var stack = new Stack<int>();
        for (int root = 0; root < n; root++)
        {
            if (visited[root]) continue;
            visited[root] = true;
            stack.Push(root);
            while (stack.Count > 0)
            {
                int u = stack.Peek();
                if (cursor[u] < input.Degree(u))
                {
                    int v = input.NeighborAt(u, cursor[u]++);
                    if (!visited[v]) { visited[v] = true; stack.Push(v); }
                }
                else
                {
                    order.Add(u);
                    stack.Pop();
                }
            }
        }

        // reversed graph in compressed form
        var offsets = new int[n + 1];
        foreach (var (_, to, _) in input.AllDirectedEdges()) offsets[to + 1]++;
        for (int i = 0; i < n; i++) offsets[i + 1] += offsets[i];
        var sources = new int[input.EdgeCount];
        var fill = new int[n];
        foreach (var (from, to, _) in input.AllDirectedEdges()) sources[offsets[to] + fill[to]++] = from;

        // pass 2: sweep the reversed graph in decreasing finish order
        var assigned = new bool[n];
        var components = new List<List<int>>();
        for (int k = order.Count - 1; k >= 0; k--)
        {
            int root = order[k];
            if (assigned[root]) continue;
            var component = new List<int>();
            assigned[root] = true;
            stack.Push(root);
            while (stack.Count > 0)
            {
                int u = stack.Pop();
                component.Add(u);
                for (int i = offsets[u]; i < offsets[u + 1]; i++)
                {
                    int v = sources[i];
                    if (!assigned[v]) { assigned[v] = true; stack.Push(v); }
                }
            }
            component.Sort();
            components.Add(component);
        }
        components.Sort((a, b) => a[0].CompareTo(b[0]));

        var trace = new TraceRecorder(context);
        var listed = new List<List<int>>();
        int listedNodes = 0, largest = 0;
        bool truncated = false;
        for (int index = 0; index < components.Count; index++)
        {
            var component = components[index];
            largest = Math.Max(largest, component.Count);
            trace.Add(new DomainStepEvent("ComponentFound", $"Component {index + 1}: {component.Count} node(s)",
                new SccFoundPayload(index + 1, component.Count, component[0])));

            if (!truncated && listedNodes + component.Count <= DatasetLimits.MaxReturnedItems)
            {
                listed.Add(component);
                listedNodes += component.Count;
            }
            else truncated = true;
        }

        return new OperationExecutionResult(true, null, new SccResult(components.Count, largest, listed, truncated), trace, null);
    }
}

/// <summary>
/// Counts triangles (three nodes that are all joined to each other) on the undirected structure, ignoring parallel
/// edges, direction and self-loops. Transitivity is the global clustering coefficient: 3 x triangles / connected
/// triples, 0 when there are no triples. Each triangle is one step (the first 2,000 are kept).
/// </summary>
public sealed class TriangleCountOperation : IOperation<Graph>
{
    public OperationMetadata Metadata { get; } = new("triangle-count", StateEffect.ProducesValue);

    public OperationExecutionResult Execute(Graph input, OperationContext context)
    {
        var adjacency = SimpleAdjacency.Build(input, context);
        var trace = new TraceRecorder(context);
        long triangles = 0, triples = 0;

        for (int u = 0; u < adjacency.Length; u++)
        {
            long degree = adjacency[u].Length;
            triples += degree * (degree - 1) / 2;

            foreach (int v in adjacency[u])
            {
                if (v <= u) continue;
                var a = adjacency[u];
                var b = adjacency[v];
                context.Checkpoint(1 + a.Length + b.Length);

                // common neighbours w with w > v, by merging the two sorted lists
                int i = Array.BinarySearch(a, v), j = Array.BinarySearch(b, v);
                i = i < 0 ? ~i : i + 1;
                j = j < 0 ? ~j : j + 1;
                while (i < a.Length && j < b.Length)
                {
                    if (a[i] < b[j]) i++;
                    else if (a[i] > b[j]) j++;
                    else
                    {
                        triangles++;
                        trace.Add(new DomainStepEvent("TriangleFound", $"Triangle {u}, {v}, {a[i]}",
                            new TriangleFoundPayload(new[] { u, v, a[i] })));
                        i++;
                        j++;
                    }
                }
            }
        }

        double transitivity = triples == 0 ? 0 : 3.0 * triangles / triples;
        return new OperationExecutionResult(true, null, new TriangleResult(triangles, triples, transitivity), trace, null);
    }
}

/// <summary>
/// Core numbers by repeated peeling: always remove a node of smallest remaining degree (ties by node id); a node's
/// core number is the largest minimum degree seen up to that point. A k-core is the set of nodes with core number
/// at least k. Undirected, ignoring parallel edges and self-loops. Degeneracy is the largest core number.
/// CoreNumbers lists the first DatasetLimits.MaxReturnedItems nodes, indexed by node.
/// </summary>
public sealed class CoreDecompositionOperation : IOperation<Graph>
{
    public OperationMetadata Metadata { get; } = new("k-core", StateEffect.ProducesValue);

    public OperationExecutionResult Execute(Graph input, OperationContext context)
    {
        var adjacency = SimpleAdjacency.Build(input, context);
        int n = adjacency.Length;
        var degree = new int[n];
        var core = new int[n];
        var removed = new bool[n];
        var queue = new PriorityQueue<int, (int Degree, int Node)>();
        for (int node = 0; node < n; node++)
        {
            degree[node] = adjacency[node].Length;
            queue.Enqueue(node, (degree[node], node));
        }

        var trace = new TraceRecorder(context);
        int level = 0;
        while (queue.TryDequeue(out int u, out var key))
        {
            if (removed[u] || key.Degree != degree[u]) continue; // stale entry
            context.Checkpoint(1 + adjacency[u].Length);
            removed[u] = true;
            level = Math.Max(level, degree[u]);
            core[u] = level;
            trace.Add(new DomainStepEvent("NodePeeled", $"Node {u} peeled at core {level}", new NodePeeledPayload(u, level)));

            foreach (int v in adjacency[u])
            {
                if (removed[v]) continue;
                degree[v]--;
                queue.Enqueue(v, (degree[v], v));
            }
        }

        int listed = Math.Min(n, DatasetLimits.MaxReturnedItems);
        return new OperationExecutionResult(true, null,
            new CoreResult(level, core.Take(listed).ToArray(), n > listed), trace, null);
    }
}
