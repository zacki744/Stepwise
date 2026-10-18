using CsCheck;
using Engine.Domain.Datasets;
using Engine.Domain.Operations;
using Xunit;

namespace Engine.Domain.Tests;

/// <summary>
/// bfs-levels, dfs-times, find-directed-cycle, kosaraju-scc, graph-metrics, triangle-count, k-core,
/// dijkstra-all, longest-path-dag and prim. Examples first, then edge cases, then random graphs against
/// simple references written independently of the production code.
/// </summary>
public class GraphBatchBOperationsTests
{
    private const double Inf = double.PositiveInfinity;

    // ---------- random graphs (seed in, graph out) ----------

    private static Graph RandomDirected(DeterministicRandom rnd, int n, int percent, int minWeight = 1, int maxWeight = 9)
    {
        var edges = new List<(int From, int To, double Weight)>();
        for (int u = 0; u < n; u++)
            for (int v = 0; v < n; v++)
                if (u != v && rnd.Next(100) < percent)
                    edges.Add((u, v, rnd.Next(minWeight, maxWeight + 1)));
        return new Graph(n, edges);
    }

    private static Graph RandomUndirected(DeterministicRandom rnd, int n, int percent)
    {
        var edges = new List<(int From, int To, double Weight)>();
        for (int u = 0; u < n; u++)
            for (int v = u + 1; v < n; v++)
                if (rnd.Next(100) < percent)
                {
                    double w = rnd.Next(1, 10);
                    edges.Add((u, v, w));
                    edges.Add((v, u, w));
                }
        return new Graph(n, edges);
    }

    private static Graph RandomDag(DeterministicRandom rnd, int n, int percent)
    {
        var edges = new List<(int From, int To, double Weight)>();
        for (int u = 0; u < n; u++)
            for (int v = u + 1; v < n; v++)
                if (rnd.Next(100) < percent)
                    edges.Add((u, v, rnd.Next(-3, 10)));
        return new Graph(n, edges);
    }

    private static double[,] FloydWarshall(Graph g, bool undirected = false)
    {
        int n = g.NodeCount;
        var d = new double[n, n];
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++) d[i, j] = i == j ? 0 : Inf;
        foreach (var (u, v, w) in g.AllDirectedEdges())
        {
            d[u, v] = Math.Min(d[u, v], w);
            if (undirected) d[v, u] = Math.Min(d[v, u], w);
        }
        for (int k = 0; k < n; k++)
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    if (d[i, k] + d[k, j] < d[i, j]) d[i, j] = d[i, k] + d[k, j];
        return d;
    }

    private static T Value<T>(IOperation<Graph> operation, Graph graph) =>
        Assert.IsType<T>(operation.Execute(graph).Value);

    // ---------- bfs-levels ----------

    [Fact]
    public void BfsLevels_GroupsNodesByHopCount()
    {
        var graph = GraphTestData.Undirected(5, (0, 1), (0, 2), (1, 3));

        var result = Value<BfsLevelsResult>(new BfsLevelsOperation(0), graph);

        Assert.Equal(3, result.Levels.Count);
        Assert.Equal(new[] { 0 }, result.Levels[0]);
        Assert.Equal(new[] { 1, 2 }, result.Levels[1].OrderBy(x => x));
        Assert.Equal(new[] { 3 }, result.Levels[2]);
        Assert.Equal(4, result.Reached); // node 4 is isolated
        Assert.False(result.Truncated);
    }

    [Fact]
    public void BfsLevels_FollowsEdgesAsStored()
    {
        var result = Value<BfsLevelsResult>(new BfsLevelsOperation(1), GraphTestData.DirectedChain(4));

        Assert.Equal(new[] { 1, 2, 3 }, result.Levels.SelectMany(l => l));
    }

    [Fact]
    public void BfsLevels_RejectsBadStartNode()
    {
        Assert.Throws<ArgumentException>(() => new BfsLevelsOperation(3).Execute(GraphTestData.DirectedChain(3)));
        Assert.Throws<ArgumentException>(() => new BfsLevelsOperation(0).Execute(Graph.Empty(0)));
    }

    [Fact]
    public void BfsLevels_OnVeryDeepChain_CapsTheListButCountsEverything()
    {
        int n = DatasetLimits.MaxReturnedItems + 100;
        var result = Value<BfsLevelsResult>(new BfsLevelsOperation(0), GraphTestData.DirectedChain(n));

        Assert.Equal(n, result.Reached);
        Assert.True(result.Truncated);
        Assert.Equal(DatasetLimits.MaxReturnedItems, result.Levels.Sum(l => l.Count));
    }

    [Fact]
    public void BfsLevels_MatchesFloydWarshallHopCounts()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            int n = rnd.Next(1, 9);
            var graph = RandomDirected(rnd, n, 30);
            var hops = FloydWarshall(new Graph(n, graph.AllDirectedEdges().Select(e => (e.From, e.To, 1.0))));
            int start = rnd.Next(n);

            var result = Value<BfsLevelsResult>(new BfsLevelsOperation(start), graph);

            for (int level = 0; level < result.Levels.Count; level++)
                foreach (int node in result.Levels[level]) Assert.Equal(level, hops[start, node]);
            Assert.Equal(Enumerable.Range(0, n).Count(v => !double.IsPositiveInfinity(hops[start, v])), result.Reached);
        });
    }

    // ---------- dfs-times ----------

    [Fact]
    public void DfsTimes_ClassifiesTreeAndBackEdges()
    {
        var result = Value<DfsTimesResult>(new DfsTimesOperation(), GraphTestData.Directed(3, (0, 1), (1, 2), (2, 0)));

        Assert.Equal(new[] { 1, 2, 3 }, result.Discovery);
        Assert.Equal(new[] { 6, 5, 4 }, result.Finish);
        Assert.Equal((2, 1, 0, 0), (result.TreeEdges, result.BackEdges, result.ForwardEdges, result.CrossEdges));
    }

    [Fact]
    public void DfsTimes_ClassifiesForwardEdges()
    {
        var result = Value<DfsTimesResult>(new DfsTimesOperation(), GraphTestData.Directed(3, (0, 1), (1, 2), (0, 2)));

        Assert.Equal((2, 0, 1, 0), (result.TreeEdges, result.BackEdges, result.ForwardEdges, result.CrossEdges));
    }

    [Fact]
    public void DfsTimes_ClassifiesCrossEdges()
    {
        var result = Value<DfsTimesResult>(new DfsTimesOperation(), GraphTestData.Directed(3, (0, 1), (2, 1)));

        Assert.Equal((1, 0, 0, 1), (result.TreeEdges, result.BackEdges, result.ForwardEdges, result.CrossEdges));
    }

    [Fact]
    public void DfsTimes_SelfLoopIsABackEdge()
    {
        var result = Value<DfsTimesResult>(new DfsTimesOperation(), GraphTestData.Directed(1, (0, 0)));

        Assert.Equal(1, result.BackEdges);
    }

    [Fact]
    public void DfsTimes_EmitsOneEventPerEdgeAndTwoPerNode()
    {
        var graph = GraphTestData.Directed(3, (0, 1), (1, 2), (2, 0));

        var trace = new DfsTimesOperation().Execute(graph).Trace;

        Assert.Equal(3, trace.Count(e => e.StepType == "NodeEntered"));
        Assert.Equal(3, trace.Count(e => e.StepType == "NodeFinished"));
        Assert.Equal(3, trace.Count(e => e.StepType == "EdgeClassified"));
    }

    [Fact]
    public void DfsTimes_OnVeryDeepChain_DoesNotOverflowTheStack()
    {
        var result = Value<DfsTimesResult>(new DfsTimesOperation(), GraphTestData.DirectedChain(200_000));

        Assert.Equal(199_999, result.TreeEdges);
        Assert.True(result.Truncated);
    }

    [Fact]
    public void DfsTimes_ObeyTheParenthesisTheorem_AndEdgeKindsAddUp()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            int n = rnd.Next(1, 10);
            var graph = RandomDirected(rnd, n, 25);

            var result = Value<DfsTimesResult>(new DfsTimesOperation(), graph);

            var times = result.Discovery.Concat(result.Finish).OrderBy(t => t).ToArray();
            Assert.Equal(Enumerable.Range(1, 2 * n), times); // every time 1..2n used exactly once
            for (int a = 0; a < n; a++)
                for (int b = 0; b < n; b++)
                {
                    if (a == b) continue;
                    bool disjoint = result.Finish[a] < result.Discovery[b] || result.Finish[b] < result.Discovery[a];
                    bool nested = (result.Discovery[a] < result.Discovery[b] && result.Finish[b] < result.Finish[a])
                               || (result.Discovery[b] < result.Discovery[a] && result.Finish[a] < result.Finish[b]);
                    Assert.True(disjoint || nested);
                }
            Assert.Equal(graph.EdgeCount, result.TreeEdges + result.BackEdges + result.ForwardEdges + result.CrossEdges);
        });
    }

    // ---------- find-directed-cycle ----------

    [Fact]
    public void FindDirectedCycle_ReturnsTheNodesInOrder()
    {
        var graph = GraphTestData.Directed(4, (0, 1), (1, 2), (2, 3), (3, 1));

        var result = Value<CyclePathResult>(new FindDirectedCycleOperation(), graph);

        Assert.True(result.Found);
        Assert.Equal(3, result.Length);
        Assert.Equal(new[] { 1, 2, 3 }, result.Cycle);
    }

    [Fact]
    public void FindDirectedCycle_SelfLoopAndSymmetricPair()
    {
        Assert.Equal(new[] { 1 }, Value<CyclePathResult>(new FindDirectedCycleOperation(), GraphTestData.Directed(2, (1, 1))).Cycle);
        Assert.Equal(new[] { 0, 1 }, Value<CyclePathResult>(new FindDirectedCycleOperation(), GraphTestData.Undirected(2, (0, 1))).Cycle);
    }

    [Fact]
    public void FindDirectedCycle_AcyclicAndEmptyGraphsHaveNone()
    {
        var chain = Value<CyclePathResult>(new FindDirectedCycleOperation(), GraphTestData.DirectedChain(4));
        Assert.False(chain.Found);
        Assert.Empty(chain.Cycle);

        Assert.False(Value<CyclePathResult>(new FindDirectedCycleOperation(), Graph.Empty(0)).Found);
    }

    [Fact]
    public void FindDirectedCycle_OnVeryDeepChain_DoesNotOverflowTheStack()
    {
        var result = Value<CyclePathResult>(new FindDirectedCycleOperation(), GraphTestData.DirectedChain(200_000));

        Assert.False(result.Found);
    }

    [Fact]
    public void FindDirectedCycle_ReturnsARealCycle_ExactlyWhenTheGraphIsCyclic()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            var graph = RandomDirected(rnd, rnd.Next(1, 9), 20);

            var result = Value<CyclePathResult>(new FindDirectedCycleOperation(), graph);
            var sort = Value<TopologicalSortResult>(new TopologicalSortOperation(), graph);

            Assert.Equal(!sort.IsAcyclic, result.Found);
            if (!result.Found) return;
            Assert.Equal(result.Cycle.Count, result.Cycle.Distinct().Count());
            for (int i = 0; i < result.Cycle.Count; i++)
                graph.GetWeight(result.Cycle[i], result.Cycle[(i + 1) % result.Cycle.Count]); // throws if the edge is missing
        });
    }

    // ---------- kosaraju-scc ----------

    [Fact]
    public void Kosaraju_FindsTheExpectedComponents()
    {
        var graph = GraphTestData.Directed(5, (0, 1), (1, 2), (2, 0), (2, 3), (3, 4), (4, 3));

        var result = Value<SccResult>(new KosarajuComponentsOperation(), graph);

        Assert.Equal(2, result.ComponentCount);
        Assert.Equal(3, result.LargestComponentSize);
        Assert.Equal(new[] { 0, 1, 2 }, result.Components[0]);
        Assert.Equal(new[] { 3, 4 }, result.Components[1]);
    }

    [Fact]
    public void Kosaraju_OnVeryDeepChain_DoesNotOverflowTheStack()
    {
        var result = Value<SccResult>(new KosarajuComponentsOperation(), GraphTestData.DirectedChain(200_000));

        Assert.Equal(200_000, result.ComponentCount);
        Assert.True(result.Truncated);
    }

    [Fact]
    public void Kosaraju_AgreesWithTarjan()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            var graph = RandomDirected(rnd, rnd.Next(0, 12), 18);

            var kosaraju = Value<SccResult>(new KosarajuComponentsOperation(), graph);
            var tarjan = Value<SccResult>(new StronglyConnectedComponentsOperation(), graph);

            Assert.Equal(Canonical(tarjan), Canonical(kosaraju));
            Assert.Equal(tarjan.ComponentCount, kosaraju.ComponentCount);
            Assert.Equal(tarjan.LargestComponentSize, kosaraju.LargestComponentSize);
        });

        static string Canonical(SccResult r) =>
            string.Join("|", r.Components.Select(c => string.Join(",", c.OrderBy(x => x))).OrderBy(x => x, StringComparer.Ordinal));
    }

    // ---------- graph-metrics ----------

    [Fact]
    public void Metrics_PathGraph()
    {
        var result = Value<GraphMetricsResult>(new GraphMetricsOperation(),
            GraphTestData.Undirected(5, (0, 1), (1, 2), (2, 3), (3, 4)));

        Assert.True(result.Connected);
        Assert.Equal(4, result.Diameter);
        Assert.Equal(2, result.Radius);
        Assert.Equal(new[] { 2 }, result.Center);
        Assert.Equal(new[] { 0, 4 }, result.Periphery);
    }

    [Fact]
    public void Metrics_StarGraph()
    {
        var result = Value<GraphMetricsResult>(new GraphMetricsOperation(),
            GraphTestData.Undirected(4, (0, 1), (0, 2), (0, 3)));

        Assert.Equal((2, 1), (result.Diameter!.Value, result.Radius!.Value));
        Assert.Equal(new[] { 0 }, result.Center);
        Assert.Equal(new[] { 1, 2, 3 }, result.Periphery);
    }

    [Fact]
    public void Metrics_SingleNode_HasZeroDiameterAndRadius()
    {
        var result = Value<GraphMetricsResult>(new GraphMetricsOperation(), Graph.Empty(1));

        Assert.True(result.Connected);
        Assert.Equal((0, 0), (result.Diameter!.Value, result.Radius!.Value));
        Assert.Equal(new[] { 0 }, result.Center);
    }

    [Fact]
    public void Metrics_DisconnectedAndEmptyGraphs_AreNotConnected()
    {
        var disconnected = Value<GraphMetricsResult>(new GraphMetricsOperation(), GraphTestData.Undirected(3, (0, 1)));
        Assert.False(disconnected.Connected);
        Assert.Null(disconnected.Diameter);
        Assert.Null(disconnected.Radius);
        Assert.Empty(disconnected.Center);

        Assert.False(Value<GraphMetricsResult>(new GraphMetricsOperation(), Graph.Empty(0)).Connected);
    }

    [Fact]
    public void Metrics_MatchFloydWarshallEccentricities()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            int n = rnd.Next(1, 9);
            var graph = RandomUndirected(rnd, n, 45);
            var hops = FloydWarshall(new Graph(n, graph.AllDirectedEdges().Select(e => (e.From, e.To, 1.0))), undirected: true);

            var result = Value<GraphMetricsResult>(new GraphMetricsOperation(), graph);

            bool connected = Enumerable.Range(0, n).All(v => !double.IsPositiveInfinity(hops[0, v]));
            Assert.Equal(connected, result.Connected);
            if (!connected) return;

            var ecc = Enumerable.Range(0, n).Select(i => (int)Enumerable.Range(0, n).Max(j => hops[i, j])).ToArray();
            Assert.Equal(ecc.Max(), result.Diameter);
            Assert.Equal(ecc.Min(), result.Radius);
            Assert.Equal(Enumerable.Range(0, n).Where(i => ecc[i] == ecc.Min()), result.Center);
            Assert.Equal(Enumerable.Range(0, n).Where(i => ecc[i] == ecc.Max()), result.Periphery);
        });
    }

    // ---------- triangle-count ----------

    [Fact]
    public void Triangles_CompleteGraphOnFour()
    {
        var k4 = GraphTestData.Undirected(4, (0, 1), (0, 2), (0, 3), (1, 2), (1, 3), (2, 3));

        var result = Value<TriangleResult>(new TriangleCountOperation(), k4);

        Assert.Equal(4, result.Triangles);
        Assert.Equal(12, result.ConnectedTriples);
        Assert.Equal(1.0, result.Transitivity, 9);
    }

    [Fact]
    public void Triangles_TriangleWithAPendant()
    {
        var graph = GraphTestData.Undirected(4, (0, 1), (1, 2), (0, 2), (2, 3));

        var result = Value<TriangleResult>(new TriangleCountOperation(), graph);

        Assert.Equal(1, result.Triangles);
        Assert.Equal(5, result.ConnectedTriples);
        Assert.Equal(0.6, result.Transitivity, 9);
    }

    [Fact]
    public void Triangles_IgnoreDirectionDuplicatesAndSelfLoops()
    {
        var graph = GraphTestData.Directed(3, (0, 1), (1, 2), (2, 0), (0, 1), (1, 1));

        Assert.Equal(1, Value<TriangleResult>(new TriangleCountOperation(), graph).Triangles);
    }

    [Fact]
    public void Triangles_NoEdges_HaveZeroTransitivity()
    {
        var result = Value<TriangleResult>(new TriangleCountOperation(), Graph.Empty(5));

        Assert.Equal((0L, 0L, 0.0), (result.Triangles, result.ConnectedTriples, result.Transitivity));
    }

    [Fact]
    public void Triangles_MatchBruteForce()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            int n = rnd.Next(0, 11);
            var graph = RandomDirected(rnd, n, 30);
            var adjacent = new bool[n, n];
            foreach (var (u, v, _) in graph.AllDirectedEdges()) adjacent[u, v] = adjacent[v, u] = true;

            long expected = 0;
            for (int a = 0; a < n; a++)
                for (int b = a + 1; b < n; b++)
                    for (int c = b + 1; c < n; c++)
                        if (adjacent[a, b] && adjacent[b, c] && adjacent[a, c]) expected++;

            Assert.Equal(expected, Value<TriangleResult>(new TriangleCountOperation(), graph).Triangles);
        });
    }

    // ---------- k-core ----------

    [Fact]
    public void KCore_TriangleWithAPendant()
    {
        var graph = GraphTestData.Undirected(5, (0, 1), (1, 2), (0, 2), (2, 3));

        var result = Value<CoreResult>(new CoreDecompositionOperation(), graph);

        Assert.Equal(new[] { 2, 2, 2, 1, 0 }, result.CoreNumbers); // node 4 is isolated
        Assert.Equal(2, result.Degeneracy);
    }

    [Fact]
    public void KCore_CompleteGraphOnFour_IsA3Core()
    {
        var k4 = GraphTestData.Undirected(4, (0, 1), (0, 2), (0, 3), (1, 2), (1, 3), (2, 3));

        var result = Value<CoreResult>(new CoreDecompositionOperation(), k4);

        Assert.Equal(new[] { 3, 3, 3, 3 }, result.CoreNumbers);
        Assert.Equal(3, result.Degeneracy);
    }

    [Fact]
    public void KCore_EmptyGraph_HasDegeneracyZero()
    {
        var result = Value<CoreResult>(new CoreDecompositionOperation(), Graph.Empty(0));

        Assert.Equal(0, result.Degeneracy);
        Assert.Empty(result.CoreNumbers);
    }

    [Fact]
    public void KCore_MatchesTheDefinition()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            int n = rnd.Next(1, 11);
            var graph = RandomUndirected(rnd, n, 40);
            var adjacent = new bool[n, n];
            foreach (var (u, v, _) in graph.AllDirectedEdges()) adjacent[u, v] = adjacent[v, u] = true;

            // core(v) = the largest k for which v survives "remove every node with fewer than k neighbours" until stable
            var expected = new int[n];
            for (int k = 1; k <= n; k++)
            {
                var alive = Enumerable.Repeat(true, n).ToArray();
                bool changed = true;
                while (changed)
                {
                    changed = false;
                    for (int v = 0; v < n; v++)
                    {
                        if (!alive[v]) continue;
                        int degree = Enumerable.Range(0, n).Count(u => alive[u] && adjacent[v, u]);
                        if (degree < k) { alive[v] = false; changed = true; }
                    }
                }
                for (int v = 0; v < n; v++) if (alive[v]) expected[v] = k;
            }

            var result = Value<CoreResult>(new CoreDecompositionOperation(), graph);
            Assert.Equal(expected, result.CoreNumbers);
            Assert.Equal(expected.Max(), result.Degeneracy);
        });
    }

    // ---------- dijkstra-all ----------

    [Fact]
    public void DijkstraAll_GivesDistancesAndPreviousNodes()
    {
        var graph = new Graph(5, new (int, int, double)[] { (0, 1, 5), (0, 2, 1), (2, 1, 2), (1, 3, 1) });

        var result = Value<DistancesResult>(new DijkstraAllOperation(0), graph);

        Assert.Equal(new double?[] { 0, 3, 1, 4, null }, result.Distances);
        Assert.Equal(new[] { -1, 2, 0, 1, -1 }, result.Previous);
        Assert.Equal(4, result.Reached);
    }

    [Fact]
    public void DijkstraAll_RejectsNegativeNonFiniteAndOverflowingWeights()
    {
        Assert.Throws<ArgumentException>(() =>
            new DijkstraAllOperation(0).Execute(new Graph(2, new (int, int, double)[] { (0, 1, -1) })));
        Assert.Throws<ArgumentException>(() =>
            new DijkstraAllOperation(0).Execute(new Graph(2, new (int, int, double)[] { (0, 1, double.NaN) })));
        Assert.Throws<ArgumentException>(() =>
            new DijkstraAllOperation(0).Execute(new Graph(3, new (int, int, double)[] { (0, 1, 1e308), (1, 2, 1e308) })));
    }

    [Fact]
    public void DijkstraAll_RejectsBadStartNode()
    {
        Assert.Throws<ArgumentException>(() => new DijkstraAllOperation(9).Execute(Graph.Empty(2)));
    }

    [Fact]
    public void DijkstraAll_MatchesFloydWarshall_AndAgreesWithShortestPath()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            int n = rnd.Next(1, 9);
            var graph = RandomDirected(rnd, n, 35, minWeight: 0, maxWeight: 9);
            var reference = FloydWarshall(graph);
            int start = rnd.Next(n);

            var result = Value<DistancesResult>(new DijkstraAllOperation(start), graph);

            for (int v = 0; v < n; v++)
            {
                if (double.IsPositiveInfinity(reference[start, v])) { Assert.Null(result.Distances[v]); continue; }
                Assert.Equal(reference[start, v], result.Distances[v]!.Value, 9);
                Assert.Equal(reference[start, v], Value<ShortestPathResult>(new ShortestPathOperation(start, v), graph).TotalDistance, 9);
            }
        });
    }

    // ---------- longest-path-dag ----------

    [Fact]
    public void LongestPath_FindsTheCriticalPath()
    {
        var graph = new Graph(5, new (int, int, double)[] { (0, 1, 3), (0, 2, 2), (1, 3, 4), (2, 3, 1), (3, 4, 2) });

        var result = Value<LongestPathResult>(new LongestPathDagOperation(), graph);

        Assert.True(result.Acyclic);
        Assert.Equal(9, result.Length);
        Assert.Equal(new[] { 0, 1, 3, 4 }, result.Path);
    }

    [Fact]
    public void LongestPath_WithACycle_HasNoAnswer()
    {
        var result = Value<LongestPathResult>(new LongestPathDagOperation(), GraphTestData.Directed(2, (0, 1), (1, 0)));

        Assert.False(result.Acyclic);
        Assert.Empty(result.Path);
    }

    [Fact]
    public void LongestPath_NoEdgesOrOnlyNegativeEdges_IsASingleNode()
    {
        var noEdges = Value<LongestPathResult>(new LongestPathDagOperation(), Graph.Empty(3));
        Assert.Equal(0, noEdges.Length);
        Assert.Equal(new[] { 0 }, noEdges.Path);

        var negative = Value<LongestPathResult>(new LongestPathDagOperation(),
            new Graph(2, new (int, int, double)[] { (0, 1, -5) }));
        Assert.Equal(0, negative.Length);
        Assert.Equal(new[] { 0 }, negative.Path);

        Assert.Empty(Value<LongestPathResult>(new LongestPathDagOperation(), Graph.Empty(0)).Path);
    }

    [Fact]
    public void LongestPath_RejectsNonFiniteWeights()
    {
        Assert.Throws<ArgumentException>(() =>
            new LongestPathDagOperation().Execute(new Graph(2, new (int, int, double)[] { (0, 1, double.PositiveInfinity) })));
    }

    [Fact]
    public void LongestPath_OnVeryDeepChain_DoesNotOverflowTheStack()
    {
        var result = Value<LongestPathResult>(new LongestPathDagOperation(), GraphTestData.DirectedChain(200_000));

        Assert.Equal(199_999, result.Length);
        Assert.True(result.Truncated);
    }

    [Fact]
    public void LongestPath_MatchesADynamicProgrammingReference_AndThePathIsReal()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            int n = rnd.Next(1, 10);
            var graph = RandomDag(rnd, n, 40); // edges only go from lower to higher index, so index order is topological

            var best = new double[n];
            foreach (var (u, v, w) in graph.AllDirectedEdges().OrderBy(e => e.From))
                best[v] = Math.Max(best[v], best[u] + w);

            var result = Value<LongestPathResult>(new LongestPathDagOperation(), graph);

            Assert.True(result.Acyclic);
            Assert.Equal(best.Max(), result.Length, 9);
            double walked = 0;
            for (int i = 0; i + 1 < result.Path.Count; i++) walked += graph.GetWeight(result.Path[i], result.Path[i + 1]);
            Assert.Equal(result.Length, walked, 9);
        });
    }

    // ---------- prim ----------

    private static double TotalWeight(Graph graph) => graph.AllDirectedEdges().Sum(e => e.Weight) / 2;

    [Fact]
    public void Prim_ChoosesTheCheapestConnections()
    {
        var graph = new Graph(3, new (int, int, double)[] { (0, 1, 1), (1, 0, 1), (1, 2, 2), (2, 1, 2), (0, 2, 3), (2, 0, 3) });

        var outcome = new PrimOperation().Execute(graph);
        var result = Assert.IsType<PrimResult>(outcome.Value);

        Assert.True(result.IsSpanningTree);
        Assert.Equal(3, result.TotalWeight);
        Assert.Equal(2, result.EdgeCount);
        Assert.Equal(4, ((Graph)outcome.NewState!).EdgeCount); // each kept connection is stored both ways
    }

    [Fact]
    public void Prim_DisconnectedGraphGivesAForest()
    {
        var result = Assert.IsType<PrimResult>(new PrimOperation().Execute(GraphTestData.Undirected(4, (0, 1), (2, 3))).Value);

        Assert.False(result.IsSpanningTree);
        Assert.Equal(2, result.EdgeCount);
    }

    [Fact]
    public void Prim_PrefersTheCheaperOfTwoOpposingEdges()
    {
        var outcome = new PrimOperation().Execute(new Graph(2, new (int, int, double)[] { (0, 1, 5), (1, 0, 2) }));

        Assert.Equal(2, Assert.IsType<PrimResult>(outcome.Value).TotalWeight);
    }

    [Fact]
    public void Prim_EmptyGraphAndBadStart()
    {
        var empty = Assert.IsType<PrimResult>(new PrimOperation().Execute(Graph.Empty(0)).Value);
        Assert.False(empty.IsSpanningTree);
        Assert.Equal(0, empty.EdgeCount);

        Assert.Throws<ArgumentException>(() => new PrimOperation(5).Execute(Graph.Empty(2)));
    }

    [Fact]
    public void Prim_TheStartNodeIsTheFirstToJoin()
    {
        var graph = GraphTestData.Undirected(3, (0, 1), (1, 2));

        var first = new PrimOperation(2).Execute(graph).Trace.First(e => e.StepType == "EdgeAdded");

        var added = Assert.IsType<EdgeAddedPayload>(first.Payload);
        Assert.Equal(2, added.From);
    }

    [Fact]
    public void Prim_HasTheSameTotalWeightAsKruskal()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            int n = rnd.Next(1, 10);
            var graph = RandomUndirected(rnd, n, 45);

            var prim = new PrimOperation(rnd.Next(n)).Execute(graph);
            var kruskal = new MinimumSpanningTreeOperation().Execute(graph);

            Assert.Equal(TotalWeight((Graph)kruskal.NewState!), Assert.IsType<PrimResult>(prim.Value).TotalWeight, 9);
            Assert.Equal(TotalWeight((Graph)kruskal.NewState!), TotalWeight((Graph)prim.NewState!), 9);
            Assert.Equal((bool)kruskal.Value!, Assert.IsType<PrimResult>(prim.Value).IsSpanningTree);
        });
    }

    // ---------- the work budget ----------

    [Fact]
    public void EveryNewGraphOperation_IsInterruptedByTheWorkBudgetOnALargeGraph()
    {
        var big = GraphTestData.DirectedChain(200_000);
        IOperation<Graph>[] operations =
        [
            new BfsLevelsOperation(0), new DfsTimesOperation(), new FindDirectedCycleOperation(),
            new KosarajuComponentsOperation(), new GraphMetricsOperation(), new TriangleCountOperation(),
            new CoreDecompositionOperation(), new DijkstraAllOperation(0), new LongestPathDagOperation(), new PrimOperation()
        ];

        foreach (var operation in operations)
        {
            var context = new OperationContext(CancellationToken.None, null, maxWorkUnits: 100);
            Assert.Throws<OperationAbortedException>(() => operation.Execute(big, context));
        }
    }
}
