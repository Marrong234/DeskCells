namespace DeskCells;

internal enum LineShape
{
    Plain,
    Zigzag,
    Dashes,
    Brackets, // Only the corners.
}

/// <summary>A look for the border, put together from parts that <see cref="ZonePainter"/> can draw.</summary>
internal sealed record BorderStyle(string Name, LineShape Shape, bool Glow = false)
{
    public const string Default = "Solid";

    /// <summary>How far the glow reaches beyond the line, in 96-DPI units.</summary>
    public const int GlowSize = 5;

    public static readonly IReadOnlyList<BorderStyle> All =
    [
        new(Default, LineShape.Plain),
        new("Minimal", LineShape.Brackets),
        new("Dashed", LineShape.Dashes),
        new("Zigzag", LineShape.Zigzag),
        new("Neon", LineShape.Plain, Glow: true),
    ];

    /// <summary>A name from a newer version is drawn as a plain line.</summary>
    public static BorderStyle Find(string name) => All.FirstOrDefault(s => s.Name == name) ?? All[0];

    /// <summary>From the middle of a zigzag line to its tips.</summary>
    public static double Amplitude(double thickness, double scale) => 2.5 * scale + thickness / 4;

    /// <summary>
    /// How far inside the grid lines the border runs, in pixels. Neighboring zones share a grid line: plain borders lie on
    /// top of each other there, all others keep to their own side.
    /// </summary>
    public double Inset(double thickness, double scale) => this switch
    {
        { Glow: true } => thickness / 2 + GlowSize * scale,
        { Shape: LineShape.Zigzag } => Amplitude(thickness, scale) + thickness * 0.71 + 0.5 * scale, // Its tips are pointed.
        { Shape: LineShape.Dashes } => thickness / 2 + scale,
        { Shape: LineShape.Brackets } => thickness / 2 + 2 * scale,
        _ => 0,
    };
}
