using Engine.Domain.Datasets;
using Engine.Domain.Tracing;

namespace Engine.Domain.Operations;

public sealed record LineSortedPayload(int Row, int Column, int Height, int Width);

/// <summary>
/// Replaces every cell with its distance to the nearest cell holding `value` (default 0): 4-connected steps, or
/// 8-connected with `diagonals` (so the distance is the chessboard distance). Source cells become 0. The original values are
/// lost. With no source cell the grid is left unchanged.
/// </summary>
public sealed class DistanceTransformOperation(int value = 0, bool diagonals = false) : IOperation<Matrix>
{
    public OperationMetadata Metadata { get; } = new("distance-transform", StateEffect.ReplacesState);

    public OperationExecutionResult Execute(Matrix input, OperationContext context)
    {
        int rows = input.Rows, cols = input.Columns;
        context.Checkpoint((long)rows * cols);

        var trace = new TraceRecorder(context);
        var distance = new int[rows * cols];
        Array.Fill(distance, -1);
        var queue = new Queue<int>();
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
                if (input[r, c] == value) { distance[r * cols + c] = 0; queue.Enqueue(r * cols + c); }

        if (queue.Count == 0)
        {
            trace.Add(new DomainStepEvent("NoSources", $"No cell holds {value}, so nothing changed"));
            return new OperationExecutionResult(true, input.Clone(), null, trace, null);
        }

        while (queue.Count > 0)
        {
            int cell = queue.Dequeue();
            int cr = cell / cols, cc = cell % cols;
            for (int dr = -1; dr <= 1; dr++)
                for (int dc = -1; dc <= 1; dc++)
                {
                    if ((dr == 0 && dc == 0) || (!diagonals && dr != 0 && dc != 0)) continue;
                    int nr = cr + dr, nc = cc + dc;
                    if ((uint)nr >= (uint)rows || (uint)nc >= (uint)cols) continue;
                    int neighbor = nr * cols + nc;
                    if (distance[neighbor] != -1) continue;
                    distance[neighbor] = distance[cell] + 1;
                    queue.Enqueue(neighbor);
                }
        }

        var result = new Matrix(rows, cols);
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                int now = distance[r * cols + c];
                result[r, c] = now;
                if (now != input[r, c])
                    trace.Add(new DomainStepEvent("CellChanged", $"({r},{c}): {input[r, c]} -> {now}",
                        new CellChangedPayload(r, c, input[r, c], now)));
            }
        return new OperationExecutionResult(true, result, null, trace, null);
    }
}

/// <summary>Changes every cell equal to `from` into `to`. Value is how many cells changed (0 when from equals to).</summary>
public sealed class ReplaceValueOperation(int from, int to) : IOperation<Matrix>
{
    public OperationMetadata Metadata { get; } = new("replace-value", StateEffect.ReplacesStateAndProducesValue);

    public OperationExecutionResult Execute(Matrix input, OperationContext context)
    {
        context.Checkpoint((long)input.Rows * input.Columns);
        var trace = new TraceRecorder(context);
        var result = input.Clone();
        int changed = 0;

        if (from != to)
            for (int r = 0; r < input.Rows; r++)
                for (int c = 0; c < input.Columns; c++)
                {
                    if (input[r, c] != from) continue;
                    result[r, c] = to;
                    changed++;
                    trace.Add(new DomainStepEvent("CellChanged", $"({r},{c}): {from} -> {to}", new CellChangedPayload(r, c, from, to)));
                }
        return new OperationExecutionResult(true, result, changed, trace, null);
    }
}

/// <summary>Every cell at or above `threshold` becomes `high`, every other cell becomes `low` (defaults 1 and 0).</summary>
public sealed class ThresholdMatrixOperation(int threshold, int low = 0, int high = 1) : IOperation<Matrix>
{
    public OperationMetadata Metadata { get; } = new("threshold", StateEffect.ReplacesState);

    public OperationExecutionResult Execute(Matrix input, OperationContext context)
    {
        context.Checkpoint((long)input.Rows * input.Columns);
        var trace = new TraceRecorder(context);
        var result = new Matrix(input.Rows, input.Columns);

        for (int r = 0; r < input.Rows; r++)
            for (int c = 0; c < input.Columns; c++)
            {
                int before = input[r, c];
                int after = before >= threshold ? high : low;
                result[r, c] = after;
                if (after != before)
                    trace.Add(new DomainStepEvent("CellChanged", $"({r},{c}): {before} -> {after}", new CellChangedPayload(r, c, before, after)));
            }
        return new OperationExecutionResult(true, result, null, trace, null);
    }
}

/// <summary>Cyclic shift: positive rowShift moves rows down, positive columnShift moves columns right; what falls off one edge re-enters at the other. Any integer works.</summary>
public sealed class RollMatrixOperation(int rowShift, int columnShift) : IOperation<Matrix>
{
    public OperationMetadata Metadata { get; } = new("roll", StateEffect.ReplacesState);

    public OperationExecutionResult Execute(Matrix input, OperationContext context)
    {
        int rows = input.Rows, cols = input.Columns;
        context.Checkpoint((long)rows * cols);
        int rs = ((rowShift % rows) + rows) % rows;
        int cs = ((columnShift % cols) + cols) % cols;

        var result = new Matrix(rows, cols);
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
                result[(r + rs) % rows, (c + cs) % cols] = input[r, c];

        var trace = new TraceRecorder(context);
        trace.Add(new DomainStepEvent("MatrixReshaped", $"Rolled {rs} row(s) down and {cs} column(s) right",
            new MatrixReshapedPayload(rows, cols, rows, cols)));
        return new OperationExecutionResult(true, result, null, trace, null);
    }
}

/// <summary>Sorts the values inside every row (or every column) on its own, ascending or descending. Rows or columns are never swapped with each other.</summary>
public sealed class SortLinesOperation : IOperation<Matrix>
{
    private readonly bool _byRow;
    private readonly bool _descending;

    public SortLinesOperation(string axis = "row", string order = "ascending")
    {
        ArgumentNullException.ThrowIfNull(axis);
        ArgumentNullException.ThrowIfNull(order);
        _byRow = axis.ToLowerInvariant() switch
        {
            "row" => true,
            "column" => false,
            _ => throw new ArgumentException($"Unknown axis '{axis}'; expected row or column")
        };
        _descending = order.ToLowerInvariant() switch
        {
            "ascending" => false,
            "descending" => true,
            _ => throw new ArgumentException($"Unknown order '{order}'; expected ascending or descending")
        };
    }

    public OperationMetadata Metadata { get; } = new("sort-lines", StateEffect.ReplacesState);

    public OperationExecutionResult Execute(Matrix input, OperationContext context)
    {
        int rows = input.Rows, cols = input.Columns;
        context.Checkpoint(2L * rows * cols);
        var trace = new TraceRecorder(context);
        var result = new Matrix(rows, cols);
        int lines = _byRow ? rows : cols, length = _byRow ? cols : rows;
        var buffer = new int[length];

        for (int line = 0; line < lines; line++)
        {
            for (int k = 0; k < length; k++) buffer[k] = _byRow ? input[line, k] : input[k, line];
            Array.Sort(buffer);
            if (_descending) Array.Reverse(buffer);
            for (int k = 0; k < length; k++)
            {
                if (_byRow) result[line, k] = buffer[k];
                else result[k, line] = buffer[k];
            }
            trace.Add(_byRow
                ? new DomainStepEvent("LineSorted", $"Sorted row {line}", new LineSortedPayload(line, 0, 1, cols))
                : new DomainStepEvent("LineSorted", $"Sorted column {line}", new LineSortedPayload(0, line, rows, 1)));
        }
        return new OperationExecutionResult(true, result, null, trace, null);
    }
}

/// <summary>Adds a border of `fill` (default 0): top, bottom, left and right are how many rows/columns to add on each side.</summary>
public sealed class PadMatrixOperation(int top, int bottom, int left, int right, int fill = 0) : IOperation<Matrix>
{
    public OperationMetadata Metadata { get; } = new("pad-matrix", StateEffect.ReplacesState);

    public OperationExecutionResult Execute(Matrix input, OperationContext context)
    {
        if (top < 0 || bottom < 0 || left < 0 || right < 0)
            throw new ArgumentException("top, bottom, left and right must not be negative");

        long newRows = (long)input.Rows + top + bottom, newColumns = (long)input.Columns + left + right;
        if (newRows > int.MaxValue || newColumns > int.MaxValue)
            throw new ArgumentException($"Padding would make the matrix {newRows:N0}x{newColumns:N0}");
        DatasetLimits.EnsureWithinLimit(newRows * newColumns, $"Matrix {newRows:N0}x{newColumns:N0}");
        context.Checkpoint(newRows * newColumns);

        var result = new Matrix((int)newRows, (int)newColumns);
        if (fill != 0)
            for (int r = 0; r < result.Rows; r++)
                for (int c = 0; c < result.Columns; c++) result[r, c] = fill;
        for (int r = 0; r < input.Rows; r++)
            for (int c = 0; c < input.Columns; c++) result[r + top, c + left] = input[r, c];

        var trace = new TraceRecorder(context);
        trace.Add(new DomainStepEvent("MatrixReshaped", $"Padded {input.Rows}x{input.Columns} -> {result.Rows}x{result.Columns}",
            new MatrixReshapedPayload(input.Rows, input.Columns, result.Rows, result.Columns)));
        return new OperationExecutionResult(true, result, null, trace, null);
    }
}

/// <summary>Repeats the grid `rowRepeat` times downwards and `columnRepeat` times to the right (both at least 1).</summary>
public sealed class TileMatrixOperation(int rowRepeat, int columnRepeat) : IOperation<Matrix>
{
    public OperationMetadata Metadata { get; } = new("tile-matrix", StateEffect.ReplacesState);

    public OperationExecutionResult Execute(Matrix input, OperationContext context)
    {
        if (rowRepeat < 1 || columnRepeat < 1)
            throw new ArgumentException($"rowRepeat and columnRepeat must be at least 1 (got {rowRepeat} and {columnRepeat})");

        long newRows = (long)input.Rows * rowRepeat, newColumns = (long)input.Columns * columnRepeat;
        if (newRows > int.MaxValue || newColumns > int.MaxValue)
            throw new ArgumentException($"Tiling would make the matrix {newRows:N0}x{newColumns:N0}");
        DatasetLimits.EnsureWithinLimit(newRows * newColumns, $"Matrix {newRows:N0}x{newColumns:N0}");
        context.Checkpoint(newRows * newColumns);

        var result = new Matrix((int)newRows, (int)newColumns);
        for (int r = 0; r < result.Rows; r++)
            for (int c = 0; c < result.Columns; c++)
                result[r, c] = input[r % input.Rows, c % input.Columns];

        var trace = new TraceRecorder(context);
        trace.Add(new DomainStepEvent("MatrixReshaped", $"Tiled {input.Rows}x{input.Columns} -> {result.Rows}x{result.Columns}",
            new MatrixReshapedPayload(input.Rows, input.Columns, result.Rows, result.Columns)));
        return new OperationExecutionResult(true, result, null, trace, null);
    }
}
