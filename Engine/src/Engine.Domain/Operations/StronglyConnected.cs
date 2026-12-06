using Engine.Domain.Datasets;

namespace Engine.Domain.Operations;

/// <summary>
/// Strongly connected components by Kosaraju's two passes (finish order on the graph, then components on the
/// reversed graph). Each component is sorted and components are ordered by their smallest node. Iterative.
/// The caller charges the work budget (about 2V + 2E).
/// </summary>
internal static class StronglyConnected
{
    public static List<List<int>> Components(Graph input)
    {
        int n = input.NodeCount;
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
        return components;
    }
}
