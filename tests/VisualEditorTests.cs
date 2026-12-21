using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Jam;
using Geometry = Jam.VisualEditorGeometry;

static partial class Program
{
    static async Task<VisualEditor> ReadyEditor(MainWindow ui, int rows)
    {
        await Until(() => ui.Footer.IsEnabled && ui.EditorHost.Content is VisualEditor editor &&
            editor.Board.IsVisible && All<CheckBox>(editor.WindowsList).Count() == rows);
        var ready = (VisualEditor)ui.EditorHost.Content;
        Check(ready.WorkspaceName.IsVisible && ready.FocusMode.IsVisible && ready.Board.Focusable == (ready.Result.Length > 0) &&
              !string.IsNullOrWhiteSpace(AutomationProperties.GetName(ready.WorkspaceName)) &&
              !string.IsNullOrWhiteSpace(AutomationProperties.GetName(ready.FocusMode)),
              "workspace details and accessible layout controls open together");
        return ready;
    }

    static async Task DraftTests(string folder)
    {
        var store = new Store(folder);
        store.Save([MonitorProfiles.Create("Studio", [A], false, [Left, MainScreen])]);
        var desktop = new Fake { Open = [A, D] };
        var questions = new List<string>();
        bool answer = false;
        var ui = new MainWindow(store, desktop, prompt => { questions.Add(prompt); return answer; })
            { ShowActivated = false };
        void Click(string action) => All<Button>(ui).Single(b => AutomationProperties.GetName(b) == action)
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        ui.Show();
        try
        {
            await Until(() => ui.Heading.Text == ui.Title);
            Click("Edit Studio");
            var editor = await ReadyEditor(ui, 2);
            editor.State.SelectedIndex = 1;
            Click("Cancel");
            Check(questions.Single().Contains("Discard") && editor.Result.Single().Maximized &&
                  ui.EditorHost.Content == editor, "declining discard preserves a visual-only change");
            editor.WorkspaceName.Text = "Draft";
            editor.FocusMode.IsChecked = true;
            All<CheckBox>(editor.WindowsList).Last().IsChecked = true;
            answer = true;
            Click("Cancel");
            var saved = store.Load().Single();
            Check(questions.Count == 2 && ui.Heading.Text == ui.Title && saved.Name == "Studio" &&
                  !saved.FocusMode && saved.Windows.Single() == A && desktop.Moves == 0 && desktop.Launches == 0,
                  "confirmed Cancel discards all edits together without touching apps");
            ui.UpdateLayout();
            Click("Edit Studio");
            editor = await ReadyEditor(ui, 2);
            answer = false;
            Click("Delete");
            Check(questions.Last().Contains("Delete") && store.Load().Length == 1 && ui.EditorHost.Content == editor,
                  "declining Delete keeps the saved layout and editor");
            answer = true;
            Click("Delete");
            Check(store.Load().Length == 0 && ui.Heading.Text == ui.Title, "confirmed Delete returns to the list");
        }
        finally { answer = true; ui.Close(); }
    }

    static async Task VisualEditorTests(MainWindow owner)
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
        var editor = new VisualEditor(screens);
        var host = new Window { Owner = owner, Content = editor, ShowActivated = false, Width = 960, Height = 620 };
        CheckBox[] Rows() => All<CheckBox>(editor.WindowsList).ToArray();
        int Tiles() => editor.Board.Children.OfType<ContentControl>().Count();
        try
        {
            editor.SetWindows(source, [D, C, A, E], false);
            host.Show();
            await editor.Dispatcher.InvokeAsync(editor.UpdateLayout);
            Check(editor.Result.SequenceEqual(source) && editor.Board.ActualHeight > 0 &&
                  Tiles() == source.Length,
                "visual editor shows every selected member without changing the input");
            var tile = editor.Board.Children.OfType<ContentControl>().First();
            Check(tile.InputHitTest(new Point(tile.ActualWidth - 12, tile.ActualHeight - 12))
                  is Border { Name: "Grip" }, "selected miniature has a reachable corner resize grip");
            Check(Rows().Select(row => row.IsChecked).SequenceEqual([true, true, true, false, false]) &&
                  AutomationProperties.GetName(Rows()[1]).Contains("Saved position only"),
                  "saved windows stay checked even if closed, with additional open windows available");
            All<Button>(editor.WindowsList).ElementAt(1).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(editor.State.SelectedIndex == 2 && editor.Monitor.SelectedIndex == 1,
                  "selecting a sidebar name activates its canvas controls");
            editor.Monitor.SelectedIndex = 0;
            Check(editor.Result[1] == minimized with { Screen = MainScreen, Bounds = new(960, 0, 960, 1080) },
                "monitor selector retains minimized state");
            editor.State.SelectedIndex = 3;
            Check(editor.Result[1].Minimized && editor.Result[1].Maximized &&
                  editor.Result[0] == A && editor.Result[2] == C, "edit a single overlapping member by name");
            editor.Reset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(editor.Result.SequenceEqual(source) && !editor.Reset.IsEnabled, "reset returns to the saved window");
            editor.SelectWindow(2);
            Check(Equals(editor.WindowsList.Children.OfType<Border>().Single(r => r.Tag != null),
                    editor.WindowsList.Children[2]) && editor.State.SelectedIndex == 1 &&
                  Panel.GetZIndex(editor.Board.Children.OfType<ContentControl>().Last()) == 1,
                  "canvas selection highlights the corresponding row and raises its tile");
            editor.State.SelectedIndex = 0;
            host.Width = 550;
            host.Height = 410;
            host.UpdateLayout();
            Check(!editor.Result[2].Maximized && editor.Board.ActualWidth > 0 && editor.Board.ActualHeight > 0,
                  "a narrow editor keeps the canvas available");
            var draft = editor.Result[2];
            Rows()[2].IsChecked = false;
            Check(Tiles() == 2 && editor.Result.SequenceEqual([A, minimized]),
                  "unchecking the active window removes just its tile");
            Rows()[2].IsChecked = true;
            Check(Tiles() == 3 && editor.Result.SequenceEqual([A, minimized, draft]),
                  "rechecking a window restores its draft");
            for (int i = 0; i < 3; i++) Rows()[i].IsChecked = false;
            Check(Tiles() == 0 && editor.Result.Length == 0 && !editor.State.IsEnabled && !editor.Monitor.IsEnabled,
                  "empty selection disables placement controls");
            Rows()[3].IsChecked = true;
            Check(Tiles() == 1 && editor.Result.SequenceEqual([D]) && editor.State.IsEnabled &&
                  editor.Monitor.SelectedIndex == 0, "checking an open window activates it on the empty board");
            var many = Enumerable.Range(1, 70).Select(i =>
                Sample($"Example {i}", i, MainScreen, MainScreen.Work)).ToArray();
            editor.SetWindows([], many, false);
            await Until(() => editor.WindowScroll.ScrollableHeight > 0);
            Rows()[^1].IsChecked = true;
            await Until(() => editor.WindowScroll.VerticalOffset > 0);
            Check(editor.Result.Single() == many.Last() && Tiles() == 1 && editor.Board.IsVisible,
                  "a long sidebar scrolls to the active row independently of the canvas");
            editor.SetWindows([], [], false);
            Check(Rows().Length == 0 && Tiles() == 0 && editor.Result.Length == 0,
                  "an empty scan leaves no stale windows");
        }
        finally { host.Close(); }
        Check(source.SequenceEqual([A, minimized, C]), "closing visual editor leaves the input unchanged");
    }
}
