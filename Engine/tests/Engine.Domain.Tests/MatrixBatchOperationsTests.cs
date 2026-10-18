using CsCheck;
using Engine.Domain.Datasets;
using Engine.Domain.Operations;
using Xunit;
using static Engine.Domain.Operations.MatrixToGraphOperation;

namespace Engine.Domain.Tests;

/// <summary>
/// spiral-order, aggregate-region, max-subrectangle-sum, largest-rectangle, weighted-grid-path,
/// distance-transform, replace-value, threshold, roll, sort-lines, pad-matrix and tile-matrix.
/// Examples first, then edge cases, then random grids against brute-force references.
/// </summary>
public class MatrixBatchOperationsTests
{
    private static Matrix Random(DeterministicRandom rnd, int rows, int cols, int min, int max)
    {
        var m = new Matrix(rows, cols);
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++) m[r, c] = rnd.Next(min, max + 1);
        return m;
    }

    private static T Value<T>(IOperation<Matrix> operation, Matrix matrix) =>
        Assert.IsType<T>(operation.Execute(matrix).Value);

    private static int[][] Result(IOperation<Matrix> operation, Matrix matrix) =>
        MatrixTestData.Rows(Assert.IsType<Matrix>(operation.Execute(matrix).NewState));

    // ---------- spiral-order ----------

    [Theory]
    [InlineData(new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }, 3, new[] { 1, 2, 3, 6, 9, 8, 7, 4, 5 })]
    [InlineData(new[] { 1, 2, 3, 4, 5, 6 }, 2, new[] { 1, 2, 3, 6, 5, 4 })]
    [InlineData(new[] { 1, 2, 3, 4, 5, 6 }, 3, new[] { 1, 2, 4, 6, 5, 3 })]
    [InlineData(new[] { 1, 2, 3 }, 1, new[] { 1, 2, 3 })]
    [InlineData(new[] { 1, 2, 3 }, 3, new[] { 1, 2, 3 })]
    [InlineData(new[] { 7 }, 1, new[] { 7 })]
    public void Spiral_ReadsClockwiseFromTheTopLeft(int[] flat, int rows, int[] expected)
    {
        int cols = flat.Length / rows;
        var matrix = MatrixTestData.From(Enumerable.Range(0, rows).Select(r => flat.Skip(r * cols).Take(cols).ToArray()).ToArray());

        var result = Value<SpiralResult>(new SpiralOrderOperation(), matrix);

        Assert.Equal(expected, result.Values);
        Assert.Equal(flat.Length, result.Total);
        Assert.False(result.Truncated);
    }

    [Fact]
    public void Spiral_CapsTheListButCountsEveryCell()
    {
        var result = Value<SpiralResult>(new SpiralOrderOperation(), new Matrix(300, 300));

        Assert.Equal(DatasetLimits.MaxReturnedItems, result.Values.Count);
        Assert.Equal(90_000, result.Total);
        Assert.True(result.Truncated);
    }

    [Fact]
    public void Spiral_VisitsEveryCellExactlyOnce()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            int rows = rnd.Next(1, 8), cols = rnd.Next(1, 8);
            var matrix = new Matrix(rows, cols);
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++) matrix[r, c] = r * cols + c; // every value unique

            var result = Value<SpiralResult>(new SpiralOrderOperation(), matrix);

            Assert.Equal(Enumerable.Range(0, rows * cols), result.Values.OrderBy(v => v));
        });
    }

    // ---------- aggregate-region ----------

    [Fact]
    public void AggregateRegion_SummarisesTheRectangle()
    {
        var matrix = MatrixTestData.From([1, 2, 3], [4, 5, 6], [7, 8, 9]);

        var result = Value<RegionStatsResult>(new AggregateRegionOperation(1, 1, 2, 2), matrix);

        Assert.Equal(new RegionStatsResult(4, 28, 5, 9), result);
    }

    [Fact]
    public void AggregateRegion_RejectsRegionsOutsideTheGrid()
    {
        var matrix = new Matrix(3, 3);

        Assert.Throws<ArgumentException>(() => new AggregateRegionOperation(2, 2, 2, 2).Execute(matrix));
        Assert.Throws<ArgumentException>(() => new AggregateRegionOperation(0, 0, 0, 1).Execute(matrix));
        Assert.Throws<ArgumentException>(() => new AggregateRegionOperation(-1, 0, 1, 1).Execute(matrix));
    }

    [Fact]
    public void AggregateRegion_WholeGridAgreesWithAggregate()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            var matrix = Random(rnd, rnd.Next(1, 7), rnd.Next(1, 7), -50, 50);
            var whole = Value<AggregateResult>(new AggregateMatrixOperation("all"), matrix);

            var region = Value<RegionStatsResult>(new AggregateRegionOperation(0, 0, matrix.Rows, matrix.Columns), matrix);

            Assert.Equal((whole.Count, whole.Sum, whole.Min, whole.Max), (region.Count, region.Sum, region.Min, region.Max));
        });
    }

    // ---------- max-subrectangle-sum ----------

    [Fact]
    public void MaxSubrectangle_FindsTheBestRectangle()
    {
        var result = Value<SubrectangleResult>(new MaxSubrectangleSumOperation(), MatrixTestData.From([1, -2, 3], [-4, 5, -6]));

        Assert.Equal(new SubrectangleResult(5, 1, 1, 1, 1), result);
    }

    [Fact]
    public void MaxSubrectangle_AllNegative_ReturnsTheLargestSingleCell()
    {
        var result = Value<SubrectangleResult>(new MaxSubrectangleSumOperation(), MatrixTestData.From([-1, -2], [-3, -4]));

        Assert.Equal(new SubrectangleResult(-1, 0, 0, 1, 1), result);
    }

    [Fact]
    public void MaxSubrectangle_AllPositive_IsTheWholeGrid()
    {
        var result = Value<SubrectangleResult>(new MaxSubrectangleSumOperation(), MatrixTestData.From([1, 2], [3, 4]));

        Assert.Equal(new SubrectangleResult(10, 0, 0, 2, 2), result);
    }

    [Fact]
    public void MaxSubrectangle_MatchesBruteForce_OnWideAndTallGrids()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            int rows = rnd.Next(1, 6), cols = rnd.Next(1, 6);
            var matrix = Random(rnd, rows, cols, -5, 9);

            long best = long.MinValue;
            for (int r1 = 0; r1 < rows; r1++)
                for (int r2 = r1; r2 < rows; r2++)
                    for (int c1 = 0; c1 < cols; c1++)
                        for (int c2 = c1; c2 < cols; c2++)
                            best = Math.Max(best, Sum(matrix, r1, c1, r2 - r1 + 1, c2 - c1 + 1));

            var result = Value<SubrectangleResult>(new MaxSubrectangleSumOperation(), matrix);

            Assert.Equal(best, result.Sum);
            Assert.Equal(result.Sum, Sum(matrix, result.Row, result.Column, result.Height, result.Width)); // the rectangle is real
        });
    }

    private static long Sum(Matrix m, int row, int column, int height, int width)
    {
        long sum = 0;
        for (int r = row; r < row + height; r++)
            for (int c = column; c < column + width; c++) sum += m[r, c];
        return sum;
    }

    // ---------- largest-rectangle ----------

    [Fact]
    public void LargestRectangle_FindsTheBiggestBlockOfOnes()
    {
        var matrix = MatrixTestData.From([1, 1, 0], [1, 1, 1], [0, 1, 1]);

        var result = Value<LargestRectangleResult>(new LargestRectangleOperation(), matrix);

        Assert.Equal(new LargestRectangleResult(true, 4, 0, 0, 2, 2), result);
    }

    [Fact]
    public void LargestRectangle_WorksForAnyValue_AndReportsWhenNoneExists()
    {
        var matrix = MatrixTestData.From([5, 5, 5], [1, 2, 3]);

        Assert.Equal(new LargestRectangleResult(true, 3, 0, 0, 1, 3), Value<LargestRectangleResult>(new LargestRectangleOperation(5), matrix));
        Assert.False(Value<LargestRectangleResult>(new LargestRectangleOperation(9), matrix).Found);
    }

    [Fact]
    public void LargestRectangle_MatchesBruteForce()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            int rows = rnd.Next(1, 7), cols = rnd.Next(1, 7);
            var matrix = Random(rnd, rows, cols, 0, 1);

            int best = 0;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                    for (int h = 1; r + h <= rows; h++)
                        for (int w = 1; c + w <= cols; w++)
                            if (Sum(matrix, r, c, h, w) == h * w) best = Math.Max(best, h * w); // all ones

            var result = Value<LargestRectangleResult>(new LargestRectangleOperation(1), matrix);

            Assert.Equal(best, result.Area);
            Assert.Equal(best > 0, result.Found);
            if (result.Found)
                Assert.Equal(result.Area, Sum(matrix, result.Row, result.Column, result.Height, result.Width)); // really all ones
        });
    }

    // ---------- weighted-grid-path ----------

    [Fact]
    public void WeightedPath_TakesTheCheaperDetour()
    {
        var matrix = MatrixTestData.From([1, 1, 1], [9, 9, 1], [1, 1, 1]);

        var result = Value<WeightedGridPathResult>(new WeightedGridPathOperation(0, 0, 2, 0), matrix);

        Assert.True(result.Found);
        Assert.Equal(6, result.Cost);
        Assert.Equal(6, result.Length);
        Assert.Equal(new GridPosition(0, 0), result.Path![0]);
        Assert.Equal(new GridPosition(2, 0), result.Path[^1]);
    }

    [Fact]
    public void WeightedPath_NegativeCellsAreWalls()
    {
        var matrix = MatrixTestData.From([0, -1, 0], [0, -1, 0], [0, 0, 0]);

        var result = Value<WeightedGridPathResult>(new WeightedGridPathOperation(0, 0, 0, 2), matrix);

        Assert.True(result.Found);
        Assert.Equal(0, result.Cost);
        Assert.Equal(6, result.Length);

        Assert.False(Value<WeightedGridPathResult>(new WeightedGridPathOperation(0, 0, 0, 2), MatrixTestData.From([0, -1, 0])).Found);
        Assert.False(Value<WeightedGridPathResult>(new WeightedGridPathOperation(0, 0, 0, 1), MatrixTestData.From([0, -1, 0])).Found);
    }

    [Fact]
    public void WeightedPath_StartEqualsTarget_CostsNothing()
    {
        var result = Value<WeightedGridPathResult>(new WeightedGridPathOperation(1, 1, 1, 1), MatrixTestData.From([5, 5], [5, 5]));

        Assert.Equal((true, 0L, 0), (result.Found, result.Cost, result.Length));
        Assert.Equal(new[] { new GridPosition(1, 1) }, result.Path);
    }

    [Fact]
    public void WeightedPath_DiagonalsCanBeCheaper()
    {
        var matrix = MatrixTestData.From([0, 5], [5, 0]);

        Assert.Equal(5, Value<WeightedGridPathResult>(new WeightedGridPathOperation(0, 0, 1, 1), matrix).Cost);
        var diagonal = Value<WeightedGridPathResult>(new WeightedGridPathOperation(0, 0, 1, 1, diagonals: true), matrix);
        Assert.Equal((0L, 1), (diagonal.Cost, diagonal.Length));
    }

    [Fact]
    public void WeightedPath_RejectsCellsOutsideTheGrid()
    {
        Assert.Throws<ArgumentException>(() => new WeightedGridPathOperation(0, 0, 5, 5).Execute(new Matrix(2, 2)));
    }

    [Fact]
    public void WeightedPath_MatchesARelaxationReference_AndThePathIsReal()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            int rows = rnd.Next(1, 6), cols = rnd.Next(1, 6);
            var matrix = Random(rnd, rows, cols, -1, 6); // about one cell in eight is a wall
            int sr = rnd.Next(rows), sc = rnd.Next(cols), tr = rnd.Next(rows), tc = rnd.Next(cols);

            // reference: relax every cell against its neighbours until nothing improves
            var best = new long[rows, cols];
            for (int r = 0; r < rows; r++) for (int c = 0; c < cols; c++) best[r, c] = long.MaxValue;
            bool startOpen = matrix[sr, sc] >= 0;
            if (startOpen) best[sr, sc] = 0;
            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < cols; c++)
                    {
                        if (matrix[r, c] < 0) continue;
                        foreach (var (dr, dc) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
                        {
                            int nr = r + dr, nc = c + dc;
                            if ((uint)nr >= (uint)rows || (uint)nc >= (uint)cols || best[nr, nc] == long.MaxValue) continue;
                            if (best[nr, nc] + matrix[r, c] < best[r, c]) { best[r, c] = best[nr, nc] + matrix[r, c]; changed = true; }
                        }
                    }
            }

            var result = Value<WeightedGridPathResult>(new WeightedGridPathOperation(sr, sc, tr, tc), matrix);

            bool reachable = startOpen && matrix[tr, tc] >= 0 && best[tr, tc] != long.MaxValue;
            Assert.Equal(reachable, result.Found);
            if (!reachable) return;
            Assert.Equal(best[tr, tc], result.Cost);
            long walked = 0;
            for (int i = 1; i < result.Path!.Count; i++)
            {
                Assert.Equal(1, Math.Abs(result.Path[i].Row - result.Path[i - 1].Row) + Math.Abs(result.Path[i].Column - result.Path[i - 1].Column));
                walked += matrix[result.Path[i].Row, result.Path[i].Column];
            }
            Assert.Equal(result.Cost, walked);
        });
    }

    // ---------- distance-transform ----------

    [Fact]
    public void DistanceTransform_MeasuresStepsToTheNearestSource()
    {
        var matrix = MatrixTestData.From([0, 1, 1], [1, 1, 1], [1, 1, 0]);

        Assert.Equal(new[] { new[] { 0, 1, 2 }, new[] { 1, 2, 1 }, new[] { 2, 1, 0 } }, Result(new DistanceTransformOperation(), matrix));
        Assert.Equal(new[] { new[] { 0, 1, 2 }, new[] { 1, 1, 1 }, new[] { 2, 1, 0 } }, Result(new DistanceTransformOperation(0, diagonals: true), matrix));
    }

    [Fact]
    public void DistanceTransform_WithoutASource_LeavesTheGridAlone()
    {
        var matrix = MatrixTestData.From([7, 7], [7, 7]);

        Assert.Equal(MatrixTestData.Rows(matrix), Result(new DistanceTransformOperation(0), matrix));
    }

    [Fact]
    public void DistanceTransform_MatchesBruteForceManhattanDistance()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            int rows = rnd.Next(1, 7), cols = rnd.Next(1, 7);
            var matrix = Random(rnd, rows, cols, 0, 3);
            var sources = new List<(int, int)>();
            for (int r = 0; r < rows; r++) for (int c = 0; c < cols; c++) if (matrix[r, c] == 0) sources.Add((r, c));
            if (sources.Count == 0) return;

            var result = Result(new DistanceTransformOperation(), matrix);

            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                    Assert.Equal(sources.Min(s => Math.Abs(s.Item1 - r) + Math.Abs(s.Item2 - c)), result[r][c]);
        });
    }

    // ---------- replace-value / threshold ----------

    [Fact]
    public void ReplaceValue_ChangesMatchingCellsAndCountsThem()
    {
        var outcome = new ReplaceValueOperation(1, 9).Execute(MatrixTestData.From([1, 2], [1, 3]));

        Assert.Equal(new[] { new[] { 9, 2 }, new[] { 9, 3 } }, MatrixTestData.Rows((Matrix)outcome.NewState!));
        Assert.Equal(2, outcome.Value);
    }

    [Fact]
    public void ReplaceValue_SameValueOrNoMatch_ChangesNothing()
    {
        var matrix = MatrixTestData.From([1, 2], [1, 3]);

        Assert.Equal(0, new ReplaceValueOperation(1, 1).Execute(matrix).Value);
        Assert.Equal(0, new ReplaceValueOperation(8, 9).Execute(matrix).Value);
    }

    [Fact]
    public void Threshold_SplitsCellsAtTheThreshold()
    {
        var matrix = MatrixTestData.From([1, 2], [3, 4]);

        Assert.Equal(new[] { new[] { 0, 0 }, new[] { 5, 5 } }, Result(new ThresholdMatrixOperation(3, 0, 5), matrix));
        Assert.Equal(new[] { new[] { 0, 0 }, new[] { 1, 1 } }, Result(new ThresholdMatrixOperation(3), matrix));
    }

    // ---------- roll ----------

    [Fact]
    public void Roll_ShiftsCyclically()
    {
        var matrix = MatrixTestData.From([1, 2, 3], [4, 5, 6]);

        Assert.Equal(new[] { new[] { 6, 4, 5 }, new[] { 3, 1, 2 } }, Result(new RollMatrixOperation(1, 1), matrix));
        Assert.Equal(new[] { new[] { 4, 5, 6 }, new[] { 1, 2, 3 } }, Result(new RollMatrixOperation(-1, 0), matrix));
        Assert.Equal(MatrixTestData.Rows(matrix), Result(new RollMatrixOperation(2, 3), matrix));
    }

    [Fact]
    public void Roll_IsReversible_AndAcceptsAnyInteger()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            var matrix = Random(rnd, rnd.Next(1, 6), rnd.Next(1, 6), 0, 99);
            int a = seed % 1_000, b = (seed / 7) % 1_000; // small enough that negating cannot overflow

            var rolled = (Matrix)new RollMatrixOperation(a, b).Execute(matrix).NewState!;
            var back = (Matrix)new RollMatrixOperation(-a, -b).Execute(rolled).NewState!;

            Assert.Equal(MatrixTestData.Rows(matrix), MatrixTestData.Rows(back));
        });
        Assert.NotNull(new RollMatrixOperation(int.MinValue, int.MinValue).Execute(new Matrix(3, 3)).NewState);
    }

    // ---------- sort-lines ----------

    [Fact]
    public void SortLines_SortsInsideEveryRowOrColumn()
    {
        Assert.Equal(new[] { new[] { 1, 2, 3 }, new[] { 7, 8, 9 } },
            Result(new SortLinesOperation("row", "ascending"), MatrixTestData.From([3, 1, 2], [9, 8, 7])));
        Assert.Equal(new[] { new[] { 3, 2, 1 }, new[] { 9, 8, 7 } },
            Result(new SortLinesOperation("row", "descending"), MatrixTestData.From([3, 1, 2], [9, 8, 7])));
        Assert.Equal(new[] { new[] { 1, 1 }, new[] { 2, 5 }, new[] { 3, 9 } },
            Result(new SortLinesOperation("column", "ascending"), MatrixTestData.From([3, 1], [2, 9], [1, 5])));
    }

    [Fact]
    public void SortLines_RejectsUnknownAxisOrOrder()
    {
        Assert.Throws<ArgumentException>(() => new SortLinesOperation("diagonal"));
        Assert.Throws<ArgumentException>(() => new SortLinesOperation("row", "sideways"));
    }

    [Fact]
    public void SortLines_KeepsEachLinesValues()
    {
        Gen.Int.Sample(seed =>
        {
            var rnd = new DeterministicRandom(seed);
            var matrix = Random(rnd, rnd.Next(1, 6), rnd.Next(1, 6), -9, 9);

            var sorted = Result(new SortLinesOperation("row"), matrix);

            for (int r = 0; r < matrix.Rows; r++)
                Assert.Equal(Enumerable.Range(0, matrix.Columns).Select(c => matrix[r, c]).OrderBy(v => v), sorted[r]);
        });
    }

    // ---------- pad-matrix / tile-matrix ----------

    [Fact]
    public void Pad_AddsABorder()
    {
        var padded = Result(new PadMatrixOperation(1, 0, 1, 2, fill: 9), MatrixTestData.From([1, 2], [3, 4]));

        Assert.Equal(new[]
        {
            new[] { 9, 9, 9, 9, 9 },
            new[] { 9, 1, 2, 9, 9 },
            new[] { 9, 3, 4, 9, 9 }
        }, padded);
    }

    [Fact]
    public void Pad_RejectsNegativeAndOversizedPadding()
    {
        var matrix = new Matrix(2, 2);

        Assert.Throws<ArgumentException>(() => new PadMatrixOperation(-1, 0, 0, 0).Execute(matrix));
        Assert.Throws<ArgumentException>(() => new PadMatrixOperation(1_000_000, 0, 0, 0).Execute(matrix));
        Assert.Throws<ArgumentException>(() => new PadMatrixOperation(int.MaxValue, int.MaxValue, int.MaxValue, int.MaxValue).Execute(matrix));
    }

    [Fact]
    public void Tile_RepeatsTheGrid()
    {
        Assert.Equal(new[] { new[] { 1, 2, 1, 2, 1, 2 }, new[] { 1, 2, 1, 2, 1, 2 } },
            Result(new TileMatrixOperation(2, 3), MatrixTestData.From([1, 2])));
    }

    [Fact]
    public void Tile_RejectsZeroNegativeAndOversizedRepeats()
    {
        var matrix = new Matrix(2, 2);

        Assert.Throws<ArgumentException>(() => new TileMatrixOperation(0, 1).Execute(matrix));
        Assert.Throws<ArgumentException>(() => new TileMatrixOperation(1, -1).Execute(matrix));
        Assert.Throws<ArgumentException>(() => new TileMatrixOperation(int.MaxValue, int.MaxValue).Execute(matrix));
    }

    // ---------- the work budget ----------

    [Fact]
    public void EveryNewMatrixOperation_IsInterruptedByTheWorkBudgetOnALargeGrid()
    {
        var big = new Matrix(700, 700);
        IOperation<Matrix>[] operations =
        [
            new SpiralOrderOperation(), new AggregateRegionOperation(0, 0, 700, 700), new MaxSubrectangleSumOperation(),
            new LargestRectangleOperation(), new WeightedGridPathOperation(0, 0, 699, 699), new DistanceTransformOperation(),
            new ReplaceValueOperation(0, 1), new ThresholdMatrixOperation(1), new RollMatrixOperation(1, 1),
            new SortLinesOperation(), new PadMatrixOperation(1, 1, 1, 1), new TileMatrixOperation(1, 1)
        ];

        foreach (var operation in operations)
        {
            var context = new OperationContext(CancellationToken.None, null, maxWorkUnits: 100);
            Assert.Throws<OperationAbortedException>(() => operation.Execute(big, context));
        }
    }
}
