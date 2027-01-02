// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using Geometry = Jam.VisualEditorGeometry;

namespace Jam;

internal partial class VisualEditor : UserControl
{
    readonly Display[] displays;
    readonly List<WindowChoice> choices = [];
    int index = -1;
    WindowChoice? Current => index < 0 ? null : choices[index];
    Rect[] frames = [];
    bool updating;
    Rect[] BoardFrames => frames;
    bool SnapEnabled => Snap.IsChecked == true;
    readonly Border vertical = Guide(), horizontal = Guide();
    readonly Dictionary<Display, TextBlock> emptyDisplays = [];

    readonly Layout? original;
    static bool sidebarFirst = true; // Session preference shared by successive workspace editors.
    bool layoutChanged;
    internal bool HasChanges => layoutChanged || WorkspaceName.Text != (original?.Name ?? "") ||
        FocusMode.IsChecked != (original?.FocusMode ?? false);
    internal Live[] Result => choices.Where(c => c.Included).Select(c => c.Item).ToArray();

    internal VisualEditor(Display[] displays, Layout? original = null)
    {
        InitializeComponent();
        this.displays = displays;
        this.original = original;
        WorkspaceName.Text = original?.Name ?? "";
        FocusMode.IsChecked = original?.FocusMode ?? false;
        QuickLayout.ItemsSource = Presets;
        QuickLayout.SelectedIndex = 0;
        QuickLayout.SelectionChanged += (_, _) => UpdatePreset();
        ArrangeButton.Click += (_, _) => Arrange(QuickLayout.SelectedIndex);
        Monitor.ItemsSource = displays.Select(d => d.Label).ToArray();
        Monitor.SelectionChanged += (_, _) =>
        {
            if (!updating && Current != null && Monitor.SelectedIndex >= 0)
                Change(Geometry.Transfer(Current.Item, displays[Monitor.SelectedIndex]));
        };
        State.SelectionChanged += (_, _) =>
        {
            if (!updating && Current != null && State.SelectedIndex >= 0)
                Change(Current.Item with { Maximized = State.SelectedIndex is 1 or 3,
                    Minimized = State.SelectedIndex >= 2, NormalPlacement = null });
        };
        Reset.Click += (_, _) => { if (Current != null) Change(Current.Original); };
        MoveSidebar.Click += (_, _) =>
        {
            sidebarFirst = !sidebarFirst;
            Reflow();
            MoveSidebar.UpdateLayout();
            MoveSidebar.BringIntoView();
        };
        Viewport.SizeChanged += (_, _) => Reflow();
        LayoutArea.SizeChanged += (_, _) => Reflow();
        EditArea.SizeChanged += (_, _) => ReflowTools();
        Board.SizeChanged += (_, _) => DrawMonitors();
        IsVisibleChanged += (_, _) => { if (!IsVisible) DockCanvas(); };
        Unloaded += (_, _) => DockCanvas();
        Board.MouseLeftButtonDown += (_, _) => Board.Focus();
        Board.MouseMove += (_, e) =>
        {
            if (gesture != null && e.LeftButton == MouseButtonState.Pressed) DragTo(e.GetPosition(Board));
        };
        Board.MouseLeftButtonUp += (_, e) =>
        {
            if (gesture != null) DragTo(e.GetPosition(Board));
            Board.ReleaseMouseCapture();
        };
        Board.LostMouseCapture += (_, _) => EndDrag();
        Board.PreviewKeyDown += Navigate;
        Reflow();
        SelectWindow(-1);
    }

    internal Action? SaveDraft { get; set; }

    internal void HandleShortcut(KeyEventArgs e)
    {
        if (gesture != null || e.OriginalSource is ComboBox { IsDropDownOpen: true } or ComboBoxItem) return;
        if (e.Key == Key.F2 && Keyboard.Modifiers == ModifierKeys.None && Rename.IsVisible)
            Rename.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        else if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control)
            SaveDraft?.Invoke();
        else if (e.Key == Key.P && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            if (!e.IsRepeat && LayoutArea.IsEnabled) ToggleCanvas();
        }
        else return;
        e.Handled = true;
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property != FontSizeProperty || LayoutArea == null) return;
        Reflow();
        ReflowTools();
    }

    void Reflow()
    {
        Resources["EditorCaptionSize"] = CanvasSurface.Resources["EditorCaptionSize"] = Math.Max(12, FontSize * .9);
        Resources["EditorHeadingSize"] = FontSize * 1.15;
        var width = LayoutArea.ActualWidth;
        NameColumn.Width = new(Math.Clamp(width * .18, 110, 270));
        bool stacked = LayoutArea.ActualWidth < FontSize * 46;
        double listWidth = stacked ? 0 : Math.Max(FontSize * 16, Math.Min(width * .205, 350));
        LeftSidebar.Width = new(sidebarFirst ? listWidth : 0);
        RightSidebar.Width = new(sidebarFirst ? 0 : listWidth);
        // Leave enough of the editor visible to reach the outer scroll bar below the window list.
        double listHeight = Math.Max(56 + FontSize * 3, Math.Min(Viewport.ActualHeight * .45, FontSize * 12));
        TopSidebar.Height = new(stacked && sidebarFirst ? listHeight : 0);
        BottomSidebar.Height = new(stacked && !sidebarFirst ? listHeight : 0);
        int side = sidebarFirst ? 0 : 2;
        Grid.SetColumn(Inspector, stacked ? 1 : side);
        Grid.SetRow(Inspector, stacked ? side : 1);
        Inspector.BorderThickness = stacked
            ? (sidebarFirst ? new Thickness(0, 0, 0, 1) : new Thickness(0, 1, 0, 0))
            : (sidebarFirst ? new Thickness(0, 0, 1, 0) : new Thickness(1, 0, 0, 0));
        var (glyph, direction) = stacked
            ? (sidebarFirst ? ("\uE74B", "bottom") : ("\uE74A", "top"))
            : (sidebarFirst ? ("\uE72A", "right") : ("\uE72B", "left"));
        MoveSidebar.Content = glyph;
        var caption = $"Move Windows panel to the {direction}";
        MoveSidebar.ToolTip = caption;
        AutomationProperties.SetName(MoveSidebar, caption);
    }

    void ReflowTools()
    {
        bool wrap = EditArea.ActualWidth < FontSize * 54;
        Grid.SetRow(Options, wrap ? 1 : 0);
        Grid.SetColumn(Options, wrap ? 0 : 1);
        Options.Margin = wrap ? new(0, 5, 0, 0) : new(10, 0, 0, 0);
        bool stacked = EditArea.ActualWidth < FontSize * 59;
        SelectedColumn.Width = stacked ? new(0) : new(1.1, GridUnitType.Star);
        PositionColumn.Width = stacked ? new(0) : new(1.5, GridUnitType.Star);
        Grid.SetColumn(SelectedWindow, stacked ? 1 : 0);
        Grid.SetColumn(Position, stacked ? 2 : 3);
        Position.Margin = new(stacked ? 5 : 12, 0, 0, 0);
        Grid.SetRow(DisplayTools, stacked ? 1 : 0);
        Grid.SetRow(StateTools, stacked ? 1 : 0);
        DisplayTools.Margin = new(0, stacked ? 8 : 0, 5, 0);
        StateTools.Margin = new(5, stacked ? 8 : 0, 0, 0);
        bool compact = EditArea.ActualWidth < FontSize * 38;
        Grid.SetRow(Reset, compact ? 2 : stacked ? 1 : 0);
        Grid.SetColumn(Reset, compact ? 1 : 4);
        Grid.SetColumnSpan(Reset, compact ? 2 : 1);
        Reset.Margin = compact ? new(0, 8, 0, 0) : new(12, 0, 0, 0);
    }

    void UpdatePreset()
    {
        if (gesture != null) return;
        var (hint, edits) = Plan(QuickLayout.SelectedIndex);
        PresetHint.Text = edits.Length == 0 ? hint : "Window order  " +
            string.Join(" → ", edits.Select(edit => edit.Item.Name));
        ArrangeButton.IsEnabled = edits.Length > 0;
    }

    static Border Guide()
    {
        var line = new System.Windows.Shapes.Line
        {
            X1 = 2, Y1 = 2, StrokeThickness = 2, StrokeDashArray = new() { 4, 2 }
        };
        line.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "TextFillColorPrimaryBrush");
        var guide = new Border { IsHitTestVisible = false, Child = line, Visibility = Visibility.Collapsed };
        guide.SetResourceReference(Border.BackgroundProperty, "SolidBackgroundFillColorBaseBrush");
        Panel.SetZIndex(guide, 2);
        return guide;
    }

    void DragTo(Point point) => DragToPoint(point, Keyboard.Modifiers.HasFlag(ModifierKeys.Control));

    void EndDrag()
    {
        if (gesture is not { } drag) return;
        if (Current?.Item != drag.Item) layoutChanged = true;
        gesture = null;
        ShowGuides(null, null);
        Board.ReleaseMouseCapture();
        UpdatePreset();
    }

    void ShowGuides(Rect? x, Rect? y)
    {
        Show(vertical, x, true);
        Show(horizontal, y, false);

        static void Show(Border guide, Rect? bounds, bool upright)
        {
            guide.Visibility = bounds == null ? Visibility.Collapsed : Visibility.Visible;
            if (bounds is not Rect rect) return;
            Locate(guide, Rect.Inflate(rect, upright ? 1 : 6, upright ? 6 : 1));
            var line = (System.Windows.Shapes.Line)guide.Child;
            line.X2 = guide.Width - 2;
            line.Y2 = guide.Height - 2;
        }
    }

    ContentControl MakeTile(int index, Live item)
    {
        var tile = new ContentControl
        {
            Template = (ControlTemplate)FindResource("WindowTile"),
            Content = AppIcons.Badge(item, 30),
            Focusable = false, IsTabStop = false
        };
        tile.MouseLeftButtonDown += (_, e) =>
        {
            bool resize = e.OriginalSource is Border { Name: "Grip" };
            SelectWindow(index);
            Board.Focus();
            if (Board.CaptureMouse()) BeginDrag(e.GetPosition(Board), resize);
            e.Handled = true;
        };
        return tile;
    }

    static void Locate(FrameworkElement element, Rect bounds)
    {
        Canvas.SetLeft(element, bounds.X);
        Canvas.SetTop(element, bounds.Y);
        element.Width = bounds.Width;
        element.Height = bounds.Height;
    }

    void DrawMonitors()
    {
        Board.ReleaseMouseCapture();
        Board.Children.Clear();
        emptyDisplays.Clear();
        Board.Children.Add(vertical);
        Board.Children.Add(horizontal);
        double captionHeight = Math.Ceiling(Math.Max(12, FontSize * .9) * 1.5) + 6;
        frames = Geometry.Frames(displays, Board.RenderSize, captionHeight);
        var captions = Geometry.Captions(frames, Board.ActualWidth);
        for (int i = 0; i < displays.Length; i++)
        {
            var display = displays[i];
            var frame = frames[i];
            var empty = new TextBlock
            {
                Text = "No windows", HorizontalAlignment = HorizontalAlignment.Center,
                Style = (Style)FindResource("CaptionText"), TextTrimming = TextTrimming.CharacterEllipsis
            };
            emptyDisplays.Add(display, empty);
            var bezel = new Border { BorderThickness = new(1), Child = empty };
            bezel.SetResourceReference(Border.BorderBrushProperty, "ControlStrongStrokeColorDefaultBrush");
            bezel.SetResourceReference(Border.BackgroundProperty, "CardBackgroundFillColorDefaultBrush");
            Locate(bezel, frame);
            Board.Children.Add(bezel);
            string name = display.Label + (display.Primary ? " · Primary" : "");
            var caption = captions[i];
            string pixels = $"{display.Bounds.W} × {display.Bounds.H}";
            var label = new TextBlock
            {
                TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
                Width = caption.Width, ToolTip = $"{name}  {pixels}"
            };
            label.SetResourceReference(FontSizeProperty, "EditorCaptionSize");
            label.Inlines.Add(new Run("\uE7F4") { FontFamily = new("Segoe Fluent Icons, Segoe MDL2 Assets") });
            label.Inlines.Add(new Run("  " + name) { FontWeight = FontWeights.SemiBold });
            if (caption.Width > FontSize * 16) label.Inlines.Add("  " + pixels);
            Canvas.SetLeft(label, caption.X);
            Canvas.SetTop(label, caption.Y);
            Board.Children.Add(label);
        }
        for (int i = 0; i < choices.Count; i++)
        {
            if (!choices[i].Included) continue;
            Board.Children.Add(choices[i].Tile);
            DrawTile(i);
        }
        UpdateEmptyDisplays();
    }

    void UpdateEmptyDisplays()
    {
        foreach (var (display, empty) in emptyDisplays)
            empty.Visibility = choices.Any(choice => choice.Included && Geometry.Screen(choice.Item, displays) == display)
                ? Visibility.Collapsed : Visibility.Visible;
    }

    void DrawTile(int i)
    {
        var item = choices[i].Item;
        var screen = Geometry.Screen(item, displays);
        var tile = choices[i].Tile;
        var bounds = Geometry.Preview(item, screen, frames[Array.IndexOf(displays, screen)]);
        var box = Geometry.Visible(item, screen);
        tile.DataContext = new
        {
            item.Name, Dimensions = $"{box.W} × {box.H}",
            Roomy = bounds.Height >= 63 + FontSize * 4 && bounds.Width >= FontSize * 7
        };
        tile.ToolTip = $"{item.Name}  ·  {item.Position}";
        AutomationProperties.SetName(tile, tile.ToolTip.ToString());
        Locate(tile, bounds);
    }

    internal void SelectWindow(int next)
    {
        Board.ReleaseMouseCapture();
        Current?.Highlight(false);
        index = next;
        Current?.Highlight(true);
        Board.Focusable = Tools.IsEnabled = Current != null;
        if (Current == null)
        {
            UpdatePreset();
            Monitor.SelectedIndex = State.SelectedIndex = -1;
            ActiveIcon.Content = null;
            ActiveName.Text = "";
            CanvasName.Text = "Layout preview";
            CanvasDisplay.Text = "";
            Details.Text = "Check a window to add it to the layout.";
            AutomationProperties.SetName(Board, Details.Text);
            return;
        }
        Current.Row.BringIntoView();
        ActiveIcon.Content = AppIcons.Badge(Current.Item, 18);
        ActiveName.Text = Current.Item.Name;
        ShowPlacement();
    }

    void Change(Live item)
    {
        if (Current == null || Current.Item == item) return;
        bool transferred = Current.Item.Screen != item.Screen;
        Current.Item = item;
        if (transferred) UpdateEmptyDisplays();
        RefreshWindow(index);
        ShowPlacement();
    }

    void RefreshWindow(int i)
    {
        choices[i].Describe();
        DrawTile(i);
        if (gesture == null) layoutChanged = true;
    }

    void ShowPlacement()
    {
        if (Current is not { Item: var item }) return;
        var screen = Geometry.Screen(item, displays);
        var box = Geometry.Visible(item, screen);
        updating = true;
        Monitor.SelectedIndex = Array.IndexOf(displays, screen);
        State.SelectedIndex = (item.Minimized ? 2 : 0) + (item.Maximized ? 1 : 0);
        updating = false;
        Reset.IsEnabled = item != Current?.Original;
        UpdatePreset();
        var fallback = screen.Id != item.Screen.Id ? $"Saved display disconnected. Preview on {screen.Label}  ·  " : "";
        CanvasName.Text = item.Name;
        CanvasDisplay.Text = $"    |    {screen.Label}" + (screen.Primary ? " · Primary" : "");
        Details.Text = $"{fallback}{box.W} × {box.H} · X {box.X - screen.Work.X} Y {box.Y - screen.Work.Y}";
        AutomationProperties.SetName(Board, $"{item.Name}, {screen.Label}, {item.StateLabel}, {Details.Text}");
    }

    void Navigate(object sender, KeyEventArgs e)
    {
        if (Current == null || gesture != null || Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) return;
        int step = Keyboard.Modifiers.HasFlag(ModifierKeys.Control) ? 1 : 10;
        int dx = e.Key switch { Key.Left => -step, Key.Right => step, _ => 0 };
        int dy = e.Key switch { Key.Up => -step, Key.Down => step, _ => 0 };
        if (dx == 0 && dy == 0) return;
        var item = Current.Item;
        Change(Geometry.Adjust(item, Geometry.Screen(item, displays), dx, dy,
            Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)));
        e.Handled = true;
    }
}
