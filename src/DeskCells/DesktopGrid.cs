namespace DeskCells;

/// <summary>A grid corner, counted in icon cells from the top left of the work area.</summary>
internal readonly record struct GridPoint(int Column, int Row);

/// <summary>The desktop icon grid in physical pixels.</summary>
internal readonly record struct DesktopGrid(int Left, int Top, int CellWidth, int CellHeight)
{
    public (int X, int Y) ToPixels(GridPoint p) => (Left + p.Column * CellWidth, Top + p.Row * CellHeight);

    public GridPoint Snap(double x, double y) => new(
        (int)Math.Round((x - Left) / CellWidth, MidpointRounding.AwayFromZero),
        (int)Math.Round((y - Top) / CellHeight, MidpointRounding.AwayFromZero));

    /// <summary>
    /// The rectangle for a drag from one place to another, clockwise from the top left. Its sides snap like corners do, so a
    /// drag around icons need not be exact. It has at least one cell and stays within the last corner.
    /// </summary>
    public GridPoint[] Rectangle(double x0, double y0, double x1, double y1, GridPoint last)
    {
        var (left, right) = Side((Math.Min(x0, x1) - Left) / CellWidth, (Math.Max(x0, x1) - Left) / CellWidth, last.Column);
        var (top, bottom) = Side((Math.Min(y0, y1) - Top) / CellHeight, (Math.Max(y0, y1) - Top) / CellHeight, last.Row);
        return [new(left, top), new(right, top), new(right, bottom), new(left, bottom)];

        static (int From, int To) Side(double from, double to, int last)
        {
            var (a, b) = ((int)Math.Round(from, MidpointRounding.AwayFromZero), (int)Math.Round(to, MidpointRounding.AwayFromZero));
            if (a == b) // Too short: take the cell that most of it is in.
                (a, b) = ((int)Math.Floor((from + to) / 2), (int)Math.Floor((from + to) / 2) + 1);
            a = Math.Clamp(a, 0, Math.Max(0, last - 1));
            return (a, Math.Clamp(b, a + 1, Math.Max(a + 1, last)));
        }
    }

    /// <summary>
    /// Finds the exact cell size along one axis. The shell reports spacing rounded to 96-DPI units, so at other
    /// scales it can be a pixel off per cell; icon positions are exact physical pixels and settle which size fits.
    /// </summary>
    public static int FitCellSize(int reportedSpacing, double scale, IReadOnlyCollection<int> iconPositions)
    {
        var nominal = reportedSpacing * scale;
        var best = (int)Math.Round(nominal, MidpointRounding.AwayFromZero);
        if (iconPositions.Count == 0)
            return best;

        var min = iconPositions.Min();
        int Misfits(int size) => iconPositions.Count(p =>
        {
            var rest = (p - min) % size;
            return Math.Min(rest, size - rest) > 1;
        });

        // Start from the nominal size and move only if another size fits strictly better.
        var bestMisfits = Misfits(best);
        var slack = scale / 2;
        for (var size = (int)Math.Ceiling(nominal - slack); size <= nominal + slack; size++)
        {
            var misfits = Misfits(size);
            if (misfits < bestMisfits)
                (best, bestMisfits) = (size, misfits);
        }

        return best;
    }
}
