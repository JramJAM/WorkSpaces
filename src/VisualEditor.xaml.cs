// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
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

    readonly Layout? original;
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
        LayoutArea.SizeChanged += (_, _) => Reflow();
        Tools.SizeChanged += (_, _) => ReflowTools();
        Board.SizeChanged += (_, _) => DrawMonitors();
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
        SelectWindow(-1);
    }

    void Reflow()
    {
        bool stacked = LayoutArea.ActualWidth < FontSize * 51;
        InspectorColumn.Width = stacked ? new(0) : new(28, GridUnitType.Star);
        InspectorRow.Height = stacked ? new(FontSize * 13) : new(0);
        Grid.SetColumn(Inspector, stacked ? 0 : 1);
        Grid.SetRow(Inspector, stacked ? 0 : 1);
        Inspector.Margin = stacked ? new(0, 0, 0, 10) : new(14, 0, 0, 0);

        bool narrow = LayoutArea.ActualWidth < FontSize * 36;
        FocusColumn.Width = narrow ? new(0) : new(4, GridUnitType.Star);
        Grid.SetColumn(FocusMode, narrow ? 0 : 1);
        Grid.SetRow(FocusMode, narrow ? 1 : 0);
        FocusMode.Margin = narrow ? new(0, 8, 0, 0) : new(0);
    }

    void ReflowTools()
    {
        bool compact = Tools.ActualWidth < FontSize * 37;
        Grid.SetRow(Snap, compact ? 1 : 0);
        Grid.SetColumn(Snap, compact ? 0 : 1);
        Snap.Margin = compact ? new(0, 4, 0, 0) : new(16, 0, 0, 0);
        Grid.SetRow(Reset, compact ? 1 : 0);
        Grid.SetColumn(Reset, compact ? 0 : 2);
        Grid.SetColumnSpan(Reset, compact ? 2 : 1);
        Reset.Margin = compact ? new(0, 8, 0, 0) : new(12, 0, 0, 0);
    }

    void UpdatePreset()
    {
        if (gesture != null) return;
        var (hint, edits) = Plan(QuickLayout.SelectedIndex);
        PresetHint.Text = hint;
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

    sealed record TileIdentity(string Letters, System.Windows.Media.ImageSource? Icon);

    ContentControl MakeTile(int index, Live item)
    {
        var identity = new TileIdentity(WorkspacePreview.Initials(item.Name), null);
        var tile = new ContentControl
        {
            Template = (ControlTemplate)FindResource("WindowTile"),
            DataContext = identity,
            Focusable = false, IsTabStop = false
        };
        tile.Loaded += LoadIcon;
        async void LoadIcon(object sender, RoutedEventArgs args)
        {
            tile.Loaded -= LoadIcon;
            if (await AppIcons.LoadAsync(item.App) is { } icon)
                tile.DataContext = identity with { Icon = icon };
        }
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
        Board.Children.Add(vertical);
        Board.Children.Add(horizontal);
        frames = Geometry.Frames(displays, Board.RenderSize);
        for (int i = 0; i < displays.Length; i++)
        {
            var display = displays[i];
            var frame = frames[i];
            var bezel = new Border { CornerRadius = new(10), BorderThickness = new(2) };
            bezel.SetResourceReference(Border.BorderBrushProperty, "TextFillColorSecondaryBrush");
            Locate(bezel, Rect.Inflate(frame, 4, 4));
            Board.Children.Add(bezel);
            var label = new TextBlock
            {
                Text = $"{display.Label}{(display.Primary ? "  ·  Primary" : "")}  ·  {display.Work.W} × {display.Work.H}",
                TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
                Width = frame.Width
            };
            Canvas.SetLeft(label, frame.Left);
            Canvas.SetTop(label, frame.Bottom + 8);
            Board.Children.Add(label);
        }
        for (int i = 0; i < choices.Count; i++)
        {
            if (!choices[i].Included) continue;
            Board.Children.Add(choices[i].Tile);
            DrawTile(i);
        }
    }

    void DrawTile(int i)
    {
        var item = choices[i].Item;
        var screen = Geometry.Screen(item, displays);
        var tile = choices[i].Tile;
        var name = $"{i + 1}. {item.Name}";
        var state = item.Minimized ? "Minimized" : item.Maximized ? "Maximized" : "";
        var bounds = Geometry.Preview(item, screen, frames[Array.IndexOf(displays, screen)]);
        tile.Content = bounds.Width < 5 * FontSize ? $"{i + 1}" :
            state == "" || bounds.Width < 14 * FontSize ? name : $"{name}  ·  {state}";
        tile.ToolTip = $"{name}  ·  {item.Position}";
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
            ActiveName.Text = "";
            Details.Text = "Check a window to add it to the layout.";
            AutomationProperties.SetName(Board, Details.Text);
            return;
        }
        Current.Row.BringIntoView();
        ActiveName.Text = $"{index + 1}. {Current.Item.Name}";
        ShowPlacement();
    }

    void Change(Live item)
    {
        if (Current == null || Current.Item == item) return;
        Current.Item = item;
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
        var fallback = screen.Id != item.Screen.Id ? "Saved display disconnected. Preview on " : "";
        Details.Text = $"{fallback}{screen.Label}  ·  Left {box.X - screen.Work.X}  ·  Top {box.Y - screen.Work.Y}  ·  {box.W} × {box.H}";
        AutomationProperties.SetName(Board, $"{item.Name}, {Details.Text}");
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
