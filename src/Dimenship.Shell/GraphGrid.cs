namespace Dimenship.Shell;

/// <summary>
/// One graph's grid: cells that may span columns, and rows of their own height. Cells in, pixel
/// rectangles out, as <see cref="GraphGeometry.CellRect"/> is for a grid of single cells, and it
/// answers exactly what that does when no cell spans.
/// <para>
/// A row holding only spanning cards is shorter than a row of facilities. A hub drawn across the
/// vessel lays its contents side by side and needs a title and one line of readings, where a
/// facility card needs an icon row, two readings and a meter; a uniform row height would hand back
/// the height the wide card exists to save, and the vessel would again fit only at a smaller zoom.
/// </para>
/// <para>
/// It answers in <b>grid space</b>: column 0 at x = 0 and row 0 at y = 0, with no margin. The
/// router counts its gutters from that origin, so a margin added here would move every card off
/// the gutters it routes in. A route that goes round the first column or over the first row runs
/// at a negative coordinate, and the view translates everything it draws by
/// <see cref="LaneMarginX"/> and <see cref="LaneMarginY"/> to keep that route on the canvas.
/// </para>
/// </summary>
public sealed class GraphGrid
{
    /// <summary>The height of a row every card of which spans more than one column.</summary>
    public const int WideHeight = 72;

    /// <summary>Kept left of column 0 for the lanes of routes that go round it: one gutter.</summary>
    public const int LaneMarginX = GraphGeometry.GutterX;

    /// <summary>Kept above row 0 for the lane of a route that goes over it: one gutter.</summary>
    public const int LaneMarginY = GraphGeometry.GutterY;

    private const int StrideX = GraphGeometry.CellWidth + GraphGeometry.GutterX;

    // The top of each row the cells reach, then one entry past the last: where the next row starts.
    private readonly int[] _tops;

    private GraphGrid(int[] tops, (int W, int H) content)
    {
        _tops = tops;
        ContentSize = content;
    }

    /// <summary>
    /// The size that holds every cell given, whole, measured from the origin as
    /// <see cref="GraphGeometry.ContentSize"/> is.
    /// </summary>
    public (int W, int H) ContentSize { get; }

    /// <summary>
    /// The grid for these cells. A row is <see cref="WideHeight"/> tall when it holds a cell and
    /// every cell in it spans more than one column; a row mixing the two, and a row holding
    /// nothing, keep <see cref="GraphGeometry.CellHeight"/>, because a facility card in a short
    /// row would be cut off and an empty row is where one may yet stand.
    /// </summary>
    public static GraphGrid For(IEnumerable<(int Column, int Row, int Span)> cells)
    {
        var all = cells.ToList();
        var rows = all.Count == 0 ? 0 : all.Max(cell => cell.Row) + 1;
        var tops = new int[rows + 1];

        for (var row = 0; row < rows; row++)
        {
            var inRow = all.Where(cell => cell.Row == row).ToList();
            var wide = inRow.Count > 0 && inRow.All(cell => cell.Span > 1);
            tops[row + 1] = tops[row] + (wide ? WideHeight : GraphGeometry.CellHeight) + GraphGeometry.GutterY;
        }

        var grid = new GraphGrid(tops, (0, 0));
        var width = 0;
        var height = 0;

        foreach (var (column, row, span) in all)
        {
            var rect = grid.Rect(column, row, span);
            width = Math.Max(width, rect.X + rect.W);
            height = Math.Max(height, rect.Y + rect.H);
        }

        return new GraphGrid(tops, (width, height));
    }

    /// <summary>
    /// The rectangle of a cell covering <paramref name="span"/> columns from
    /// <paramref name="column"/>: as wide as its columns and the gutters between them. A row past
    /// the last one the grid was built from, which is where the base graph draws a node nothing
    /// placed, is a full-height row below everything.
    /// </summary>
    public (int X, int Y, int W, int H) Rect(int column, int row, int span = 1)
    {
        var last = _tops.Length - 1;
        var top = row < last
            ? _tops[row]
            : _tops[last] + ((row - last) * (GraphGeometry.CellHeight + GraphGeometry.GutterY));
        var height = row < last
            ? _tops[row + 1] - _tops[row] - GraphGeometry.GutterY
            : GraphGeometry.CellHeight;

        return (
            column * StrideX,
            top,
            (span * GraphGeometry.CellWidth) + ((span - 1) * GraphGeometry.GutterX),
            height);
    }
}
