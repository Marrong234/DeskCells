using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DesktopZones;

/// <summary>Edits the zones. Every finished change is saved at once.</summary>
public partial class SettingsWindow : Window
{
    private static readonly string[] Presets = ["#00C8FF", "#4CAF50", "#FFC107", "#FF5722", "#E91E63", "#9C27B0"];

    private readonly OverlayWindow _overlay;
    private readonly List<Zone> _zones;
    private readonly Action _save;
    private bool _loading; // Set while controls are filled in, so that does not count as an edit.
    private bool _editing;

    internal SettingsWindow(OverlayWindow overlay, List<Zone> zones, Action save)
    {
        (_overlay, _zones, _save) = (overlay, zones, save);
        _loading = true;
        InitializeComponent();
        AutostartBox.IsChecked = Autostart.Enabled;
        _loading = false;

        ZoneColor.Picked += color => ColorBox.Text = color;
        FontColor.Picked += color => Edit(zone => zone.FontColor = color);
        FontBox.ItemsSource = Fonts.SystemFontFamilies.Select(f => new FontChoice(f.Source, LocalName(f)))
            .OrderBy(f => f.Name, StringComparer.CurrentCulture).ToList();
        // Icons fill up from the left, so stay out of the way on the right.
        Left = SystemParameters.WorkArea.Right - Width - 24;
        Top = SystemParameters.WorkArea.Top + 24;

        ZoneList.ItemsSource = _zones;
        ZoneList.SelectedItem = overlay.Zones.Selected ?? _zones.FirstOrDefault();
        ShowSelected();
        overlay.Zones.SelectionChanged += OnOverlaySelection;
        overlay.Zones.LayoutChanged += _save;
        overlay.Zones.NameEditRequested += EditName;
        MaxHeight = SystemParameters.WorkArea.Height - 48;
    }

    private sealed record FontChoice(string Source, string Name);

    private Zone? Current => ZoneList.SelectedItem as Zone;

    protected override void OnClosed(EventArgs e)
    {
        SetEditing(false);
        _overlay.Zones.SelectionChanged -= OnOverlaySelection;
        _overlay.Zones.LayoutChanged -= _save;
        _overlay.Zones.NameEditRequested -= EditName;
        base.OnClosed(e);
    }

    private void OnOverlaySelection() => ZoneList.SelectedItem = _overlay.Zones.Selected;

    private void ZoneList_SelectionChanged(object sender, SelectionChangedEventArgs e) => ShowSelected();

    private void ShowSelected()
    {
        _overlay.Zones.Selected = Current;
        DeleteButton.IsEnabled = EditButton.IsEnabled = Details.IsEnabled = Current is not null;
        if (Current is null)
            SetEditing(false);

        _loading = true;
        NameBox.Text = Current?.Name ?? "";
        ColorBox.Text = Current?.Color ?? "";
        ThicknessSlider.Value = Current?.Thickness ?? 1;
        ThicknessLabel.Content = $"테두리 두께: {ThicknessSlider.Value}px";
        ColorBox.ClearValue(BorderBrushProperty);
        ZoneColor.Color = Current?.Color;
        RoundBox.IsChecked = Current?.Rounded == true;
        SquareBox.IsChecked = !RoundBox.IsChecked;
        FontBox.SelectedValue = Current?.FontFamily;
        FontSizeSlider.Value = Current?.FontSize ?? 11;
        FontSizeLabel.Content = $"글자 크기: {FontSizeSlider.Value}";
        FontColor.Color = Current?.FontColor;
        _loading = false;
    }

    private void Changed()
    {
        _overlay.Zones.InvalidateVisual();
        _save();
    }

    private void NameBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading || Current is not { } zone)
            return;
        zone.Name = NameBox.Text;
        ZoneList.Items.Refresh();
        Changed();
    }

    private void ColorBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading || Current is not { } zone)
            return;
        if (!Zone.IsValidColor(ColorBox.Text))
        {
            ColorBox.BorderBrush = Brushes.Red; // Still being typed; the zone keeps its last valid color.
            return;
        }

        ColorBox.ClearValue(BorderBrushProperty);
        zone.Color = ColorBox.Text;
        ZoneColor.Color = zone.Color;
        Changed();
    }

    private void ThicknessSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading || Current is not { } zone)
            return;
        zone.Thickness = (int)ThicknessSlider.Value;
        ThicknessLabel.Content = $"테두리 두께: {zone.Thickness}px";
        Changed();
    }

    private void Edit(Action<Zone> change)
    {
        if (_loading || Current is not { } zone)
            return;
        change(zone);
        Changed();
    }

    private void Corners_Changed(object sender, RoutedEventArgs e) => Edit(zone => zone.Rounded = RoundBox.IsChecked == true);

    private void FontBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => Edit(zone =>
    {
        if (FontBox.SelectedValue is string font)
            zone.FontFamily = font;
    });

    private void FontSizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => Edit(zone =>
    {
        zone.FontSize = FontSizeSlider.Value;
        FontSizeLabel.Content = $"글자 크기: {zone.FontSize}";
    });

    private void ResetLabel_Click(object sender, RoutedEventArgs e) => Edit(zone => (zone.LabelAt, zone.LabelWidth, zone.LabelHeight) = (null, null, null));

    private static string LocalName(FontFamily font) =>
        font.FamilyNames.TryGetValue(System.Windows.Markup.XmlLanguage.GetLanguage(System.Globalization.CultureInfo.CurrentUICulture.Name), out var name) ? name : font.Source;

    private void EditName()
    {
        Activate();
        NameBox.Focus();
        NameBox.SelectAll();
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        // Around the middle of the screen, away from the icons that fill up from the left.
        GridPoint middle = new(8, 4);
        if (_overlay.Zones.Grid is { } grid)
        {
            var last = _overlay.Zones.LastCorner(grid);
            middle = new(Math.Max(2, last.Column / 2), Math.Max(1, last.Row / 2));
        }

        int left = middle.Column - 2, right = middle.Column + 2, top = middle.Row - 1, bottom = middle.Row + 1;
        var zone = new Zone
        {
            Name = $"구역 {_zones.Count + 1}",
            Color = Presets[_zones.Count % Presets.Length],
            Corners = [new(left, top), new(right, top), new(right, bottom), new(left, bottom)],
        };
        _zones.Add(zone);
        ZoneList.Items.Refresh();
        ZoneList.SelectedItem = zone;
        Changed();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (Current is not { } zone || MessageBox.Show(this, $"'{zone.Name}' 구역을 삭제할까요? 아이콘은 그대로 남습니다.",
                Title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;
        _zones.Remove(zone);
        ZoneList.Items.Refresh();
        ZoneList.SelectedItem = _zones.FirstOrDefault();
        ShowSelected();
        Changed();
    }

    private async void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (_editing)
        {
            SetEditing(false);
            return;
        }

        // Show the desktop, then bring this window back.
        SetEditing(true);
        Shell().MinimizeAll();
        await Task.Delay(500); // The shell minimizes asynchronously and does not report when it is done.
        WindowState = WindowState.Normal;
        Activate();
    }

    private static dynamic Shell() => Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", throwOnError: true)!)!;

    private void SetEditing(bool editing)
    {
        if (_editing == editing)
            return;
        _editing = editing;
        _overlay.SetEditing(editing);
        EditButton.Content = editing ? "편집 완료" : "모양과 이름표 편집";
        EditHint.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
        Topmost = editing;
        if (!editing)
            Shell().UndoMinimizeAll();
    }

    private void Autostart_Changed(object sender, RoutedEventArgs e)
    {
        if (!_loading)
            Autostart.Enabled = AutostartBox.IsChecked == true;
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Application.Current.Shutdown();
}
