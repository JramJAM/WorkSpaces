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
    sealed record Gesture(Point Start, Live Item, bool Resize);
    Gesture? gesture;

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
        Tools.SizeChanged += (_, _) =>
        {
            bool compact = Tools.ActualWidth < FontSize * 33;
            Grid.SetRow(Reset, compact ? 1 : 0);
            Grid.SetColumn(Reset, compact ? 0 : 2);
            Grid.SetColumnSpan(Reset, compact ? 2 : 1);
            Reset.Margin = compact ? new(0, 8, 0, 0) : new(12, 0, 0, 0);
        };
        Board.SizeChanged += (_, _) => DrawMonitors();
        Board.MouseLeftButtonDown += (_, _) => Board.Focus();
        Board.MouseMove += (_, e) =>
        {
            if (gesture is { } drag && e.LeftButton == MouseButtonState.Pressed)
                Change(Geometry.Drag(drag.Item, displays, frames, drag.Start, e.GetPosition(Board), drag.Resize));
        };
        Board.MouseLeftButtonUp += (_, _) => Board.ReleaseMouseCapture();
        Board.LostMouseCapture += (_, _) =>
        {
            if (gesture is { } drag && Current?.Item != drag.Item) layoutChanged = true;
            gesture = null;
        };
        Board.PreviewKeyDown += Navigate;
        SelectWindow(-1);
    }

    ContentControl MakeTile(int index)
    {
        var tile = new ContentControl
        {
            Template = (ControlTemplate)FindResource("WindowTile"),
            Focusable = false, IsTabStop = false
        };
        tile.MouseLeftButtonDown += (_, e) =>
        {
            bool resize = e.OriginalSource is Border { Name: "Grip" };
            SelectWindow(index);
            Board.Focus();
            if (Board.CaptureMouse())
                gesture = new(e.GetPosition(Board), choices[index].Item, resize);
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
        frames = Geometry.Frames(displays, Board.RenderSize);
        for (int i = 0; i < displays.Length; i++)
        {
            var display = displays[i];
            var frame = frames[i];
            var bezel = new Border { CornerRadius = new(7), BorderThickness = new(2) };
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
            Monitor.SelectedIndex = State.SelectedIndex = -1;
            ActiveName.Text = "";
            Details.Text = "Check a window to add it to the layout.";
            AutomationProperties.SetName(Board, Details.Text);
            return;
        }
        Current.Row.BringIntoView();
        ActiveName.Text = $"{index + 1}. {Current.Item.Name}";
        ShowPlacement(Current.Item);
    }

    void Change(Live item)
    {
        if (Current == null || Current.Item == item) return;
        Current.Item = item;
        Current.Describe();
        ShowPlacement(item);
        DrawTile(index);
        if (gesture == null) layoutChanged = true;
    }

    void ShowPlacement(Live item)
    {
        var screen = Geometry.Screen(item, displays);
        var box = Geometry.Visible(item, screen);
        updating = true;
        Monitor.SelectedIndex = Array.IndexOf(displays, screen);
        State.SelectedIndex = (item.Minimized ? 2 : 0) + (item.Maximized ? 1 : 0);
        updating = false;
        Reset.IsEnabled = item != Current?.Original;
        var fallback = screen.Id != item.Screen.Id ? "Saved display disconnected. Preview on " : "";
        Details.Text = $"{fallback}{screen.Label}  ·  Left {box.X - screen.Work.X}  ·  Top {box.Y - screen.Work.Y}  ·  {box.W} × {box.H}";
        AutomationProperties.SetName(Board, $"{item.Name}, {Details.Text}");
    }

    internal bool CancelGesture()
    {
        if (gesture is not { } drag) return false;
        Change(drag.Item);
        gesture = null;
        Board.ReleaseMouseCapture();
        return true;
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
