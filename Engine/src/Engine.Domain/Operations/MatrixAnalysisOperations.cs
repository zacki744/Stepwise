using Engine.Domain.Datasets;
using Engine.Domain.Tracing;
using static Engine.Domain.Operations.MatrixToGraphOperation;

namespace Engine.Domain.Operations;

public sealed record CellReadPayload(int Row, int Column, int Position);
public sealed record SpiralResult(IReadOnlyList<int> Values, int Total, bool Truncated);

public sealed record RegionAggregatedPayload(int Row, int Column, int Height, int Width, long Sum);
public sealed record RegionStatsResult(long Count, long Sum, int Min, int Max);

public sealed record SubrectanglePayload(int Row, int Column, int Height, int Width, long Sum);
public sealed record SubrectangleResult(long Sum, int Row, int Column, int Height, int Width);

public sealed record RectangleFoundPayload(int Row, int Column, int Height, int Width, int Area);
public sealed record LargestRectangleResult(bool Found, int Area, int Row, int Column, int Height, int Width);

public sealed record CellSettledPayload(int Row, int Column, long Cost);
public sealed record WeightedGridPathResult(bool Found, long Cost, int Length, IReadOnlyList<GridPosition>? Path, bool PathOmitted);

/// <summary>The values in clockwise spiral order, starting at the top-left cell and winding inwards. Values are capped at DatasetLimits.MaxReturnedItems (Total is exact).</summary>
public sealed class SpiralOrderOperation : IOperation<Matrix>
{
    public OperationMetadata Metadata { get; } = new("spiral-order", StateEffect.ProducesValue);

    public OperationExecutionResult Execute(Matrix input, OperationContext context)
    {
        var trace = new TraceRecorder(context);
        var values = new List<int>();
        int top = 0, bottom = input.Rows - 1, left = 0, right = input.Columns - 1, position = 0;

        void Visit(int r, int c)
        {
            position++;
            int v = input[r, c];
            if (values.Count < DatasetLimits.MaxReturnedItems) values.Add(v);
            trace.Add(new DomainStepEvent("CellRead", $"#{position}: ({r},{c}) = {v}", new CellReadPayload(r, c, position)));
        }

        while (top <= bottom && left <= right)
        {
            for (int c = left; c <= right; c++) Visit(top, c);
            for (int r = top + 1; r <= bottom; r++) Visit(r, right);
            if (top < bottom) for (int c = right - 1; c >= left; c--) Visit(bottom, c);
            if (left < right) for (int r = bottom - 1; r > top; r--) Visit(r, left);
            top++; bottom--; left++; right--;
        }

        return new OperationExecutionResult(true, null, new SpiralResult(values, position, position > values.Count), trace, null);
    }
}

/// <summary>Count, sum, minimum and maximum over a rectangle of cells (sum is 64-bit, so it cannot overflow).</summary>
public sealed class AggregateRegionOperation(int row, int column, int height, int width) : IOperation<Matrix>
{
    public OperationMetadata Metadata { get; } = new("aggregate-region", StateEffect.ProducesValue);

    public OperationExecutionResult Execute(Matrix input, OperationContext context)
    {
        input.EnsureRegion(row, column, height, width);
        context.Checkpoint((long)height * width);

        long sum = 0;
        int min = int.MaxValue, max = int.MinValue;
        for (int r = row; r < row + height; r++)
            for (int c = column; c < column + width; c++)
            {
                int v = input[r, c];
                sum += v;
                if (v < min) min = v;
                if (v > max) max = v;
            }

        var trace = new TraceRecorder(context);
        trace.Add(new DomainStepEvent("RegionAggregated", $"{height}x{width} at ({row},{column}): sum {sum}, min {min}, max {max}",
            new RegionAggregatedPayload(row, column, height, width, sum)));
        return new OperationExecutionResult(true, null, new RegionStatsResult((long)height * width, sum, min, max), trace, null);
    }
}

/// <summary>
/// The non-empty rectangle of cells with the largest sum (values may be negative; when all are negative the answer
/// is the single largest cell). Pairs up the shorter side and runs Kadane's algorithm along the longer one, so cost is
/// shorter² x longer and the work budget limits how big a grid this accepts. Ties go to the rectangle found first.
/// </summary>
public sealed class MaxSubrectangleSumOperation : IOperation<Matrix>
{
    public OperationMetadata Metadata { get; } = new("max-subrectangle-sum", StateEffect.ProducesValue);

    public OperationExecutionResult Execute(Matrix input, OperationContext context)
    {
        int rows = input.Rows, cols = input.Columns;
        bool pairRows = rows <= cols;
        int lines = pairRows ? rows : cols; // the side we pair up
        int span = pairRows ? cols : rows;  // the side Kadane runs along
        int At(int line, int k) => pairRows ? input[line, k] : input[k, line];

        var trace = new TraceRecorder(context);
        var sums = new long[span];
        bool any = false;
        long best = 0;
        int bestRow = 0, bestColumn = 0, bestHeight = 1, bestWidth = 1;

        for (int a = 0; a < lines; a++)
        {
            Array.Clear(sums);
            for (int b = a; b < lines; b++)
            {
                context.Checkpoint(span);
                long current = 0;
                int currentStart = 0;
                for (int k = 0; k < span; k++)
                {
                    sums[k] += At(b, k);
                    if (k == 0 || current < 0) { current = sums[k]; currentStart = k; }
                    else current += sums[k];

                    if (any && current <= best) continue;
                    any = true;
                    best = current;
                    (bestRow, bestColumn, bestHeight, bestWidth) = pairRows
                        ? (a, currentStart, b - a + 1, k - currentStart + 1)
                        : (currentStart, a, k - currentStart + 1, b - a + 1);
                    trace.Add(new DomainStepEvent("RectangleImproved",
                        $"{bestHeight}x{bestWidth} at ({bestRow},{bestColumn}) has sum {best}",
                        new SubrectanglePayload(bestRow, bestColumn, bestHeight, bestWidth, best)));
                }
            }
        }

        return new OperationExecutionResult(true, null,
            new SubrectangleResult(best, bestRow, bestColumn, bestHeight, bestWidth), trace, null);
    }
}

/// <summary>
/// The largest rectangle made only of cells equal to `value` (default 1), by area. Row-by-row histogram with a stack,
/// O(rows x columns). Found = false when no cell holds the value. Ties go to the rectangle found first.
/// </summary>
public sealed class LargestRectangleOperation(int value = 1) : IOperation<Matrix>
{
    public OperationMetadata Metadata { get; } = new("largest-rectangle", StateEffect.ProducesValue);

    public OperationExecutionResult Execute(Matrix input, OperationContext context)
    {
        int rows = input.Rows, cols = input.Columns;
        context.Checkpoint((long)rows * cols);

        var trace = new TraceRecorder(context);
        var heights = new int[cols + 1]; // the last slot stays 0 and flushes the stack
        var stack = new Stack<int>();
        int bestArea = 0, bestRow = 0, bestColumn = 0, bestHeight = 0, bestWidth = 0;

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
                heights[c] = input[r, c] == value ? heights[c] + 1 : 0;

            stack.Clear();
            for (int c = 0; c <= cols; c++)
            {
                while (stack.Count > 0 && heights[stack.Peek()] >= heights[c])
                {
                    int height = heights[stack.Pop()];
                    int left = stack.Count == 0 ? 0 : stack.Peek() + 1;
                    int width = c - left;
                    long area = (long)height * width;
                    if (area > bestArea)
                    {
                        bestArea = (int)area;
                        (bestRow, bestColumn, bestHeight, bestWidth) = (r - height + 1, left, height, width);
                        trace.Add(new DomainStepEvent("RectangleImproved",
                            $"{height}x{width} at ({bestRow},{bestColumn}) of {value}s, area {bestArea}",
                            new RectangleFoundPayload(bestRow, bestColumn, height, width, bestArea)));
                    }
                }
                stack.Push(c);
            }
        }

        if (bestArea == 0)
        {
            trace.Add(new DomainStepEvent("NoRectangle", $"No cell holds {value}"));
            return new OperationExecutionResult(true, null, new LargestRectangleResult(false, 0, 0, 0, 0, 0), trace, null);
        }
        return new OperationExecutionResult(true, null,
            new LargestRectangleResult(true, bestArea, bestRow, bestColumn, bestHeight, bestWidth), trace, null);
    }
}

/// <summary>
/// Cheapest route between two cells on a weighted grid (Dijkstra). Entering a cell costs its value (0 is allowed; the start cell
/// costs nothing); a negative cell is a wall. Moves are 4-directional, or 8 with `diagonals`. Cost is 64-bit. Ties are broken by
/// cell position for determinism. Compare grid-shortest-path, where every move costs 1 and any non-zero cell is a wall.
/// </summary>
public sealed class WeightedGridPathOperation(
    int startRow, int startColumn, int targetRow, int targetColumn, bool diagonals = false) : IOperation<Matrix>
{
    public OperationMetadata Metadata { get; } = new("weighted-grid-path", StateEffect.ProducesValue);

    public OperationExecutionResult Execute(Matrix input, OperationContext context)
    {
        input.EnsureCell(startRow, startColumn);
        input.EnsureCell(targetRow, targetColumn);

        var trace = new TraceRecorder(context);
        var notFound = new OperationExecutionResult(true, null, new WeightedGridPathResult(false, 0, 0, null, false), trace, null);

        if (input[startRow, startColumn] < 0 || input[targetRow, targetColumn] < 0)
        {
            trace.Add(new DomainStepEvent("EndpointBlocked", "The start or target cell is a wall"));
            return notFound;
        }

        int rows = input.Rows, cols = input.Columns;
        int start = startRow * cols + startColumn, target = targetRow * cols + targetColumn;
        var cost = new long[rows * cols];
        var moves = new int[rows * cols];
        var previous = new int[rows * cols];
        var settled = new bool[rows * cols];
        Array.Fill(cost, long.MaxValue);
        Array.Fill(previous, -1);
        cost[start] = 0;

        var frontier = new PriorityQueue<int, (long Cost, int Cell)>();
        frontier.Enqueue(start, (0, start));
        bool found = false;

        while (frontier.TryDequeue(out int cell, out _))
        {
            if (settled[cell]) continue;
            settled[cell] = true;
            int cr = cell / cols, cc = cell % cols;
            context.Checkpoint(9);
            trace.Add(new DomainStepEvent("CellSettled", $"Settled ({cr},{cc}) at cost {cost[cell]}",
                new CellSettledPayload(cr, cc, cost[cell])));
            if (cell == target) { found = true; break; }

            for (int dr = -1; dr <= 1; dr++)
                for (int dc = -1; dc <= 1; dc++)
                {
                    if ((dr == 0 && dc == 0) || (!diagonals && dr != 0 && dc != 0)) continue;
                    int nr = cr + dr, nc = cc + dc;
                    if ((uint)nr >= (uint)rows || (uint)nc >= (uint)cols) continue;
                    int neighbor = nr * cols + nc;
                    int entry = input[nr, nc];
                    if (entry < 0 || settled[neighbor]) continue;

                    long candidate = cost[cell] + entry;
                    if (candidate < cost[neighbor])
                    {
                        cost[neighbor] = candidate;
                        previous[neighbor] = cell;
                        moves[neighbor] = moves[cell] + 1;
                        frontier.Enqueue(neighbor, (candidate, neighbor));
                    }
                }
        }

        if (!found)
        {
            trace.Add(new DomainStepEvent("NoPath", "No route exists between the two cells"));
            return notFound;
        }

        int length = moves[target];
        List<GridPosition>? path = null;
        if (length + 1 <= DatasetLimits.MaxReturnedItems)
        {
            path = new List<GridPosition>(length + 1);
            for (int at = target; at != -1; at = previous[at]) path.Add(new GridPosition(at / cols, at % cols));
            path.Reverse();
        }

        trace.Add(new DomainStepEvent("PathFound", $"Path of {length} move(s), cost {cost[target]}"));
        return new OperationExecutionResult(true, null,
            new WeightedGridPathResult(true, cost[target], length, path, path is null), trace, null);
    }
}
