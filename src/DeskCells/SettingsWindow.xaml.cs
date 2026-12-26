using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;

namespace DeskCells;

/// <summary>Edits the zones. Every change is saved without asking and can be undone.</summary>
public partial class SettingsWindow : Window
{
    private const double MinPartsHeight = 506;
    private const double HintHeight = 90; // With its margins.
    private static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);
    private static readonly string[] NewZoneColors = ["#00C8FF", "#4CAF50", "#FFC107", "#FF5722", "#E91E63", "#9C27B0"];

    private readonly OverlayWindow _overlay;
    private readonly List<Zone> _zones;
    private readonly ZoneStore _store;
    private bool _loading = true; // While controls are filled in, so that does not count as an edit.
    private bool _editing;
    private bool _drawing; // Only while editing.
    private bool _editingForDrawing; // Editing began with the new zone, so cancelling that ends it.
    private bool _closed;
    private double _grown; // By how much the window became higher for the hint.

    /// <summary>Copies of all zones, and which one was selected.</summary>
    private sealed record State(IReadOnlyList<Zone> Zones, int Selected);

    private readonly History<State>? _history; // Null only while the constructor fills in the list.
    private readonly DispatcherTimer _saveTimer = new(); // Runs only while there is something left to save.

    internal SettingsWindow(OverlayWindow overlay, List<Zone> zones, ZoneStore store)
    {
        (_overlay, _zones, _store) = (overlay, zones, store);
        InitializeComponent();
        _saveTimer.Tick += (_, _) => SaveNow();

        AutostartBox.IsChecked = Autostart.Enabled;
        FontBox.ItemsSource = LabelFonts.Offered(Fonts.SystemFontFamilies.Select(f => f.Source));
        FontSizeBox.ItemsSource = Enumerable.Range(Zone.MinFontSize, Zone.MaxFontSize - Zone.MinFontSize + 1).ToList();
        LanguageBox.ItemsSource = Texts.Languages;
        LanguageBox.SelectedValue = Texts.Language;
        ShowChoices();
        _loading = false;

        // Icons fill up from the left, so stay out of the way on the right.
        ApplyTheme();
        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 48);
        Left = SystemParameters.WorkArea.Right - Width - 24;
        Top = SystemParameters.WorkArea.Top + 24;

        ZoneList.ItemsSource = _zones;
        ZoneList.SelectedItem = overlay.Zones.Selected ?? _zones.FirstOrDefault();
        ShowSelected();
        _history = new(Snapshot());
        ZoneColor.Picked += color => Edit(zone =>
        {
            zone.Color = color!;
            ZoneList.Items.Refresh();
        });
        FontColor.Picked += color => Edit(zone => zone.FontColor = color);
        LabelColor.Picked += color => Edit(zone => zone.LabelColor = color);
        overlay.Zones.SelectionChanged += OnOverlaySelection;
        overlay.Zones.LayoutChanged += Changed;
        overlay.Zones.NameEditRequested += EditName;
        overlay.Zones.Drawn += OnDrawn;
        SystemEvents.UserPreferenceChanged += OnWindowsSettingChanged;
        ShowHistory();
        Loaded += (_, _) => (_zones.Count == 0 ? AddButton : (UIElement)ZoneList).Focus();
    }

    private Zone? Current => ZoneList.SelectedItem as Zone;

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!_saveTimer.IsEnabled || SaveNow())
            return;
        e.Cancel = MessageBox.Show(this, Texts.Get("CloseAnyway", SaveProblemText.Text),
            Title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes;
    }

    protected override void OnClosed(EventArgs e)
    {
        _closed = true;
        _saveTimer.Stop();
        SetEditing(false);
        _overlay.Zones.SelectionChanged -= OnOverlaySelection;
        _overlay.Zones.LayoutChanged -= Changed;
        _overlay.Zones.NameEditRequested -= EditName;
        _overlay.Zones.Drawn -= OnDrawn;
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
        SaveNow();
    }

    private void ApplyTheme() => SettingsTheme.Find(_store.Theme).ApplyTo(Resources);

    // Language

    private void LanguageBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading)
            return;
        _store.Language = (string)LanguageBox.SelectedValue;
        Texts.Use(_store.Language, Application.Current.Resources);
        _loading = true;
        ShowChoices();
        _loading = false;
        ShowSelected();
        _overlay.Zones.InvalidateVisual();
        SaveNow();
    }

    /// <summary>The lists whose entries are in the chosen language.</summary>
    private void ShowChoices()
    {
        StyleBox.ItemsSource = BorderStyle.All.Select(s => new Choice(s.Name, Texts.Get("Style." + s.Name))).ToList();
        ThemeBox.ItemsSource = SettingsTheme.All.Select(t => t.Name).Prepend(SettingsTheme.Auto)
            .Select(name => new Choice(name, name is SettingsTheme.Auto or "Dock" or "Orbit" ? Texts.Get("Theme." + name) : name)).ToList();
        ThemeBox.SelectedValue = SettingsTheme.All.Any(t => t.Name == _store.Theme) ? _store.Theme : SettingsTheme.Auto;
    }

    // Selected zone

    private void OnOverlaySelection() => ZoneList.SelectedItem = _overlay.Zones.Selected;

    private void ZoneList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading)
            return;
        StopDrawing(); // The user turned to another zone.
        ShowSelected();
        _history?.Replace(Snapshot()); // So that undo comes back to the zone that was changed.
    }

    /// <summary>After zones were added or removed. The list drops its selection on the way, which must not end editing.</summary>
    private void ShowZones(Zone? selected)
    {
        _loading = true;
        ZoneList.Items.Refresh();
        ZoneList.SelectedItem = selected;
        _loading = false;
        ShowSelected();
    }

    private void ShowSelected()
    {
        _overlay.Zones.Selected = Current;
        DeleteButton.IsEnabled = DuplicateButton.IsEnabled = EditButton.IsEnabled = ShapeCard.IsEnabled = LabelCard.IsEnabled = Current is not null;
        if (Current is null)
            SetEditing(false);
        else
            ZoneList.ScrollIntoView(Current);

        _loading = true;
        var zone = Current ?? new Zone();
        NameBox.Text = zone.Name;
        StyleBox.SelectedValue = BorderStyle.Find(zone.Style).Name;
        ZoneColor.Color = Current?.Color;
        ThicknessSlider.Value = zone.Thickness;
        BorderTransparencySlider.Value = zone.BorderTransparency;
        FillTransparencySlider.Value = zone.FillTransparency;
        RoundBox.IsChecked = zone.Rounded;
        SquareBox.IsChecked = !zone.Rounded;
        FontBox.SelectedItem = zone.FontFamily;
        FontSizeBox.SelectedItem = (int)Math.Round(zone.FontSize);
        FontColor.Color = zone.FontColor;
        LabelColor.Color = zone.LabelColor;
        _loading = false;
        ShowDerived();
    }

    /// <summary>Everything that only shows the zones and cannot be edited.</summary>
    private void ShowDerived()
    {
        ZoneCount.Text = $"{_zones.Count}";
        ApplyButton.IsEnabled = _zones.Count > 1;
        ApplyButton.Opacity = ApplyButton.IsEnabled ? 1 : 0.45;
        NoZones.Visibility = _zones.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        AddButton.Style = (Style)FindResource(_zones.Count == 0 && !_drawing ? "Primary" : typeof(Button)); // The only thing to do.
        if (Current is { } zone)
        {
            FontColor.AutoColor = $"#{ZonePainter.AutoInk(ZonePainter.LabelBack(zone)).ToString()[3..]}";
            LabelColor.AutoColor = zone.Color;
            CornersBox.IsEnabled = BorderStyle.Find(zone.Style).CanRound;
            CornersBox.Opacity = CornersBox.IsEnabled ? 1 : 0.45;
        }
        else
        {
            FontColor.AutoColor = LabelColor.AutoColor = null;
        }

        ThicknessText.Text = $"{ThicknessSlider.Value} px";
        BorderTransparencyText.Text = $"{BorderTransparencySlider.Value}%";
        FillTransparencyText.Text = $"{FillTransparencySlider.Value}%";
    }

    /// <summary>Quick changes in a row with the same key are undone together.</summary>
    private void Edit(Action<Zone> change, string? key = null)
    {
        if (_loading || Current is not { } zone)
            return;
        change(zone);
        Changed(key);
    }

    private void Changed(string? key = null)
    {
        _overlay.Zones.InvalidateVisual();
        ShowDerived();
        _history!.Record(Snapshot(), key, DateTime.UtcNow);
        ShowHistory();
        if (key is null)
            SaveNow();
        else
            SaveSoon(SaveDelay);
    }

    // Copying the look to the other zones

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        ShowApply();
        ApplyPopup.IsOpen = true;
    }

    private void ApplyPart_Click(object sender, RoutedEventArgs e) => ShowApply();

    private Look ApplyLook => (ApplyBorderBox.IsChecked == true ? Look.Border : 0) | (ApplyColorsBox.IsChecked == true ? Look.Colors : 0) |
        (ApplyTextBox.IsChecked == true ? Look.Text : 0);

    private void ShowApply()
    {
        var others = _zones.Count - 1;
        ApplyNowButton.Content = others == 1 ? Texts.Get("ApplyOne") : Texts.Get("ApplyMany", others);
        ApplyNowButton.IsEnabled = ApplyLook != 0;
    }

    private void ApplyNow_Click(object sender, RoutedEventArgs e)
    {
        ApplyPopup.IsOpen = false;
        Edit(zone =>
        {
            foreach (var other in _zones.Where(z => z != zone))
                other.CopyLook(zone, ApplyLook);
            ZoneList.Items.Refresh();
        });
    }

    // Without this, the click that closes the popup would open it again.
    private void ApplyPopup_Opened(object? sender, EventArgs e)
    {
        ApplyButton.IsHitTestVisible = false;
        ApplyParts.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }

    private void ApplyPopup_Closed(object? sender, EventArgs e) => ApplyButton.IsHitTestVisible = true;

    private void ApplyPopup_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
            return;
        ApplyPopup.IsOpen = false;
        ApplyButton.Focus();
        e.Handled = true;
    }

    // Undo

    private State Snapshot() => new([.. _zones.Select(z => z.Copy())], ZoneList.SelectedIndex);

    private void ShowHistory() => (UndoButton.IsEnabled, RedoButton.IsEnabled) = (_history!.CanUndo, _history.CanRedo);

    private void Undo_Click(object sender, RoutedEventArgs e) => Undo();

    private void Redo_Click(object sender, RoutedEventArgs e) => Redo();

    private void Undo()
    {
        _overlay.Zones.EndDrag(); // Counts as a change of its own.
        if (_history!.CanUndo)
            Restore(_history.Undo());
    }

    private void Redo()
    {
        _overlay.Zones.EndDrag();
        if (_history!.CanRedo)
            Restore(_history.Redo());
    }

    private void Restore(State state)
    {
        _zones.Clear();
        _zones.AddRange(state.Zones.Select(z => z.Copy()));
        ShowZones(_zones.ElementAtOrDefault(state.Selected) ?? _zones.FirstOrDefault());
        _overlay.Zones.InvalidateVisual();
        ShowHistory();
        SaveNow();
    }

    // Saving

    private void SaveSoon(TimeSpan delay)
    {
        _saveTimer.Stop();
        _saveTimer.Interval = delay;
        _saveTimer.Start();
    }

    /// <summary>False if it failed; then the window says so and keeps trying.</summary>
    private bool SaveNow()
    {
        try
        {
            _store.Save(_zones);
            _saveTimer.Stop();
            SaveProblem.Visibility = Visibility.Collapsed;
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            SaveProblemText.Text = Texts.Get("SaveProblem", e.Message);
            SaveProblem.Visibility = Visibility.Visible;
            SaveSoon(RetryDelay);
            return false;
        }
    }

    private void SaveAgain_Click(object sender, RoutedEventArgs e) => SaveNow();

    // Controls

    private void NameBox_TextChanged(object sender, TextChangedEventArgs e) => Edit(zone =>
    {
        zone.Name = NameBox.Text;
        ZoneList.Items.Refresh();
    }, "name");

    private void Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => Edit(zone =>
    {
        zone.Thickness = (int)ThicknessSlider.Value;
        zone.BorderTransparency = (int)BorderTransparencySlider.Value;
        zone.FillTransparency = (int)FillTransparencySlider.Value;
    }, ((Slider)sender).Name);

    private void Corners_Changed(object sender, RoutedEventArgs e) => Edit(zone => zone.Rounded = RoundBox.IsChecked == true);

    private void StyleBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => Edit(zone =>
        zone.Style = StyleBox.SelectedValue as string ?? zone.Style);

    private void FontBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => Edit(zone =>
        zone.FontFamily = FontBox.SelectedItem as string ?? zone.FontFamily);

    private void FontSizeBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => Edit(zone =>
        zone.FontSize = FontSizeBox.SelectedItem as int? ?? zone.FontSize);

    private void ResetLabel_Click(object sender, RoutedEventArgs e) => Edit(zone => (zone.LabelAt, zone.LabelWidth, zone.LabelHeight) = (null, null, null));

    private void EditName()
    {
        Activate();
        NameBox.Focus();
        NameBox.SelectAll();
    }

    /// <summary>The user draws the new zone on the desktop. While that lasts, the same button cancels it.</summary>
    private void Add_Click(object sender, RoutedEventArgs e)
    {
        if (_drawing)
        {
            CancelDrawing();
            return;
        }

        _editingForDrawing = !_editing;
        StartEditing(() => ShapeKeys.Focus());
        _overlay.Zones.StartDrawing(NewZone());
        ShowDrawing(true);
    }

    private Zone NewZone() => new()
    {
        Name = Texts.Get("NewName", _zones.Count + 1),
        Color = NewZoneColors[_zones.Count % NewZoneColors.Length],
    };

    private void OnDrawn(Zone zone)
    {
        StopDrawing();
        AddZone(zone);
    }

    private void StopDrawing()
    {
        if (!_drawing)
            return;
        _overlay.Zones.StopDrawing();
        ShowDrawing(false);
    }

    private void CancelDrawing()
    {
        StopDrawing();
        if (_editingForDrawing)
            SetEditing(false);
    }

    private void ShowDrawing(bool drawing)
    {
        _drawing = drawing;
        AddIcon.Visibility = drawing ? Visibility.Collapsed : Visibility.Visible;
        AddCaption.SetResourceReference(TextBlock.TextProperty, drawing ? "T.Cancel" : "T.NewZone");
        AddButton.SetResourceReference(AutomationProperties.NameProperty, drawing ? "T.Cancel" : "T.NewZone");
        AddButton.SetResourceReference(ToolTipProperty, drawing ? "T.Cancel" : "T.NewZoneTip");
        MouseHint.SetResourceReference(TextBlock.TextProperty, drawing ? "T.DrawMouse" : "T.ShapeMouse");
        KeyboardHint.SetResourceReference(TextBlock.TextProperty, drawing ? "T.DrawKeyboard" : "T.ShapeKeyboard");
        ShapeKeys.SetResourceReference(AutomationProperties.NameProperty, drawing ? "T.Draw" : "T.Shape");
        ShapeKeys.SetResourceReference(AutomationProperties.HelpTextProperty, drawing ? "T.DrawHelp" : "T.ShapeHelp");
        ShowDerived();
    }

    /// <summary>For a new zone without the mouse.</summary>
    private void AddInTheMiddle()
    {
        StopDrawing();
        // Around the middle of the screen, away from the icons that fill up from the left.
        GridPoint middle = new(8, 4);
        if (_overlay.Zones.Grid is { } grid)
        {
            var last = _overlay.Zones.LastCorner(grid);
            middle = new(Math.Max(2, last.Column / 2), Math.Max(1, last.Row / 2));
        }

        int left = middle.Column - 2, right = middle.Column + 2, top = middle.Row - 1, bottom = middle.Row + 1;
        var zone = NewZone();
        zone.Corners = [new(left, top), new(right, top), new(right, bottom), new(left, bottom)];
        AddZone(zone);
    }

    private void Duplicate_Click(object sender, RoutedEventArgs e)
    {
        if (Current is not { } zone)
            return;
        StopDrawing();
        var copy = zone.Copy();
        copy.Name = Texts.Get("CopyName", zone.Name);
        if (copy.Name.Length > NameBox.MaxLength)
            copy.Name = zone.Name;

        // One cell further, or back if that leaves the screen, so that both can be seen.
        var last = _overlay.Zones.Grid is { } grid ? _overlay.Zones.LastCorner(grid) : new GridPoint(int.MaxValue, int.MaxValue);
        copy.Move(zone.Corners.Max(p => p.Column) < last.Column ? 1 : -1, zone.Corners.Max(p => p.Row) < last.Row ? 1 : -1);
        AddZone(copy);
    }

    /// <summary>Goes straight on to shaping it on the desktop, where it might be hidden behind other windows.</summary>
    private void AddZone(Zone zone)
    {
        _zones.Add(zone);
        ShowZones(zone);
        Changed();
        StartEditing(EditName);
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (Current is not { } zone || MessageBox.Show(this, Texts.Get("DeleteQuestion", zone.Name),
                Title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;
        var index = _zones.IndexOf(zone);
        _zones.Remove(zone);
        ShowZones(_zones.ElementAtOrDefault(Math.Min(index, _zones.Count - 1)));
        Changed();
    }

    // Editing on the desktop

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (_editing)
            SetEditing(false);
        else
            StartEditing(() => ShapeKeys.Focus());
    }

    private async void StartEditing(Action focus)
    {
        if (!_editing)
        {
            // Show the desktop. This window hides meanwhile: the shell would later put every window it minimized
            // back to its old size and place.
            SetEditing(true);
            WindowState = WindowState.Normal;
            Hide();
            Shell().MinimizeAll();
            await Task.Delay(500); // The shell minimizes asynchronously and does not report when it is done.
            if (_closed)
                return;
            Show();
            Activate();
        }

        if (_editing)
            focus();
    }

    // The button stands for the shape: pressing it with Space or Enter picks the next corner, or makes the new zone.
    private void ShapeKeys_Click(object sender, RoutedEventArgs e)
    {
        if (_drawing)
            AddInTheMiddle();
        else
            _overlay.Zones.PickNextCorner();
    }

    private void ShapeKeys_KeyDown(object sender, KeyEventArgs e)
    {
        var shape = _overlay.Zones;
        Action? action = e.Key switch
        {
            Key.Left => () => shape.MovePicked(-1, 0),
            Key.Right => () => shape.MovePicked(1, 0),
            Key.Up => () => shape.MovePicked(0, -1),
            Key.Down => () => shape.MovePicked(0, 1),
            Key.Insert => shape.AddCorner,
            Key.Delete => shape.RemoveCorner,
            _ => null,
        };
        action?.Invoke();
        e.Handled = action is not null;
    }

    private static dynamic Shell() => Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", throwOnError: true)!)!;

    private void SetEditing(bool editing)
    {
        if (_editing == editing)
            return;
        StopDrawing();
        _editing = editing;
        _overlay.SetEditing(editing);
        EditButton.SetResourceReference(ContentProperty, editing ? "T.DoneEditing" : "T.Edit");
        ShapeKeys.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
        // On a small screen only as far as there is room; the rest scrolls.
        if (editing)
            _grown = Math.Clamp(SystemParameters.WorkArea.Bottom - Top - Height, 0, HintHeight);
        Height += editing ? _grown : -_grown;
        FitParts();
        Topmost = editing;
        if (!editing)
            Shell().UndoMinimizeAll();
    }

    // Keyboard

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        // With a Korean or Japanese input method on, the real key is in ImeProcessedKey.
        var key = e.Key == Key.ImeProcessed ? e.ImeProcessedKey : e.Key;
        Action? action = (Keyboard.Modifiers, key) switch
        {
            (ModifierKeys.Control, Key.Z) => Undo,
            (ModifierKeys.Control, Key.Y) or (ModifierKeys.Control | ModifierKeys.Shift, Key.Z) => Redo,
            (ModifierKeys.Control, Key.N) => () => Add_Click(this, e),
            (ModifierKeys.Control, Key.D) => () => Duplicate_Click(this, e),
            (ModifierKeys.None, Key.F2) when Current is not null => EditName,
            _ => null,
        };
        if (action is null)
            return;
        e.Handled = true;
        if (!e.IsRepeat || key is Key.Z or Key.Y)
            action();
    }

    // Lists and the palette use Escape first.
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || !_editing || e.Key != Key.Escape)
            return;
        if (_drawing)
            CancelDrawing();
        else
            SetEditing(false);
        e.Handled = true;
    }

    private void ZoneList_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Delete)
            return;
        Delete_Click(sender, e);
        e.Handled = true;
    }

    // Program

    private void Autostart_Changed(object sender, RoutedEventArgs e)
    {
        if (!_loading)
            Autostart.Enabled = AutostartBox.IsChecked == true;
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximize_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        var maximized = WindowState == WindowState.Maximized;
        MaximizeButton.SetResourceReference(ToolTipProperty, maximized ? "T.Restore" : "T.Maximize");
        MaximizeButton.SetResourceReference(AutomationProperties.NameProperty, maximized ? "T.Restore" : "T.Maximize");
        MaximizeIcon.Data = Geometry.Parse(maximized ? "M0 3H8V11H0ZM3 3V0H11V8H8" : "M0 0H10V10H0Z");

        // Windows pushes the frame of a maximized window past the screen edges; without a frame that would cut off content.
        var frame = PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_CXSIZEFRAME) + PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_CXPADDEDBORDER);
        Root.Margin = new Thickness(maximized ? frame / VisualTreeHelper.GetDpi(this).DpiScaleX : 0);
    }

    private void Scroller_SizeChanged(object sender, SizeChangedEventArgs e) => FitParts();

    private void FitParts() => Parts.Height = Math.Max(MinPartsHeight + (_editing ? HintHeight : 0), Scroller.ActualHeight);

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Exit_Click(object sender, RoutedEventArgs e)
    {
        Close(); // The user can stay if the last changes cannot be saved.
        if (_closed)
            Application.Current.Shutdown();
    }
}
