using CsCheck;
using Engine.Domain.Datasets;
using Engine.Domain.Operations;
using Xunit;

namespace Engine.Domain.Tests;

/// <summary>
/// common-neighbors, k-hop-neighborhood, euler-check, girth, pagerank, transitive-closure, condensation,
/// complement-graph and merge-nodes. Examples first, then edge cases, then random graphs against simple
/// references written independently of the production code.
/// </summary>
public class GraphBatchCOperationsTests
{
    private static Graph RandomUndirected(DeterministicRandom rnd, int n, int percent)
    {
        var edges = new List<(int From, int To, double Weight)>();
        for (int u = 0; u < n; u++)
            for (int v = u + 1; v < n; v++)
                if (rnd.Next(100) < percent) { edges.Add((u, v, 1)); edges.Add((v, u, 1)); }
        return new Graph(n, edges);
    }

    private static Graph RandomDirected(DeterministicRandom rnd, int n, int percent)
    {
        var edges = new List<(int From, int To, double Weight)>();
        for (int u = 0; u < n; u++)
            for (int v = 0; v < n; v++)
                if (u != v && rnd.Next(100) < percent) edges.Add((u, v, 1));
        return new Graph(n, edges);
    }

    private static bool[,] Reach(Graph g)
    {
        int n = g.NodeCount;
        var r = new bool[n, n];
        foreach (var (u, v, _) in g.AllDirectedEdges()) r[u, v] = true;
        for (int k = 0; k < n; k++)
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    if (r[i, k] && r[k, j]) r[i, j] = true;
        return r;
    }

    private static T Value<T>(IOperation<Graph> operation, Graph graph) =>
        Assert.IsType<T>(operation.Execute(graph).Value);

    private static HashSet<(int, int)> Pairs(Graph g) =>
        g.AllDirectedEdges().Select(e => (e.From, e.To)).ToHashSet();

    // ---------- common-neighbors ----------

    [Fact]
    public void CommonNeighbors_FindsSharedNodesAndJaccard()
    {
        // 0 and 1 both touch 2 and 3; 0 also touches 4; 1 also touches 5
        var graph = GraphTestData.Undirected(6, (0, 2), (0, 3), (0, 4), (1, 2), (1, 3), (1, 5));
        var result = Value<CommonNeighborsResult>(new CommonNeighborsOperation(0, 1), graph);

        Assert.Equal(new[] { 2, 3 }, result.Common);
        Assert.Equal(4, result.UnionSize);
        Assert.Equal(0.5, result.Jaccard, 10);
    }

    [Fact]
    public void CommonNeighbors_OfIsolatedNodes_IsEmptyWithZeroJaccard()
    {
        var result = Value<CommonNeighborsResult>(new CommonNeighborsOperation(0, 1), Graph.Empty(2));

        Assert.Empty(result.Common);
        Assert.Equal(0, result.UnionSize);
        Assert.Equal(0.0, result.Jaccard);
    }

    [Fact]
    public void CommonNeighbors_RejectsBadNodes()
    {
        Assert.Throws<ArgumentException>(() => new CommonNeighborsOperation(0, 5).Execute(Graph.Empty(2)));
        Assert.Throws<ArgumentException>(() => new CommonNeighborsOperation(-1, 0).Execute(Graph.Empty(2)));
    }

    [Fact]
    public void CommonNeighbors_MatchesSetIntersection()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            int n = rnd.Next(2, 10);
            var graph = RandomUndirected(rnd, n, 40);
            int a = rnd.Next(n), b = rnd.Next(n);
            var na = Enumerable.Range(0, n).Where(v => v != a && Pairs(graph).Contains((a, v))).ToHashSet();
            var nb = Enumerable.Range(0, n).Where(v => v != b && Pairs(graph).Contains((b, v))).ToHashSet();

            var result = Value<CommonNeighborsResult>(new CommonNeighborsOperation(a, b), graph);

            Assert.Equal(na.Intersect(nb).OrderBy(x => x), result.Common);
            Assert.Equal(na.Union(nb).Count(), result.UnionSize);
        });
    }

    // ---------- k-hop-neighborhood ----------

    [Fact]
    public void KHop_ListsNodesNearestFirst()
    {
        var chain = GraphTestData.Undirected(5, (0, 1), (1, 2), (2, 3), (3, 4));
        var result = Value<NeighborhoodResult>(new KHopNeighborhoodOperation(0, 2), chain);

        Assert.Equal(new[] { 0, 1, 2 }, result.Nodes);
        Assert.Equal(3, result.Count);
    }

    [Fact]
    public void KHop_ZeroHops_IsJustTheStart()
    {
        var result = Value<NeighborhoodResult>(new KHopNeighborhoodOperation(2, 0), GraphTestData.Undirected(4, (0, 1), (1, 2)));

        Assert.Equal(new[] { 2 }, result.Nodes);
    }

    [Fact]
    public void KHop_FollowsEdgesAsStored()
    {
        var result = Value<NeighborhoodResult>(new KHopNeighborhoodOperation(1, 5), GraphTestData.Directed(3, (0, 1), (1, 2)));

        Assert.Equal(new[] { 1, 2 }, result.Nodes);
    }

    [Fact]
    public void KHop_RejectsNegativeHopsAndBadStart()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new KHopNeighborhoodOperation(0, -1).Execute(Graph.Empty(2)));
        Assert.Throws<ArgumentException>(() => new KHopNeighborhoodOperation(2, 1).Execute(Graph.Empty(2)));
    }

    [Fact]
    public void KHop_MatchesReachabilityWithinHopLimit()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            int n = rnd.Next(1, 9);
            var graph = RandomDirected(rnd, n, 25);
            int start = rnd.Next(n), hops = rnd.Next(0, 5);

            // reference: grow a frontier one hop per round
            var frontier = new HashSet<int> { start };
            var seen = new HashSet<int> { start };
            for (int round = 0; round < hops; round++)
            {
                var next = new HashSet<int>();
                foreach (var (u, v, _) in graph.AllDirectedEdges())
                    if (frontier.Contains(u) && seen.Add(v)) next.Add(v);
                frontier = next;
            }

            var result = Value<NeighborhoodResult>(new KHopNeighborhoodOperation(start, hops), graph);

            Assert.Equal(seen.OrderBy(x => x), result.Nodes.OrderBy(x => x));
        });
    }

    // ---------- euler-check ----------

    [Fact]
    public void EulerCheck_CycleHasACircuit()
    {
        var result = Value<EulerCheckResult>(new EulerCheckOperation(), GraphTestData.Undirected(4, (0, 1), (1, 2), (2, 3), (3, 0)));

        Assert.True(result.HasCircuit);
        Assert.True(result.HasPath);
        Assert.Empty(result.OddNodes);
    }

    [Fact]
    public void EulerCheck_ChainHasAPathButNoCircuit()
    {
        var result = Value<EulerCheckResult>(new EulerCheckOperation(), GraphTestData.Undirected(4, (0, 1), (1, 2), (2, 3)));

        Assert.False(result.HasCircuit);
        Assert.True(result.HasPath);
        Assert.Equal(new[] { 0, 3 }, result.OddNodes);
    }

    [Fact]
    public void EulerCheck_StarWithThreeLeavesHasNeither()
    {
        var result = Value<EulerCheckResult>(new EulerCheckOperation(), GraphTestData.Undirected(4, (0, 1), (0, 2), (0, 3)));

        Assert.False(result.HasCircuit);
        Assert.False(result.HasPath);
        Assert.Equal(4, result.OddNodeCount);
    }

    [Fact]
    public void EulerCheck_TwoSeparateCyclesAreNotConnected()
    {
        var graph = GraphTestData.Undirected(6, (0, 1), (1, 2), (2, 0), (3, 4), (4, 5), (5, 3));
        var result = Value<EulerCheckResult>(new EulerCheckOperation(), graph);

        Assert.False(result.ConnectedIgnoringIsolated);
        Assert.False(result.HasCircuit);
        Assert.False(result.HasPath);
    }

    [Fact]
    public void EulerCheck_IsolatedNodesDoNotMatter_AndEmptyGraphCounts()
    {
        var withIsolated = Value<EulerCheckResult>(new EulerCheckOperation(), GraphTestData.Undirected(5, (0, 1), (1, 2), (2, 0)));
        var empty = Value<EulerCheckResult>(new EulerCheckOperation(), Graph.Empty(3));

        Assert.True(withIsolated.HasCircuit);
        Assert.True(empty.HasCircuit);
        Assert.True(empty.HasPath);
    }

    // ---------- girth ----------

    [Fact]
    public void Girth_OfATriangleWithATail_IsThree()
    {
        var result = Value<GirthResult>(new GirthOperation(), GraphTestData.Undirected(5, (0, 1), (1, 2), (2, 0), (2, 3), (3, 4)));

        Assert.True(result.HasCycle);
        Assert.Equal(3, result.Girth);
        Assert.Equal(new[] { 0, 1, 2 }, result.Cycle.OrderBy(x => x));
    }

    [Fact]
    public void Girth_OfASquare_IsFour_AndListsTheCycleInOrder()
    {
        var result = Value<GirthResult>(new GirthOperation(), GraphTestData.Undirected(4, (0, 1), (1, 2), (2, 3), (3, 0)));

        Assert.Equal(4, result.Girth);
        Assert.Equal(4, result.Cycle.Count);
        for (int i = 0; i < 4; i++)
        {
            int a = result.Cycle[i], b = result.Cycle[(i + 1) % 4];
            Assert.Contains((a - b + 4) % 4, new[] { 1, 3 });
        }
    }

    [Fact]
    public void Girth_OfATree_HasNoCycle()
    {
        var result = Value<GirthResult>(new GirthOperation(), GraphTestData.Undirected(4, (0, 1), (1, 2), (1, 3)));

        Assert.False(result.HasCycle);
        Assert.Null(result.Girth);
        Assert.Empty(result.Cycle);
    }

    [Fact]
    public void Girth_IgnoresSelfLoopsAndParallelEdges()
    {
        var graph = new Graph(2, new (int, int, double)[] { (0, 0, 1), (0, 1, 1), (0, 1, 1), (1, 0, 1) });
        var result = Value<GirthResult>(new GirthOperation(), graph);

        Assert.False(result.HasCycle);
    }

    [Fact]
    public void Girth_MatchesShortestCycleBySubsetSearch()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            int n = rnd.Next(1, 8);
            var graph = RandomUndirected(rnd, n, 35);
            var adj = Pairs(graph);

            // reference: smallest k such that some k distinct nodes form a cycle in index order, found by DFS paths
            int best = int.MaxValue;
            for (int start = 0; start < n; start++)
            {
                void Walk(int node, int length, int visitedMask)
                {
                    for (int next = start; next < n; next++)
                    {
                        if (!adj.Contains((node, next))) continue;
                        if (next == start && length >= 3) best = Math.Min(best, length);
                        else if (next > start && (visitedMask & (1 << next)) == 0)
                            Walk(next, length + 1, visitedMask | (1 << next));
                    }
                }
                Walk(start, 1, 1 << start);
            }

            var result = Value<GirthResult>(new GirthOperation(), graph);

            if (best == int.MaxValue) Assert.False(result.HasCycle);
            else
            {
                Assert.Equal(best, result.Girth);
                Assert.Equal(best, result.Cycle.Distinct().Count());
                for (int i = 0; i < best; i++)
                    Assert.Contains((result.Cycle[i], result.Cycle[(i + 1) % best]), adj);
            }
        });
    }

    // ---------- pagerank ----------

    [Fact]
    public void PageRank_OfASymmetricCycle_IsUniform()
    {
        var result = Value<PageRankResult>(new PageRankOperation(), GraphTestData.Directed(4, (0, 1), (1, 2), (2, 3), (3, 0)));

        Assert.All(result.Ranks, rank => Assert.Equal(0.25, rank, 9));
        Assert.True(result.Converged);
    }

    [Fact]
    public void PageRank_RanksSumToOne_AndPopularNodeWins()
    {
        // everyone points at node 3
        var result = Value<PageRankResult>(new PageRankOperation(), GraphTestData.Directed(4, (0, 3), (1, 3), (2, 3)));

        Assert.Equal(1.0, result.Ranks.Sum(), 9);
        Assert.Equal(3, result.TopNode);
    }

    [Fact]
    public void PageRank_ZeroDamping_GivesEveryNodeTheSameRank()
    {
        var result = Value<PageRankResult>(new PageRankOperation(0.0), GraphTestData.Directed(3, (0, 1), (1, 2)));

        Assert.All(result.Ranks, rank => Assert.Equal(1.0 / 3, rank, 9));
    }

    [Fact]
    public void PageRank_EmptyGraph_HasNoRanks()
    {
        var result = Value<PageRankResult>(new PageRankOperation(), Graph.Empty(0));

        Assert.Empty(result.Ranks);
        Assert.Null(result.TopNode);
    }

    [Fact]
    public void PageRank_RejectsBadOptions()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PageRankOperation(1.0).Execute(Graph.Empty(2)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PageRankOperation(-0.1).Execute(Graph.Empty(2)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PageRankOperation(double.NaN).Execute(Graph.Empty(2)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PageRankOperation(0.85, 0).Execute(Graph.Empty(2)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PageRankOperation(0.85, int.MaxValue).Execute(Graph.Empty(2)));
    }

    [Fact]
    public void PageRank_RanksAlwaysSumToOneAndStayPositive()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            int n = rnd.Next(1, 10);
            var graph = RandomDirected(rnd, n, 25);

            var result = Value<PageRankResult>(new PageRankOperation(), graph);

            Assert.Equal(1.0, result.Ranks.Sum(), 8);
            Assert.All(result.Ranks, rank => Assert.True(rank > 0));
        });
    }

    // ---------- transitive-closure ----------

    [Fact]
    public void TransitiveClosure_OfAChain_AddsEveryForwardPair()
    {
        var run = new TransitiveClosureOperation().Execute(GraphTestData.Directed(4, (0, 1), (1, 2), (2, 3)));
        var closed = Assert.IsType<Graph>(run.NewState);
        var result = Assert.IsType<ClosureResult>(run.Value);

        Assert.Equal(new HashSet<(int, int)> { (0, 1), (0, 2), (0, 3), (1, 2), (1, 3), (2, 3) }, Pairs(closed));
        Assert.Equal((3, 6, 3), (result.EdgesBefore, result.EdgesAfter, result.EdgesAdded));
    }

    [Fact]
    public void TransitiveClosure_GivesNodesOnACycleASelfLoop()
    {
        var run = new TransitiveClosureOperation().Execute(GraphTestData.Directed(2, (0, 1), (1, 0)));

        Assert.Equal(new HashSet<(int, int)> { (0, 0), (0, 1), (1, 0), (1, 1) }, Pairs(Assert.IsType<Graph>(run.NewState)));
    }

    [Fact]
    public void TransitiveClosure_IsIdempotent()
    {
        var once = Assert.IsType<Graph>(new TransitiveClosureOperation().Execute(GraphTestData.Directed(5, (0, 1), (1, 2), (3, 2), (2, 4))).NewState);
        var twice = Assert.IsType<Graph>(new TransitiveClosureOperation().Execute(once).NewState);

        Assert.Equal(Pairs(once), Pairs(twice));
    }

    [Fact]
    public void TransitiveClosure_MatchesWarshall()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            int n = rnd.Next(1, 9);
            var graph = RandomDirected(rnd, n, 20);
            var reach = Reach(graph);

            var closed = Assert.IsType<Graph>(new TransitiveClosureOperation().Execute(graph).NewState);

            var expected = new HashSet<(int, int)>();
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    if (reach[i, j]) expected.Add((i, j));
            Assert.Equal(expected, Pairs(closed));
        });
    }

    // ---------- condensation ----------

    [Fact]
    public void Condensation_CollapsesEachCycleToOneNode()
    {
        // {0,1} -> {2,3} -> {4}
        var graph = GraphTestData.Directed(5, (0, 1), (1, 0), (1, 2), (2, 3), (3, 2), (3, 4));
        var run = new CondensationOperation().Execute(graph);
        var result = Assert.IsType<CondensationResult>(run.Value);
        var condensed = Assert.IsType<Graph>(run.NewState);

        Assert.Equal(3, result.Components);
        Assert.Equal(new[] { 0, 0, 1, 1, 2 }, result.ComponentOfNode);
        Assert.Equal(new HashSet<(int, int)> { (0, 1), (1, 2) }, Pairs(condensed));
    }

    [Fact]
    public void Condensation_MergesParallelComponentEdges()
    {
        var graph = GraphTestData.Directed(4, (0, 1), (1, 0), (0, 2), (1, 2), (2, 3), (2, 3));
        var run = new CondensationOperation().Execute(graph);

        Assert.Equal(2, Assert.IsType<CondensationResult>(run.Value).Edges);
        Assert.Equal(new HashSet<(int, int)> { (0, 1), (1, 2) }, Pairs(Assert.IsType<Graph>(run.NewState)));
    }

    [Fact]
    public void Condensation_IsAlwaysAcyclic()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            int n = rnd.Next(1, 10);
            var graph = RandomDirected(rnd, n, 25);

            var condensed = Assert.IsType<Graph>(new CondensationOperation().Execute(graph).NewState);
            var reach = Reach(condensed);

            for (int i = 0; i < condensed.NodeCount; i++) Assert.False(reach[i, i]);
        });
    }

    [Fact]
    public void Condensation_AgreesWithMutualReachability()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            int n = rnd.Next(1, 9);
            var graph = RandomDirected(rnd, n, 25);
            var reach = Reach(graph);

            var result = Assert.IsType<CondensationResult>(new CondensationOperation().Execute(graph).Value);

            for (int a = 0; a < n; a++)
                for (int b = 0; b < n; b++)
                    Assert.Equal(a == b || (reach[a, b] && reach[b, a]), result.ComponentOfNode[a] == result.ComponentOfNode[b]);
        });
    }

    // ---------- complement-graph ----------

    [Fact]
    public void Complement_OfAPath_JoinsTheMissingPairs()
    {
        var run = new ComplementGraphOperation().Execute(GraphTestData.Undirected(4, (0, 1), (1, 2), (2, 3)));
        var complement = Assert.IsType<Graph>(run.NewState);

        Assert.Equal(3, run.Value);
        Assert.Equal(new HashSet<(int, int)> { (0, 2), (2, 0), (0, 3), (3, 0), (1, 3), (3, 1) }, Pairs(complement));
    }

    [Fact]
    public void Complement_OfTheEmptyGraph_IsComplete_AndTwiceIsTheOriginal()
    {
        var complete = Assert.IsType<Graph>(new ComplementGraphOperation().Execute(Graph.Empty(4)).NewState);
        var back = Assert.IsType<Graph>(new ComplementGraphOperation().Execute(complete).NewState);

        Assert.Equal(12, complete.EdgeCount);
        Assert.Equal(0, back.EdgeCount);
    }

    [Fact]
    public void Complement_OfTooLargeAGraph_IsRefused()
    {
        Assert.Throws<ArgumentException>(() => new ComplementGraphOperation().Execute(Graph.Empty(2_000)));
    }

    [Fact]
    public void Complement_TwiceGivesBackTheSimpleUndirectedStructure()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            int n = rnd.Next(1, 9);
            var graph = RandomUndirected(rnd, n, 40);

            var once = Assert.IsType<Graph>(new ComplementGraphOperation().Execute(graph).NewState);
            var twice = Assert.IsType<Graph>(new ComplementGraphOperation().Execute(once).NewState);

            Assert.Equal(Pairs(graph), Pairs(twice));
            Assert.Equal(n * (n - 1), Pairs(graph).Count + Pairs(once).Count);
        });
    }

    // ---------- merge-nodes ----------

    [Fact]
    public void MergeNodes_MovesEdgesAndShiftsHigherIndices()
    {
        // 0-1, 1-2, 2-3: merge 2 into 0 -> nodes 0,1,2 (old 3 is now 2); edges 0-1, 1-0(from 1-2), 0-2(from 2-3)
        var run = new MergeNodesOperation(0, 2).Execute(GraphTestData.Undirected(4, (0, 1), (1, 2), (2, 3)));
        var merged = Assert.IsType<Graph>(run.NewState);
        var result = Assert.IsType<MergeNodesResult>(run.Value);

        Assert.Equal(3, merged.NodeCount);
        Assert.Equal(new HashSet<(int, int)> { (0, 1), (1, 0), (0, 2), (2, 0) }, Pairs(merged));
        Assert.Equal((0, 2, 0, 3), (result.Kept, result.Removed, result.SelfLoopsDropped, result.NewNodeCount));
    }

    [Fact]
    public void MergeNodes_OfJoinedNodes_DropsTheEdgeBetweenThem()
    {
        var run = new MergeNodesOperation(0, 1).Execute(GraphTestData.Undirected(3, (0, 1), (1, 2)));
        var result = Assert.IsType<MergeNodesResult>(run.Value);

        Assert.Equal(2, result.SelfLoopsDropped); // 0->1 and 1->0
        Assert.Equal(new HashSet<(int, int)> { (0, 1), (1, 0) }, Pairs(Assert.IsType<Graph>(run.NewState)));
    }

    [Fact]
    public void MergeNodes_KeepsExistingSelfLoops()
    {
        var run = new MergeNodesOperation(0, 1).Execute(new Graph(2, new (int, int, double)[] { (1, 1, 5) }));

        Assert.Equal(new HashSet<(int, int)> { (0, 0) }, Pairs(Assert.IsType<Graph>(run.NewState)));
    }

    [Fact]
    public void MergeNodes_KeptIndexShiftsWhenTheRemovedNodeIsBelowIt()
    {
        var result = Value<MergeNodesResult>(new MergeNodesOperation(2, 0), Graph.Empty(3));

        Assert.Equal(1, result.Kept);
    }

    [Fact]
    public void MergeNodes_RejectsSameOrMissingNodes()
    {
        Assert.Throws<ArgumentException>(() => new MergeNodesOperation(1, 1).Execute(Graph.Empty(3)));
        Assert.Throws<ArgumentException>(() => new MergeNodesOperation(0, 3).Execute(Graph.Empty(3)));
    }

    [Fact]
    public void MergeNodes_PreservesEveryEdgeExceptTheMergedOnes()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            int n = rnd.Next(2, 9);
            var graph = RandomDirected(rnd, n, 30);
            int keep = rnd.Next(n), remove = rnd.Next(n);
            if (keep == remove) remove = (remove + 1) % n;

            var run = new MergeNodesOperation(keep, remove).Execute(graph);
            var result = Assert.IsType<MergeNodesResult>(run.Value);
            var merged = Assert.IsType<Graph>(run.NewState);

            int between = graph.AllDirectedEdges().Count(e => (e.From == keep && e.To == remove) || (e.From == remove && e.To == keep));
            Assert.Equal(between, result.SelfLoopsDropped);
            Assert.Equal(graph.EdgeCount - between, merged.EdgeCount);
            Assert.Equal(n - 1, merged.NodeCount);
        });
    }
}
