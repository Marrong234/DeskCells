using System.Windows;
using System.Windows.Media;

namespace DeskCells;

/// <summary>A small picture of a border style for the list in the settings.</summary>
internal sealed class BorderSample : FrameworkElement
{
    public static readonly DependencyProperty StyleNameProperty = DependencyProperty.Register(nameof(StyleName), typeof(string), typeof(BorderSample),
        new FrameworkPropertyMetadata(BorderStyle.Default, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BrushProperty = DependencyProperty.Register(nameof(Brush), typeof(SolidColorBrush), typeof(BorderSample),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public string StyleName { get => (string)GetValue(StyleNameProperty); set => SetValue(StyleNameProperty, value); }
    public SolidColorBrush? Brush { get => (SolidColorBrush?)GetValue(BrushProperty); set => SetValue(BrushProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        if (Brush is not { } brush)
            return;
        // One corner of a larger zone; a whole one would be too small to tell the styles apart.
        var style = BorderStyle.Find(StyleName);
        double width = ActualWidth * 2 - 1, height = ActualHeight * 3 - 1;
        double left = style.IsBestAtTheBottom ? ActualWidth - 1 - width : 1, top = style.IsBestAtTheBottom ? ActualHeight - 1 - height : 1;
        Point[] box = [new(left, top), new(left + width, top), new(left + width, top + height), new(left, top + height)];
        dc.PushClip(new RectangleGeometry(new Rect(RenderSize)));
        style.Draw(new BorderArt(dc, style, brush.Color, 2, box, radius: 0, scale: 1));
        dc.Pop();
    }
}
