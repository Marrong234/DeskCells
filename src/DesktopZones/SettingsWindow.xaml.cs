using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using Microsoft.Win32;

namespace DesktopZones;

/// <summary>Edits the zones. Every finished change is saved at once.</summary>
public partial class SettingsWindow : Window
{
    private const double TitleHeight = 52;
    private static readonly string[] NewZoneColors = ["#00C8FF", "#4CAF50", "#FFC107", "#FF5722", "#E91E63", "#9C27B0"];

    private readonly OverlayWindow _overlay;
    private readonly List<Zone> _zones;
    private readonly ZoneStore _store;
    private bool _loading = true; // While controls are filled in, so that does not count as an edit.
    private bool _editing;

    internal SettingsWindow(OverlayWindow overlay, List<Zone> zones, ZoneStore store)
    {
        (_overlay, _zones, _store) = (overlay, zones, store);
        InitializeComponent();

        AutostartBox.IsChecked = Autostart.Enabled;
        FontBox.ItemsSource = Fonts.SystemFontFamilies.Select(f => new FontChoice(f.Source, LocalName(f)))
            .OrderBy(f => f.Name, StringComparer.CurrentCulture).ToList();
        FontSizeBox.ItemsSource = Enumerable.Range(Zone.MinFontSize, Zone.MaxFontSize - Zone.MinFontSize + 1).ToList();
        ThemeBox.ItemsSource = SettingsTheme.All
            .Select(t => KeyValuePair.Create(t.Name, t.Name switch { "Dock" => "Dock 기본", "Orbit" => "Orbit 다크", var name => name }))
            .Prepend(KeyValuePair.Create(SettingsTheme.Auto, "자동")).ToList();
        ThemeBox.SelectedValue = SettingsTheme.All.Any(t => t.Name == store.Theme) ? store.Theme : SettingsTheme.Auto;
        _loading = false;

        // Icons fill up from the left, so stay out of the way on the right.
        ApplyTheme();
        Left = SystemParameters.WorkArea.Right - Width - 24;
        Top = SystemParameters.WorkArea.Top + 24;

        ZoneList.ItemsSource = _zones;
        ZoneList.SelectedItem = overlay.Zones.Selected ?? _zones.FirstOrDefault();
        ShowSelected();
        ZoneColor.Picked += color => Edit(zone =>
        {
            zone.Color = color!;
            ZoneList.Items.Refresh();
        });
        FontColor.Picked += color => Edit(zone => zone.FontColor = color);
        overlay.Zones.SelectionChanged += OnOverlaySelection;
        overlay.Zones.LayoutChanged += Save;
        overlay.Zones.NameEditRequested += EditName;
        SystemEvents.UserPreferenceChanged += OnWindowsSettingChanged;
    }

    private sealed record FontChoice(string Source, string Name);

    private Zone? Current => ZoneList.SelectedItem as Zone;

    protected override void OnClosed(EventArgs e)
    {
        SetEditing(false);
        _overlay.Zones.SelectionChanged -= OnOverlaySelection;
        _overlay.Zones.LayoutChanged -= Save;
        _overlay.Zones.NameEditRequested -= EditName;
        SystemEvents.UserPreferenceChanged -= OnWindowsSettingChanged;
        base.OnClosed(e);
    }

    // Theme

    private void OnWindowsSettingChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category == UserPreferenceCategory.General)
            Dispatcher.BeginInvoke(ApplyTheme);
    }

    private void ThemeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading)
            return;
        var name = (string)ThemeBox.SelectedValue;
        _store.Theme = name == SettingsTheme.Auto ? null : name;
        ApplyTheme();
        Save();
    }

    private void ApplyTheme()
    {
        var theme = SettingsTheme.Find(_store.Theme);
        if (Preview.Theme == theme)
            return;

        theme.ApplyTo(Resources);
        Preview.Theme = theme;

        // Keep the right edge where it is; the themes differ in width.
        var area = SystemParameters.WorkArea;
        var right = Left + Width;
        Width = theme.Size.Width;
        Height = Math.Min(theme.Size.Height, area.Height - 48);
        if (IsLoaded)
        {
            Left = Math.Max(area.Left, right - Width);
            Top = Math.Max(area.Top, Math.Min(Top, area.Bottom - Height));
        }

        (Parts.Width, Parts.Height) = (Width, theme.Size.Height - TitleHeight - 56);
        Place(ZonesCard, theme.Zones);
        Place(PreviewArea, theme.Preview);
        Place(ShapeCard, theme.Shape);
        Place(LabelCard, theme.Label);
        Place(EditButton, theme.Edit);
        Place(SummaryCard, theme.Summary);
        Place(SampleCard, theme.Sample);
        Place(Note, theme.Note);
        ShapeNames.Width = new GridLength(theme.Shape.Width < 300 ? 70 : 86);
        LabelNames.Width = new GridLength(theme.Label.Width < 300 ? 70 : 86);
        ThemeCaption.Visibility = Width < 500 ? Visibility.Collapsed : Visibility.Visible;

        // The zone list is a card with a title, or one row with the buttons at its end.
        var tabs = theme.Tabs;
        ZonesCard.Style = tabs ? null : (Style)FindResource("CardBox");
        ZonesTitle.Visibility = tabs ? Visibility.Collapsed : Visibility.Visible;
        ZoneList.ItemsPanel = (ItemsPanelTemplate)FindResource(tabs ? "TabPanel" : "ListPanel");
        ZoneList.ItemContainerStyle = (Style)FindResource(tabs ? "TabItem" : "ListItem");
        ZoneList.Margin = tabs ? new Thickness(0, 0, 2, 0) : new Thickness(11, 0, 11, 0);
        ScrollViewer.SetHorizontalScrollBarVisibility(ZoneList, tabs ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled);
        ScrollViewer.SetVerticalScrollBarVisibility(ZoneList, tabs ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto);
        Grid.SetColumnSpan(ZoneList, tabs ? 1 : 2);
        Grid.SetRow(ZoneButtons, tabs ? 1 : 2);
        Grid.SetColumn(ZoneButtons, tabs ? 1 : 0);
        Grid.SetColumnSpan(ZoneButtons, tabs ? 1 : 2);
        ZoneButtons.Height = tabs ? 36 : 34;
        ZoneButtons.VerticalAlignment = VerticalAlignment.Top;
        ZoneButtons.Margin = tabs ? default : new Thickness(11, 6, 11, 13);
        ShowDerived();
    }

    private static void Place(FrameworkElement part, Rect? place)
    {
        part.Visibility = place is null ? Visibility.Collapsed : Visibility.Visible;
        if (place is not { } r)
            return;
        Canvas.SetLeft(part, r.X);
        Canvas.SetTop(part, r.Y - TitleHeight);
        (part.Width, part.Height) = (r.Width, r.Height);
    }

    // Selected zone

    private void OnOverlaySelection() => ZoneList.SelectedItem = _overlay.Zones.Selected;

    private void ZoneList_SelectionChanged(object sender, SelectionChangedEventArgs e) => ShowSelected();

    private void ZoneList_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        // Tabs run sideways.
        if (Preview.Theme?.Tabs != true || VisualTreeHelper.GetChild(ZoneList, 0) is not ScrollViewer scroller)
            return;
        scroller.ScrollToHorizontalOffset(scroller.HorizontalOffset - e.Delta / 2.0);
        e.Handled = true;
    }

    private void ShowSelected()
    {
        _overlay.Zones.Selected = Current;
        DeleteButton.IsEnabled = EditButton.IsEnabled = ShapeCard.IsEnabled = LabelCard.IsEnabled = Current is not null;
        if (Current is null)
            SetEditing(false);
        else
            ZoneList.ScrollIntoView(Current);

        _loading = true;
        var zone = Current ?? new Zone();
        NameBox.Text = zone.Name;
        ZoneColor.Color = Current?.Color;
        ThicknessSlider.Value = zone.Thickness;
        BorderTransparencySlider.Value = zone.BorderTransparency;
        FillTransparencySlider.Value = zone.FillTransparency;
        RoundBox.IsChecked = zone.Rounded;
        SquareBox.IsChecked = !zone.Rounded;
        FontBox.SelectedValue = zone.FontFamily;
        FontSizeBox.SelectedItem = (int)Math.Round(zone.FontSize);
        FontColor.Color = zone.FontColor;
        _loading = false;
        ShowDerived();
    }

    /// <summary>Everything that only shows the zone and cannot be edited.</summary>
    private void ShowDerived()
    {
        ZoneCount.Text = _zones.Count.ToString("00");
        ThicknessText.Text = $"{ThicknessSlider.Value} px";
        BorderTransparencyText.Text = $"{BorderTransparencySlider.Value}%";
        FillTransparencyText.Text = $"{FillTransparencySlider.Value}%";
        Preview.Zone = Current;
        Preview.InvalidateVisual();

        SummaryName.Text = Current?.Name;
        SummaryText.Text = Current is { } zone
            ? $"{(zone.Rounded ? "둥근 모서리" : "각진 모서리")}  ·  {zone.Thickness} px  ·  {zone.Color}" : "구역을 추가하세요.";
        SampleText.Text = Current?.Name;
        if (Current is not { } shown)
        {
            SampleBox.Background = null;
            return;
        }

        SampleText.FontFamily = new FontFamily(shown.FontFamily);
        SampleText.FontSize = shown.FontSize;
        SampleText.Foreground = new SolidColorBrush(ZonePainter.Ink(shown));
        SampleBox.Background = new SolidColorBrush(ZonePainter.Parse(shown.Color));
    }

    private void Edit(Action<Zone> change)
    {
        if (_loading || Current is not { } zone)
            return;
        change(zone);
        Changed();
    }

    private void Changed()
    {
        _overlay.Zones.InvalidateVisual();
        Save();
    }

    private void Save()
    {
        ShowDerived();
        _store.Save(_zones);
    }

    private void NameBox_TextChanged(object sender, TextChangedEventArgs e) => Edit(zone =>
    {
        zone.Name = NameBox.Text;
        ZoneList.Items.Refresh();
    });

    private void Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => Edit(zone =>
    {
        zone.Thickness = (int)ThicknessSlider.Value;
        zone.BorderTransparency = (int)BorderTransparencySlider.Value;
        zone.FillTransparency = (int)FillTransparencySlider.Value;
    });

    private void Corners_Changed(object sender, RoutedEventArgs e) => Edit(zone => zone.Rounded = RoundBox.IsChecked == true);

    private void FontBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => Edit(zone =>
        zone.FontFamily = FontBox.SelectedValue as string ?? zone.FontFamily);

    private void FontSizeBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => Edit(zone =>
        zone.FontSize = FontSizeBox.SelectedItem as int? ?? zone.FontSize);

    private void ResetLabel_Click(object sender, RoutedEventArgs e) => Edit(zone => (zone.LabelAt, zone.LabelWidth, zone.LabelHeight) = (null, null, null));

    private static string LocalName(FontFamily font) =>
        font.FamilyNames.TryGetValue(XmlLanguage.GetLanguage(CultureInfo.CurrentUICulture.Name), out var name) ? name : font.Source;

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
            Color = NewZoneColors[_zones.Count % NewZoneColors.Length],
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

    // Editing on the desktop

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
        Preview.Visibility = editing ? Visibility.Hidden : Visibility.Visible;
        Topmost = editing;
        if (!editing)
            Shell().UndoMinimizeAll();
    }

    // Program

    private void Autostart_Changed(object sender, RoutedEventArgs e)
    {
        if (!_loading)
            Autostart.Enabled = AutostartBox.IsChecked == true;
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Exit_Click(object sender, RoutedEventArgs e) => Application.Current.Shutdown();
}
