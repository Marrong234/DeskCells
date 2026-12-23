using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace DeskCells;

/// <summary>The font to write a font's own name in. Symbol fonts would make their name unreadable, so they get the normal one.</summary>
internal sealed class FontPreview : IValueConverter
{
    private const string Normal = "Segoe UI, Malgun Gothic";

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var name = value as string;
        var isText = name is not null && new Typeface(name).TryGetGlyphTypeface(out var glyphs) && !glyphs.Symbol;
        return new FontFamily(isText ? $"{name}, {Normal}" : Normal);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
