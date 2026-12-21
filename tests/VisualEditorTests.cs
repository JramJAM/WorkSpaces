using System.Windows;
using System.Windows.Controls;
using Jam;
using Geometry = Jam.VisualEditorGeometry;

static partial class Program
{
    static async Task VisualEditorTests(MainWindow owner, Func<string, Window, Task>? capture = null)
    {
        Display[] screens = [MainScreen, Left];
        var frames = Geometry.Frames(screens, new(900, 400));
        var preview = Geometry.Preview(A, Left, frames[1]);
        Check(frames[1].Right < frames[0].Left && preview.Left == frames[1].Left &&
              preview.Width == frames[1].Width / 2, "previews respect negative monitor coordinates");
        Point start = new(preview.Left + preview.Width / 2, preview.Top + preview.Height / 2);
        Live Drag(Point point, bool resize = false) => Geometry.Drag(A, screens, frames, start, point, resize);
        var moved = Drag(new(start.X + preview.Width / 2, start.Y));
        Check(moved == A with { Bounds = new(-1200, 0, 800, 960) }, "drag maps preview distances into pixels");
        var resized = Drag(new(start.X, start.Y - preview.Height / 2), true);
        Check(resized == A with { Bounds = new(-1600, 0, 800, 480) }, "corner resize anchors the top left");
        var target = frames[0];
        var across = Drag(new(target.X + target.Width / 2, target.Y + target.Height / 2));
        Check(across == A with { Screen = MainScreen, Bounds = new(480, 0, 960, 1080) },
            "drag between displays keeps the grab point and rescales the window");
        Check(Drag(new(1800, 800)).Bounds == B.Bounds &&
              Drag(new(-800, -800), true).Bounds == new Box(-1600, 0, 48, 32) &&
              Drag(new(1800, 800), true).Bounds == Left.Work, "drag and resize stay inside the work area");
        Check(Geometry.Adjust(C, MainScreen, 1, 0, false) == C &&
              Geometry.Adjust(C, MainScreen, -120, -100, true) ==
              C with { Maximized = false, Bounds = new(0, 0, 1800, 980) }, "resize restores a maximized window");
        Check(Geometry.Screen(A, [MainScreen]) == MainScreen &&
              Geometry.Adjust(A, MainScreen, 0, 0, false) == A &&
              Geometry.Adjust(A, MainScreen, 1, 0, false) ==
              A with { Screen = MainScreen, Bounds = new(1, 0, 960, 1080) },
              "disconnected display fallback only changes when edited");

        var minimized = B with { Minimized = true };
        Live[] source = [A, minimized, C];
        var editor = new VisualEditor(owner, source, screens) { ShowActivated = false };
        try
        {
            editor.Show();
            await editor.Dispatcher.InvokeAsync(editor.UpdateLayout);
            Check(editor.Result.SequenceEqual(source) && editor.Board.ActualHeight > 0 &&
                  editor.Board.Children.OfType<ContentControl>().Count() == source.Length,
                "visual editor shows every selected member without changing the input");
            var tile = editor.Board.Children.OfType<ContentControl>().First();
            Check(tile.InputHitTest(new Point(tile.ActualWidth - 12, tile.ActualHeight - 12))
                  is Border { Name: "Grip" }, "selected miniature has a reachable corner resize grip");
            if (capture != null) await capture("visual-editor", editor);
            editor.Member.SelectedIndex = 1;
            editor.Monitor.SelectedIndex = 0;
            Check(editor.Result[1] == minimized with { Screen = MainScreen, Bounds = new(960, 0, 960, 1080) },
                "monitor selector retains minimized state");
            editor.State.SelectedIndex = 3;
            Check(editor.Result[1].Minimized && editor.Result[1].Maximized &&
                  editor.Result[0] == A && editor.Result[2] == C, "edit a single overlapping member by name");
            editor.Reset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(editor.Result.SequenceEqual(source) && !editor.Reset.IsEnabled, "reset returns to the saved window");
            editor.Member.SelectedIndex = 2;
            editor.State.SelectedIndex = 0;
            editor.Width = 550;
            editor.Height = 410;
            editor.UpdateLayout();
            Check(!editor.Result[2].Maximized && editor.Board.ActualWidth > 0 &&
                  editor.Done.TranslatePoint(new Point(editor.Done.ActualWidth, 0), editor).X <
                  editor.Cancel.TranslatePoint(new Point(), editor).X, "narrow layout keeps actions separate");
        }
        finally { editor.Close(); }
        Check(source.SequenceEqual([A, minimized, C]), "closing visual editor leaves the input unchanged");
    }
}
