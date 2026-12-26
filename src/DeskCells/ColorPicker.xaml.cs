using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Controls.Dialogs;

namespace DeskCells;

/// <summary>A color field with a palette laid out like the one in Excel, with the Windows color dialog behind "more".</summary>
public partial class ColorPicker : UserControl
{
    // One column per hue; each row mixes it with white (positive) or black (negative).
    private static readonly string[] Hues = ["#E53935", "#FF5722", "#FFC107", "#4CAF50", "#009688", "#00C8FF", "#1E6FE0", "#9C27B0", "#E91E63"];
    private static readonly double[] Mixes = [0, 0.75, 0.5, 0.25, -0.3, -0.6];
    private static readonly string[] Grays = ["#FFFFFF", "#F2F2F2", "#D9D9D9", "#A6A6A6", "#595959", "#000000"];
    private static readonly string[] Standard =
        ["#C00000", "#FF0000", "#FFC000", "#FFFF00", "#92D050", "#00B050", "#00B0F0", "#0070C0", "#002060", "#7030A0"];

    // The dialog's own custom colors, kept until the program exits.
    private static readonly COLORREF[] Custom = [.. Enumerable.Repeat(new COLORREF(0xFFFFFF), 16)];

    private string? _color;
    private string? _autoColor;
    private bool _isValid = true; // The text in the field.
    private bool _showing; // While the text is set from code, so that does not count as typing.

    public ColorPicker()
    {
        InitializeComponent();
        for (var row = 0; row < Mixes.Length; row++)
        {
            AddSwatch(ThemeColors, Grays[row]);
            foreach (var hue in Hues)
                AddSwatch(ThemeColors, Mix(hue, Mixes[row]));
        }

        foreach (var color in Standard)
            AddSwatch(StandardColors, color);
        AllowAuto = false;
        Color = null;
    }

    /// <summary>The user chose a color; null means automatic.</summary>
    public event Action<string?>? Picked;

    public bool AllowAuto
    {
        get => AutoButton.Visibility == Visibility.Visible;
        set => AutoButton.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>What automatic is called.</summary>
    public string AutoText
    {
        get => (string)GetValue(AutoTextProperty);
        set => SetValue(AutoTextProperty, value);
    }

    // A dependency property, so that it can refer to a text that changes with the language.
    public static readonly DependencyProperty AutoTextProperty = DependencyProperty.Register(nameof(AutoText), typeof(string), typeof(ColorPicker),
        new PropertyMetadata("", (picker, _) => ((ColorPicker)picker).ShowAutoText()));

    private void ShowAutoText()
    {
        AutoButton.Content = AutoText;
        if (_color is null)
            ShowText();
    }

    /// <summary>The color that automatic currently stands for.</summary>
    public string? AutoColor
    {
        get => _autoColor;
        set
        {
            _autoColor = value;
            ShowSample();
        }
    }

    /// <summary>Shown on the button. Setting it does not raise <see cref="Picked"/>.</summary>
    public string? Color
    {
        get => _color;
        set
        {
            _color = value;
            ShowSample();
            ShowText();
        }
    }

    private void ShowSample()
    {
        var shown = _color ?? (AllowAuto ? AutoColor : null);
        Sample.Visibility = shown is null ? Visibility.Collapsed : Visibility.Visible;
        Sample.Background = shown is null ? null : new SolidColorBrush(Parse(shown));
    }

    private void ShowText()
    {
        _showing = true;
        ColorBox.Text = _color ?? (AllowAuto ? AutoText : "");
        _showing = false;
        _isValid = true;
        ShowField();
    }

    /// <summary>The state of the field: wrong text, typing, or under the mouse.</summary>
    private void ShowField()
    {
        var typing = ColorBox.IsKeyboardFocused;
        Problem.IsOpen = typing && !_isValid;
        if (!_isValid)
            Field.BorderBrush = Brushes.Red;
        else
            Field.SetResourceReference(Border.BorderBrushProperty, typing ? "Accent" : Field.IsMouseOver ? "Muted" : "Edge");
    }

    private void Field_Changed(object sender, MouseEventArgs e) => ShowField();

    private void ColorBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_showing)
            return;
        var color = Zone.ToColor(ColorBox.Text);
        _isValid = color is not null; // If not, it is still being typed; the last valid color stays.
        ShowField();
        if (color is null || color == _color)
            return;
        _color = color;
        ShowSample();
        Picked?.Invoke(_color);
    }

    private void ColorBox_GotFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        ColorBox.SelectAll();
        ShowField();
    }

    private void ColorBox_LostFocus(object sender, KeyboardFocusChangedEventArgs e) => Color = _color;

    // The first click selects everything, so that typing replaces the old color.
    private void ColorBox_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!ColorBox.IsKeyboardFocusWithin)
            e.Handled = ColorBox.Focus();
    }

    private void Sample_Click(object sender, MouseButtonEventArgs e) => OpenButton.IsChecked = true;

    private static Color Parse(string color) => (Color)ColorConverter.ConvertFromString(color);

    private static string Mix(string color, double amount)
    {
        var c = Parse(color);
        byte One(byte v) => (byte)Math.Round(amount >= 0 ? v + (255 - v) * amount : v * (1 + amount));
        return $"#{One(c.R):X2}{One(c.G):X2}{One(c.B):X2}";
    }

    private void AddSwatch(Panel panel, string color)
    {
        var swatch = new Button { Style = (Style)Resources["Swatch"], Background = new SolidColorBrush(Parse(color)), ToolTip = color };
        AutomationProperties.SetName(swatch, color);
        swatch.Click += (_, _) => Pick(color);
        panel.Children.Add(swatch);
    }

    private void Pick(string? color)
    {
        Palette.IsOpen = false;
        Color = color;
        Picked?.Invoke(color);
    }

    // Without this, the click that closes the palette would open it again.
    private void Palette_Opened(object? sender, EventArgs e)
    {
        OpenButton.IsHitTestVisible = false;
        ThemeColors.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }

    private void Palette_Closed(object? sender, EventArgs e) => OpenButton.IsHitTestVisible = true;

    private void Palette_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
            return;
        Palette.IsOpen = false;
        OpenButton.Focus();
        e.Handled = true;
    }

    private void Auto_Click(object sender, RoutedEventArgs e) => Pick(null);

    private unsafe void More_Click(object sender, RoutedEventArgs e)
    {
        Palette.IsOpen = false;
        var current = Parse(Color ?? AutoColor ?? "#FFFFFF");
        fixed (COLORREF* custom = Custom)
        {
            var dialog = new CHOOSECOLORW
            {
                lStructSize = (uint)Marshal.SizeOf<CHOOSECOLORW>(),
                hwndOwner = new HWND(new WindowInteropHelper(Window.GetWindow(this)!).Handle),
                rgbResult = new COLORREF((uint)(current.R | current.G << 8 | current.B << 16)),
                lpCustColors = custom,
                Flags = CHOOSECOLOR_FLAGS.CC_RGBINIT | CHOOSECOLOR_FLAGS.CC_FULLOPEN,
            };
            if (!PInvoke.ChooseColor(ref dialog))
                return; // Cancelled.
            var c = dialog.rgbResult.Value;
            Pick($"#{c & 0xFF:X2}{c >> 8 & 0xFF:X2}{c >> 16 & 0xFF:X2}");
        }
    }
}
