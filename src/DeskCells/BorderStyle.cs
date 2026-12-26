namespace DeskCells;

/// <summary>A look for the border. To add one, derive a class that draws it and list it here.</summary>
internal abstract class BorderStyle(string name)
{
    public const string Default = "Solid";

    public static readonly IReadOnlyList<BorderStyle> All =
    [
        new LineStyle(Default, LineShape.Plain),
        new LineStyle("Minimal", LineShape.Brackets),
        new LineStyle("Dashed", LineShape.Dashes),
        new LineStyle("Zigzag", LineShape.Zigzag),
        new LineStyle("Neon", LineShape.Plain, glow: true),
        new JournalStyle(),
        new BlockStyle(),
        new CyberStyle(),
        new StitchStyle(),
        new SpringStyle(),
        new SummerStyle(),
        new AutumnStyle(),
        new WinterStyle(),
        new ArtDecoStyle(),
        new CircuitStyle(),
        new ContourStyle(),
        new MemphisStyle(),
        new FretStyle(),
        new GlassStyle(),
        new RidgeStyle(),
    ];

    /// <summary>Also saved with the zone, so it must not change.</summary>
    public string Name { get; } = name;

    /// <summary>A name from a newer version is drawn as a plain line.</summary>
    public static BorderStyle Find(string name) => All.FirstOrDefault(s => s.Name == name) ?? All[0];

    /// <summary>
    /// How far inside the grid lines the border runs, in pixels. Neighboring zones share a grid line: plain borders lie on
    /// top of each other there, all others keep to their own side.
    /// </summary>
    public virtual double Inset(double thickness, double scale) => 0;

    /// <summary>From the middle of the border to where the label begins.</summary>
    public virtual double LabelEdge(double thickness, double scale) => thickness / 2;

    /// <summary>How far from the grid corner the label begins: at the outer edge of the border, or after what is drawn there.</summary>
    public virtual double CornerSize(double thickness, double scale) => Inset(thickness, scale) - LabelEdge(thickness, scale);

    /// <summary>False if round corners would make no difference.</summary>
    public virtual bool CanRound => true;

    /// <summary>True if the list in the settings should show the bottom right corner instead of the top left one.</summary>
    public virtual bool IsBestAtTheBottom => false;

    /// <summary>What the fill covers.</summary>
    public virtual System.Windows.Media.Geometry Area(BorderArt art) => art.Area;

    /// <summary>The line to leave out of the fill when the border is see-through, for borders that are one line.</summary>
    public virtual System.Windows.Media.Geometry? Line(BorderArt art) => null;

    public abstract void Draw(BorderArt art);
}
