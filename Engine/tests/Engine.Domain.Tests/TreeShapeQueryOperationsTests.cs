using CsCheck;
using Engine.Domain.Datasets;
using Engine.Domain.Operations;
using Xunit;

namespace Engine.Domain.Tests;

/// <summary>tree-path, tree-is-balanced and tree-diameter.</summary>
public class TreeShapeQueryOperationsTests
{
    // ---------- path ----------

    [Fact]
    public void Path_ToPresentValue_ListsTheRouteAndDepth()
    {
        var result = Assert.IsType<TreePathResult>(new TreePathOperation(60).Execute(TreeTestData.Sample()).Value);

        Assert.True(result.Found);
        Assert.Equal(2, result.Depth);
        Assert.Equal(new[] { 50, 70, 60 }, result.Values);
        Assert.Equal(new[] { 0, 2, 5 }, result.Slots);
        Assert.False(result.Truncated);
    }

    [Fact]
    public void Path_ToRoot_HasDepthZero()
    {
        var result = Assert.IsType<TreePathResult>(new TreePathOperation(50).Execute(TreeTestData.Sample()).Value);

        Assert.Equal(0, result.Depth);
        Assert.Equal(new[] { 50 }, result.Values);
    }

    [Fact]
    public void Path_ToMissingValue_ReportsTheWalkedRoute()
    {
        var result = Assert.IsType<TreePathResult>(new TreePathOperation(65).Execute(TreeTestData.Sample()).Value);

        Assert.False(result.Found);
        Assert.Equal(-1, result.Depth);
        Assert.Equal(new[] { 50, 70, 60 }, result.Values);
    }

    [Fact]
    public void Path_OnEmptyTree_IsEmptyAndNotFound()
    {
        var result = Assert.IsType<TreePathResult>(new TreePathOperation(1).Execute(Tree.Empty()).Value);

        Assert.False(result.Found);
        Assert.Empty(result.Values);
        Assert.Empty(result.Slots);
    }

    [Fact]
    public void Path_OnVeryDeepChain_CapsTheListButReportsTheTrueDepth()
    {
        int n = DatasetLimits.MaxReturnedItems + 10;
        var result = Assert.IsType<TreePathResult>(new TreePathOperation(n - 1).Execute(TreeTestData.RightChain(n)).Value);

        Assert.Equal(n - 1, result.Depth);
        Assert.Equal(DatasetLimits.MaxReturnedItems, result.Values.Count);
        Assert.True(result.Truncated);
    }

    // ---------- is-balanced ----------

    private static BalanceResult Balance(Tree tree) =>
        Assert.IsType<BalanceResult>(new TreeIsBalancedOperation().Execute(tree).Value);

    [Fact]
    public void IsBalanced_PerfectTree_IsBalanced()
    {
        var result = Balance(TreeTestData.Sample());

        Assert.True(result.Balanced);
        Assert.Equal(3, result.Height);
        Assert.Null(result.UnbalancedNode);
    }

    [Fact]
    public void IsBalanced_EmptyAndSingle_AreBalanced()
    {
        Assert.True(Balance(Tree.Empty()).Balanced);
        Assert.Equal(0, Balance(Tree.Empty()).Height);
        Assert.Equal(1, Balance(TreeTestData.Build(5)).Height);
    }

    [Fact]
    public void IsBalanced_ChainOfThree_BreaksAtTheRoot()
    {
        var result = Balance(TreeTestData.Build(1, 2, 3));

        Assert.False(result.Balanced);
        Assert.Equal(3, result.Height);
        Assert.Equal(0, result.UnbalancedNode);
    }

    [Fact]
    public void IsBalanced_SlightlyLopsidedTreeIsStillBalanced()
    {
        Assert.True(Balance(TreeTestData.Build(2, 1, 3, 4)).Balanced); // 3 has one child on the right: difference 1 everywhere
    }

    [Fact]
    public void IsBalanced_ReportsTheDeepestViolationFirst()
    {
        // 10 -> left 5 -> left 3 -> left 1 (a left chain under a root with a healthy right side)
        var result = Balance(TreeTestData.Build(10, 20, 5, 3, 1));

        Assert.False(result.Balanced);
        Assert.Equal(2, result.UnbalancedNode); // slot of 5: its left side is 2 levels, its right side is empty
    }

    [Fact]
    public void IsBalanced_OnVeryDeepChain_DoesNotOverflowTheStack()
    {
        var result = Balance(TreeTestData.RightChain(200_000));

        Assert.False(result.Balanced);
        Assert.Equal(200_000, result.Height);
    }

    [Fact]
    public void IsBalanced_OnVeryDeepChain_IsInterruptedByTheWorkBudget()
    {
        var context = new OperationContext(CancellationToken.None, null, maxWorkUnits: 100);

        Assert.Throws<OperationAbortedException>(() =>
            new TreeIsBalancedOperation().Execute(TreeTestData.RightChain(200_000), context));
    }

    // ---------- diameter ----------

    private static TreeDiameterResult Diameter(Tree tree) =>
        Assert.IsType<TreeDiameterResult>(new TreeDiameterOperation().Execute(tree).Value);

    [Fact]
    public void Diameter_OfSampleTree_IsFourEdgesThroughTheRoot()
    {
        var result = Diameter(TreeTestData.Sample());

        Assert.Equal(4, result.Edges);
        Assert.Equal(0, result.ApexNode);
    }

    [Fact]
    public void Diameter_EmptySingleAndChain()
    {
        Assert.Equal(new TreeDiameterResult(0, null), Diameter(Tree.Empty()));
        Assert.Equal(new TreeDiameterResult(0, 0), Diameter(TreeTestData.Build(7)));
        Assert.Equal(4, Diameter(TreeTestData.Build(1, 2, 3, 4, 5)).Edges);
    }

    [Fact]
    public void Diameter_CanLieEntirelyInsideASubtree()
    {
        // root 100 with a single leaf on the right; a long zig-zag hangs off the left.
        var tree = TreeTestData.Build(100, 150, 50, 20, 70, 10, 30, 60, 80);
        Assert.Equal(Reference(tree), Diameter(tree).Edges);
    }

    [Fact]
    public void Diameter_MatchesARecursiveReference()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            var tree = TreeTestData.Build(Enumerable.Range(0, rnd.Next(0, 30)).Select(_ => rnd.Next(0, 50)).ToArray());

            Assert.Equal(Reference(tree), Diameter(tree).Edges);
        });
    }

    // returns (levels, diameter in edges) of the subtree, recursively; small trees only.
    private static int Reference(Tree tree)
    {
        (int Levels, int Edges) Walk(int? node)
        {
            if (node is not int n) return (0, 0);
            var l = Walk(tree.LeftChild(n));
            var r = Walk(tree.RightChild(n));
            return (Math.Max(l.Levels, r.Levels) + 1, Math.Max(Math.Max(l.Edges, r.Edges), l.Levels + r.Levels));
        }
        return Walk(tree.RootIndex).Edges;
    }
}
