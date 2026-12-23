namespace DesktopZones;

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
