using System.Text.RegularExpressions;

namespace DeskCells;

/// <summary>A place on the icon grid that need not be a grid corner.</summary>
internal readonly record struct LabelPoint(double Column, double Row);

/// <summary>The parts of a zone's look that can be copied to another one.</summary>
[Flags]
internal enum Look
{
    Border = 1, // With both transparencies and the corners.
    Colors = 2,
    Text = 4,
}

/// <summary>A closed shape on the icon grid. Thickness is in physical pixels.</summary>
internal sealed partial class Zone
{
    public const int MaxThickness = 12;
    public const int MinFontSize = 8;
    public const int MaxFontSize = 48;
    public const int MaxLabelSize = 2000;
    public const int MaxBorderTransparency = 90;
    private const int MaxCoordinate = 1000;

    public string Name { get; set; } = "";
    public string Color { get; set; } = "#00C8FF";
    public int Thickness { get; set; } = 4;
    public bool Rounded { get; set; }

    /// <summary>The name of a <see cref="BorderStyle"/>.</summary>
    public string Style { get; set; } = BorderStyle.Default;

    // Percent: 0 is solid. The border may not disappear completely.
    public int BorderTransparency { get; set; }
    public int FillTransparency { get; set; } = 88;

    public IReadOnlyList<GridPoint> Corners { get; set; } = [];

    // The name label. Sizes are in 96-DPI units. A null size fits the text.
    public string FontFamily { get; set; } = LabelFonts.Default;
    public double FontSize { get; set; } = 11;

    /// <summary>Null is black or white, whichever contrasts with the background.</summary>
    public string? FontColor { get; set; }

    /// <summary>The background; null follows the border, including its transparency.</summary>
    public string? LabelColor { get; set; }

    public double? LabelWidth { get; set; }
    public double? LabelHeight { get; set; }

    /// <summary>The label sticks to the outline at the point nearest to this one; null means the top left corner.</summary>
    public LabelPoint? LabelAt { get; set; }

    /// <summary>Shares the corners, which are only ever replaced as a whole.</summary>
    public Zone Copy() => (Zone)MemberwiseClone();

    /// <summary>Takes over how another zone looks. Its name, its shape, and the size and place of its label stay its own.</summary>
    public void CopyLook(Zone from, Look parts)
    {
        if (parts.HasFlag(Look.Border))
        {
            (Style, Thickness, Rounded) = (from.Style, from.Thickness, from.Rounded);
            (BorderTransparency, FillTransparency) = (from.BorderTransparency, from.FillTransparency);
        }

        if (parts.HasFlag(Look.Colors))
            (Color, FontColor, LabelColor) = (from.Color, from.FontColor, from.LabelColor);
        if (parts.HasFlag(Look.Text))
            (FontFamily, FontSize) = (from.FontFamily, from.FontSize);
    }

    /// <summary>Moves the outline and, with it, the label.</summary>
    public void Move(int columns, int rows)
    {
        Corners = [.. Corners.Select(p => new GridPoint(p.Column + columns, p.Row + rows))];
        LabelAt = LabelAt is { } at ? new LabelPoint(at.Column + columns, at.Row + rows) : null;
    }

    public bool IsValid() =>
        Name is not null && Style is not null && Color is not null && IsValidColor(Color) &&
        Thickness is >= 1 and <= MaxThickness && Corners is not null && IsValidShape(Corners) &&
        BorderTransparency is >= 0 and <= MaxBorderTransparency && FillTransparency is >= 0 and <= 100 &&
        IsValidFont(FontFamily) && FontSize is >= MinFontSize and <= MaxFontSize && (FontColor is null || IsValidColor(FontColor)) &&
        (LabelColor is null || IsValidColor(LabelColor)) &&
        LabelWidth is null or (>= 1 and <= MaxLabelSize) && LabelHeight is null or (>= 1 and <= MaxLabelSize) &&
        LabelAt is null or { Column: >= -MaxCoordinate and <= MaxCoordinate, Row: >= -MaxCoordinate and <= MaxCoordinate };

    /// <summary>A plain family name. Anything path-like could make WPF load a font from a file or the network.</summary>
    private static bool IsValidFont(string? name) => !string.IsNullOrWhiteSpace(name) && name.Length <= 100 && name.IndexOfAny(['/', '\\', ':', '#']) < 0;

    public static bool IsValidColor(string color) => ColorPattern().IsMatch(color);

    /// <summary>What the user typed as "#RRGGBB", with the # optional; null if it is no color.</summary>
    public static string? ToColor(string typed)
    {
        typed = typed.Trim();
        var color = typed.StartsWith('#') ? typed : "#" + typed;
        return IsValidColor(color) ? color.ToUpperInvariant() : null;
    }

    /// <summary>True for a simple polygon: at least three corners and no edge touching or crossing another.</summary>
    public static bool IsValidShape(IReadOnlyList<GridPoint> c)
    {
        var n = c.Count;
        if (n < 3 || c.Any(p => Math.Abs(p.Column) > MaxCoordinate || Math.Abs(p.Row) > MaxCoordinate))
            return false;

        for (var i = 0; i < n; i++)
        {
            GridPoint a = c[i], b = c[(i + 1) % n], next = c[(i + 2) % n];
            // Neighbouring edges share b; they overlap only if the outline folds straight back.
            if (a == b || (Cross(a, b, next) == 0 && Dot(b, a, next) > 0))
                return false;

            for (var j = i + 2; j < n; j++)
            {
                if ((j + 1) % n != i && Touches(a, b, c[j], c[(j + 1) % n]))
                    return false;
            }
        }

        return true;
    }

    private static bool Touches(GridPoint a, GridPoint b, GridPoint c, GridPoint d)
    {
        int d1 = Math.Sign(Cross(a, b, c)), d2 = Math.Sign(Cross(a, b, d));
        int d3 = Math.Sign(Cross(c, d, a)), d4 = Math.Sign(Cross(c, d, b));
        return (d1 * d2 < 0 && d3 * d4 < 0) ||
            (d1 == 0 && Within(a, b, c)) || (d2 == 0 && Within(a, b, d)) ||
            (d3 == 0 && Within(c, d, a)) || (d4 == 0 && Within(c, d, b));
    }

    /// <summary>For a point already known to be on the line through a and b.</summary>
    private static bool Within(GridPoint a, GridPoint b, GridPoint p) =>
        p.Column >= Math.Min(a.Column, b.Column) && p.Column <= Math.Max(a.Column, b.Column) &&
        p.Row >= Math.Min(a.Row, b.Row) && p.Row <= Math.Max(a.Row, b.Row);

    private static int Cross(GridPoint o, GridPoint a, GridPoint b) =>
        (a.Column - o.Column) * (b.Row - o.Row) - (a.Row - o.Row) * (b.Column - o.Column);

    private static int Dot(GridPoint o, GridPoint a, GridPoint b) =>
        (a.Column - o.Column) * (b.Column - o.Column) + (a.Row - o.Row) * (b.Row - o.Row);

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex ColorPattern();
}
