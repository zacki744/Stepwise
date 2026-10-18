using CsCheck;
using Engine.Domain.Datasets;
using Engine.Domain.Operations;
using Xunit;

namespace Engine.Domain.Tests;

/// <summary>floor, ceiling, predecessor, successor, range count/list and rank. Sample tree: 20 30 40 50 60 70 80.</summary>
public class TreeOrderQueryOperationsTests
{
    private static TreeBoundResult Bound(TreeBoundKind kind, int value, Tree? tree = null) =>
        Assert.IsType<TreeBoundResult>(new TreeBoundOperation(value, kind).Execute(tree ?? TreeTestData.Sample()).Value);

    // ---------- floor / ceiling / predecessor / successor ----------

    [Theory]
    [InlineData(TreeBoundKind.Floor, 45, 40)]
    [InlineData(TreeBoundKind.Floor, 50, 50)]
    [InlineData(TreeBoundKind.Floor, 100, 80)]
    [InlineData(TreeBoundKind.Floor, 19, null)]
    [InlineData(TreeBoundKind.Ceiling, 45, 50)]
    [InlineData(TreeBoundKind.Ceiling, 50, 50)]
    [InlineData(TreeBoundKind.Ceiling, 0, 20)]
    [InlineData(TreeBoundKind.Ceiling, 81, null)]
    [InlineData(TreeBoundKind.Predecessor, 50, 40)]
    [InlineData(TreeBoundKind.Predecessor, 45, 40)]
    [InlineData(TreeBoundKind.Predecessor, 20, null)]
    [InlineData(TreeBoundKind.Predecessor, 100, 80)]
    [InlineData(TreeBoundKind.Successor, 50, 60)]
    [InlineData(TreeBoundKind.Successor, 45, 50)]
    [InlineData(TreeBoundKind.Successor, 80, null)]
    [InlineData(TreeBoundKind.Successor, 0, 20)]
    public void Bound_OnSampleTree_GivesTheSortedNeighbour(TreeBoundKind kind, int value, int? expected)
    {
        var result = Bound(kind, value);

        Assert.Equal(expected is not null, result.Found);
        Assert.Equal(expected, result.Value);
        Assert.Equal(expected is null, result.NodeIndex is null);
    }

    [Fact]
    public void Bound_ReportsTheSlotOfTheFoundNode()
    {
        Assert.Equal(4, Bound(TreeBoundKind.Floor, 45).NodeIndex); // 40 was the fifth insert
    }

    [Fact]
    public void Bound_OnEmptyTree_FindsNothing()
    {
        foreach (var kind in Enum.GetValues<TreeBoundKind>())
        {
            var result = Bound(kind, 5, Tree.Empty());
            Assert.False(result.Found);
            Assert.Equal(0, result.Comparisons);
        }
    }

    [Fact]
    public void Bound_EachKindHasItsOwnOperationId()
    {
        var ids = Enum.GetValues<TreeBoundKind>().Select(k => new TreeBoundOperation(1, k).Metadata.OperationId).ToList();
        Assert.Equal(new[] { "tree-floor", "tree-ceiling", "tree-predecessor", "tree-successor" }, ids);
    }

    [Fact]
    public void Bound_OnVeryDeepChain_IsInterruptedByTheWorkBudget()
    {
        var context = new OperationContext(CancellationToken.None, null, maxWorkUnits: 100);

        Assert.Throws<OperationAbortedException>(() =>
            new TreeBoundOperation(199_999, TreeBoundKind.Floor).Execute(TreeTestData.RightChain(200_000), context));
    }

    [Fact]
    public void Bound_MatchesASortedListReference_EvenWithDuplicates()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            var values = Enumerable.Range(0, rnd.Next(0, 25)).Select(_ => rnd.Next(0, 20)).ToArray();
            var tree = TreeTestData.Build(values);
            var sorted = values.OrderBy(v => v).ToArray();

            for (int probe = -2; probe <= 22; probe++)
            {
                Assert.Equal(sorted.Where(v => v <= probe).Select(v => (int?)v).LastOrDefault(),
                    Bound(TreeBoundKind.Floor, probe, tree).Value);
                Assert.Equal(sorted.Where(v => v >= probe).Select(v => (int?)v).FirstOrDefault(),
                    Bound(TreeBoundKind.Ceiling, probe, tree).Value);
                Assert.Equal(sorted.Where(v => v < probe).Select(v => (int?)v).LastOrDefault(),
                    Bound(TreeBoundKind.Predecessor, probe, tree).Value);
                Assert.Equal(sorted.Where(v => v > probe).Select(v => (int?)v).FirstOrDefault(),
                    Bound(TreeBoundKind.Successor, probe, tree).Value);
            }
        });
    }

    // ---------- range count / list ----------

    [Fact]
    public void RangeCount_CountsBothEndsInclusive()
    {
        Assert.Equal(4, new TreeRangeCountOperation(25, 65).Execute(TreeTestData.Sample()).Value);
        Assert.Equal(1, new TreeRangeCountOperation(50, 50).Execute(TreeTestData.Sample()).Value);
        Assert.Equal(0, new TreeRangeCountOperation(90, 100).Execute(TreeTestData.Sample()).Value);
        Assert.Equal(7, new TreeRangeCountOperation(int.MinValue, int.MaxValue).Execute(TreeTestData.Sample()).Value);
        Assert.Equal(0, new TreeRangeCountOperation(0, 100).Execute(Tree.Empty()).Value);
    }

    [Fact]
    public void RangeCount_CountsDuplicatesSeparately()
    {
        Assert.Equal(3, new TreeRangeCountOperation(5, 5).Execute(TreeTestData.Build(5, 3, 5, 8, 5)).Value);
    }

    [Fact]
    public void RangeList_ReturnsAscendingValues()
    {
        var result = Assert.IsType<RangeListResult>(new TreeRangeListOperation(25, 65).Execute(TreeTestData.Sample()).Value);

        Assert.Equal(new[] { 30, 40, 50, 60 }, result.Values);
        Assert.Equal(4, result.TotalCount);
        Assert.False(result.Truncated);
    }

    [Fact]
    public void RangeOperations_RejectLowAboveHigh()
    {
        Assert.Throws<ArgumentException>(() => new TreeRangeCountOperation(2, 1));
        Assert.Throws<ArgumentException>(() => new TreeRangeListOperation(2, 1));
    }

    [Fact]
    public void RangeList_CapsTheListButKeepsTheExactTotal()
    {
        int n = DatasetLimits.MaxReturnedItems + 5;
        var result = Assert.IsType<RangeListResult>(
            new TreeRangeListOperation(0, n).Execute(TreeTestData.RightChain(n)).Value);

        Assert.Equal(DatasetLimits.MaxReturnedItems, result.Values.Count);
        Assert.Equal(n, result.TotalCount);
        Assert.True(result.Truncated);
    }

    [Fact]
    public void RangeCount_OnVeryDeepChain_IsInterruptedByTheWorkBudget()
    {
        var context = new OperationContext(CancellationToken.None, null, maxWorkUnits: 100);

        Assert.Throws<OperationAbortedException>(() =>
            new TreeRangeCountOperation(0, 199_999).Execute(TreeTestData.RightChain(200_000), context));
    }

    [Fact]
    public void Range_MatchesACountingReference()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            var values = Enumerable.Range(0, rnd.Next(0, 30)).Select(_ => rnd.Next(0, 25)).ToArray();
            var tree = TreeTestData.Build(values);
            int low = rnd.Next(-3, 25), high = low + rnd.Next(0, 15);

            var expected = values.Where(v => v >= low && v <= high).OrderBy(v => v).ToArray();
            Assert.Equal(expected.Length, new TreeRangeCountOperation(low, high).Execute(tree).Value);
            Assert.Equal(expected, ((RangeListResult)new TreeRangeListOperation(low, high).Execute(tree).Value!).Values);
        });
    }

    // ---------- rank ----------

    [Theory]
    [InlineData(50, 3)]
    [InlineData(45, 3)]
    [InlineData(20, 0)]
    [InlineData(100, 7)]
    [InlineData(int.MinValue, 0)]
    [InlineData(int.MaxValue, 7)]
    public void Rank_CountsStrictlySmallerValues(int value, int expected)
    {
        Assert.Equal(expected, new TreeRankOperation(value).Execute(TreeTestData.Sample()).Value);
    }

    [Fact]
    public void Rank_MatchesAReference_AndAgreesWithKthSmallest()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            var values = Enumerable.Range(0, rnd.Next(1, 25)).Select(_ => rnd.Next(0, 20)).ToArray();
            var tree = TreeTestData.Build(values);

            int probe = rnd.Next(-2, 22);
            Assert.Equal(values.Count(v => v < probe), new TreeRankOperation(probe).Execute(tree).Value);
        });
    }
}
