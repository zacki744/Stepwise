using Engine.Domain.Datasets;
using Engine.Domain.Tracing;

namespace Engine.Domain.Operations;

public sealed record NodeDiscoveredPayload(int Node, int Level);
public sealed record BfsLevelsResult(IReadOnlyList<IReadOnlyList<int>> Levels, int Reached, bool Truncated);

public sealed record DfsTimePayload(int Node, int Time);
public sealed record EdgeClassifiedPayload(int From, int To, string Kind);
public sealed record DfsTimesResult(
    IReadOnlyList<int> Discovery, IReadOnlyList<int> Finish,
    int TreeEdges, int BackEdges, int ForwardEdges, int CrossEdges, bool Truncated);

public sealed record CyclePathResult(bool Found, int Length, IReadOnlyList<int> Cycle, bool Truncated);

/// <summary>
/// Breadth-first search from a start node, grouped by hop count: level 0 is the start, level 1 its neighbours, and
/// so on. Edges are followed as stored. Levels list at most DatasetLimits.MaxReturnedItems nodes in total
/// (Reached is still exact).
/// </summary>
public sealed class BfsLevelsOperation(int start) : IOperation<Graph>
{
    public OperationMetadata Metadata { get; } = new("bfs-levels", StateEffect.ProducesValue);

    public OperationExecutionResult Execute(Graph input, OperationContext context)
    {
        input.EnsureNode(start, nameof(start));

        var trace = new TraceRecorder(context);
        var level = new int[input.NodeCount];
        Array.Fill(level, -1);
        var levels = new List<List<int>>();
        var queue = new Queue<int>();
        int reached = 0, listed = 0;

        level[start] = 0;
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            int node = queue.Dequeue();
            context.Checkpoint(1 + input.Degree(node));
            reached++;
            if (listed < DatasetLimits.MaxReturnedItems)
            {
                while (levels.Count <= level[node]) levels.Add([]);
                levels[level[node]].Add(node);
                listed++;
            }
            trace.Add(new DomainStepEvent("NodeDiscovered", $"Node {node} at level {level[node]}",
                new NodeDiscoveredPayload(node, level[node])));

            for (int i = 0; i < input.Degree(node); i++)
            {
                int neighbor = input.NeighborAt(node, i);
                if (level[neighbor] != -1) continue;
                level[neighbor] = level[node] + 1;
                queue.Enqueue(neighbor);
            }
        }

        return new OperationExecutionResult(true, null, new BfsLevelsResult(levels, reached, reached > listed), trace, null);
    }
}

/// <summary>
/// Depth-first search over the whole graph (roots in ascending order, neighbours in stored order) giving every node a
/// discovery and a finish time on one shared clock that starts at 1, and classifying every stored edge:
/// tree (found a new node), back (to a node still being explored, which closes a cycle), forward (to an already
/// finished descendant) or cross (to a finished node in another branch). Iterative. Discovery and Finish list the
/// first DatasetLimits.MaxReturnedItems nodes, indexed by node.
/// </summary>
public sealed class DfsTimesOperation : IOperation<Graph>
{
    public OperationMetadata Metadata { get; } = new("dfs-times", StateEffect.ProducesValue);

    public OperationExecutionResult Execute(Graph input, OperationContext context)
    {
        int n = input.NodeCount;
        context.Checkpoint(n + (long)input.EdgeCount);

        var trace = new TraceRecorder(context);
        var discovery = new int[n];
        var finish = new int[n];
        var cursor = new int[n];
        var stack = new Stack<int>();
        int time = 0, tree = 0, back = 0, forward = 0, cross = 0;

        for (int root = 0; root < n; root++)
        {
            if (discovery[root] != 0) continue;
            discovery[root] = ++time;
            trace.Add(new DomainStepEvent("NodeEntered", $"Entered {root} at time {time}", new DfsTimePayload(root, time)));
            stack.Push(root);

            while (stack.Count > 0)
            {
                int u = stack.Peek();
                if (cursor[u] < input.Degree(u))
                {
                    int v = input.NeighborAt(u, cursor[u]++);
                    string kind;
                    if (discovery[v] == 0) { kind = "tree"; tree++; }
                    else if (finish[v] == 0) { kind = "back"; back++; }
                    else if (discovery[u] < discovery[v]) { kind = "forward"; forward++; }
                    else { kind = "cross"; cross++; }

                    trace.Add(new DomainStepEvent("EdgeClassified", $"{u} -> {v} is a {kind} edge",
                        new EdgeClassifiedPayload(u, v, kind)));

                    if (kind == "tree")
                    {
                        discovery[v] = ++time;
                        trace.Add(new DomainStepEvent("NodeEntered", $"Entered {v} at time {time}", new DfsTimePayload(v, time)));
                        stack.Push(v);
                    }
                }
                else
                {
                    finish[u] = ++time;
                    trace.Add(new DomainStepEvent("NodeFinished", $"Finished {u} at time {time}", new DfsTimePayload(u, time)));
                    stack.Pop();
                }
            }
        }

        int listed = Math.Min(n, DatasetLimits.MaxReturnedItems);
        var result = new DfsTimesResult(discovery.Take(listed).ToArray(), finish.Take(listed).ToArray(),
            tree, back, forward, cross, n > listed);
        return new OperationExecutionResult(true, null, result, trace, null);
    }
}

/// <summary>
/// Finds one actual directed cycle (edges followed as stored, so a symmetric pair 0->1, 1->0 is the 2-cycle [0, 1]).
/// Cycle lists the nodes in order; the last one links back to the first. A self-loop is a cycle of length 1.
/// Found = false when the graph is acyclic. Compare has-cycle, which only reports one closing edge.
/// </summary>
public sealed class FindDirectedCycleOperation : IOperation<Graph>
{
    public OperationMetadata Metadata { get; } = new("find-directed-cycle", StateEffect.ProducesValue);

    public OperationExecutionResult Execute(Graph input, OperationContext context)
    {
        int n = input.NodeCount;
        context.Checkpoint(n + (long)input.EdgeCount);

        var trace = new TraceRecorder(context);
        var state = new byte[n];       // 0 unseen, 1 on the path, 2 finished
        var position = new int[n];     // index in `path` while on it
        var cursor = new int[n];
        var path = new List<int>();

        for (int root = 0; root < n; root++)
        {
            if (state[root] != 0) continue;
            state[root] = 1;
            position[root] = 0;
            path.Add(root);

            while (path.Count > 0)
            {
                int u = path[^1];
                if (cursor[u] < input.Degree(u))
                {
                    int v = input.NeighborAt(u, cursor[u]++);
                    if (state[v] == 0)
                    {
                        state[v] = 1;
                        position[v] = path.Count;
                        path.Add(v);
                    }
                    else if (state[v] == 1)
                    {
                        int length = path.Count - position[v];
                        var cycle = path.Skip(position[v]).Take(DatasetLimits.MaxReturnedItems).ToList();
                        trace.Add(new DomainStepEvent("CycleFound", $"Edge {u} -> {v} closes a cycle of {length} node(s)",
                            new CycleFoundPayload(u, v)));
                        return new OperationExecutionResult(true, null,
                            new CyclePathResult(true, length, cycle, length > cycle.Count), trace, null);
                    }
                }
                else
                {
                    state[u] = 2;
                    path.RemoveAt(path.Count - 1);
                }
            }
        }

        trace.Add(new DomainStepEvent("NoCycle", "The graph has no directed cycle"));
        return new OperationExecutionResult(true, null, new CyclePathResult(false, 0, [], false), trace, null);
    }
}
