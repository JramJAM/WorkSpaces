using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Geometry = Jam.VisualEditorGeometry;

namespace Jam;

internal partial class VisualEditor : Window
{
    readonly Display[] displays;
    readonly Live[] original;
    readonly ContentControl[] tiles;
    Rect[] frames = [];
    bool updating;
    sealed record Gesture(Point Start, Live Item, bool Resize);
    Gesture? gesture;

    internal Live[] Result { get; }
    int Index => Member.SelectedIndex;

    internal VisualEditor(MainWindow owner, Live[] selected, Display[] displays)
    {
        InitializeComponent();
        Owner = owner;
        SourceInitialized += (_, _) => owner.StyleEditor(this);
        Resources.MergedDictionaries.Add(owner.Resources);
        SetBinding(FontSizeProperty, new Binding(nameof(FontSize)) { Source = owner });
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        MinWidth = Math.Min(Width, 550);
        MinHeight = Math.Min(Height, 380);

        this.displays = displays;
        original = selected;
        Result = [.. selected];
        tiles = selected.Select((_, i) => MakeTile(i)).ToArray();
        Member.ItemsSource = selected.Select((item, i) => $"{i + 1}. {item.Name}").ToArray();
        Monitor.ItemsSource = displays.Select(d => d.Label).ToArray();
        Member.SelectionChanged += (_, _) => SelectWindow();
        Member.SelectedIndex = 0;
        Monitor.SelectionChanged += (_, _) =>
        {
            if (!updating && Monitor.SelectedIndex >= 0)
                Change(Geometry.Transfer(Result[Index], displays[Monitor.SelectedIndex]));
        };
        State.SelectionChanged += (_, _) =>
        {
            if (!updating && State.SelectedIndex >= 0)
                Change(Result[Index] with { Maximized = State.SelectedIndex is 1 or 3,
                    Minimized = State.SelectedIndex >= 2, NormalPlacement = null });
        };
        Reset.Click += (_, _) => Change(original[Index]);
        Done.Click += (_, _) => DialogResult = true;
        Board.SizeChanged += (_, _) => DrawMonitors();
        Board.MouseLeftButtonDown += (_, _) => Board.Focus();
        Board.MouseMove += (_, e) =>
        {
            if (gesture is { } drag && e.LeftButton == MouseButtonState.Pressed)
                Change(Geometry.Drag(drag.Item, displays, frames, drag.Start, e.GetPosition(Board), drag.Resize));
        };
        Board.MouseLeftButtonUp += (_, _) => Board.ReleaseMouseCapture();
        Board.LostMouseCapture += (_, _) => gesture = null;
        Board.PreviewKeyDown += Navigate;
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
            Member.SelectedIndex = index;
            Board.Focus();
            if (Board.CaptureMouse())
                gesture = new(e.GetPosition(Board), Result[index], resize);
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
        for (int i = 0; i < tiles.Length; i++)
        {
            Board.Children.Add(tiles[i]);
            DrawTile(i);
        }
    }

    void DrawTile(int i)
    {
        var item = Result[i];
        var screen = Geometry.Screen(item, displays);
        var tile = tiles[i];
        var name = $"{i + 1}. {item.Name}";
        var state = item.Minimized ? "Minimized" : item.Maximized ? "Maximized" : "";
        tile.Content = state == "" ? name : $"{name}  ·  {state}";
        tile.ToolTip = $"{name}  ·  {item.Position}";
        AutomationProperties.SetName(tile, tile.ToolTip.ToString());
        if (frames.Length > 0)
            Locate(tile, Geometry.Preview(item, screen, frames[Array.IndexOf(displays, screen)]));
    }

    void SelectWindow()
    {
        Board.ReleaseMouseCapture();
        for (int i = 0; i < tiles.Length; i++)
        {
            tiles[i].Tag = i == Index ? "Selected" : null;
            Panel.SetZIndex(tiles[i], i == Index ? 1 : 0);
        }
        Change(Result[Index]);
    }

    void Change(Live item)
    {
        Result[Index] = item;
        var screen = Geometry.Screen(item, displays);
        var box = Geometry.Visible(item, screen);
        updating = true;
        Monitor.SelectedIndex = Array.IndexOf(displays, screen);
        State.SelectedIndex = (item.Minimized ? 2 : 0) + (item.Maximized ? 1 : 0);
        updating = false;
        Reset.IsEnabled = item != original[Index];
        var fallback = screen.Id != item.Screen.Id ? "Saved display disconnected. Preview on " : "";
        Details.Text = $"{fallback}{screen.Label}  ·  Left {box.X - screen.Work.X}  ·  Top {box.Y - screen.Work.Y}  ·  {box.W} × {box.H}";
        AutomationProperties.SetName(Board, $"{item.Name}, {Details.Text}");
        DrawTile(Index);
    }

    void Navigate(object sender, KeyEventArgs e)
    {
        if (gesture is { } drag && e.Key == Key.Escape)
        {
            Board.ReleaseMouseCapture();
            Change(drag.Item);
            e.Handled = true;
            return;
        }
        if (gesture != null || Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) return;
        int step = Keyboard.Modifiers.HasFlag(ModifierKeys.Control) ? 1 : 10;
        int dx = e.Key switch { Key.Left => -step, Key.Right => step, _ => 0 };
        int dy = e.Key switch { Key.Up => -step, Key.Down => step, _ => 0 };
        if (dx == 0 && dy == 0) return;
        var item = Result[Index];
        Change(Geometry.Adjust(item, Geometry.Screen(item, displays), dx, dy,
            Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)));
        e.Handled = true;
    }
}
