// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Jam;
using Geometry = Jam.VisualEditorGeometry;

static partial class Program
{
    static async Task GalleryTests(string folder, Func<string, Window?, Task> capture)
    {
        var store = new Store(folder);
        var samples = GallerySamples();
        store.Save(samples);
        store.Appearance.Select(store.Appearance.Themes.Single(t => t.Name == "Sky" && t.Dark).Id);
        var fake = new Fake { Open = [] };
        var ui = new MainWindow(store, fake, _ => true) { ShowActivated = false };
        void Invoke(string title) => All<Button>(ui).Single(b => AutomationProperties.GetName(b) == title)
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        ui.Show();
        try
        {
            await Until(() => ui.Rows.Children.Count == 4);
            await capture("workbench", ui);
            var preview = All<Preview>(ui.Inspector).Single();
            Check(preview.Background == ui.FindResource("SolidBackgroundFillColorBaseBrush") &&
                preview.Foreground == ui.FindResource("TextFillColorPrimaryBrush"),
                "the preview follows the active theme");
            Check(ui.Navigation.IsVisible && ui.Rows.List && ui.Inspector.IsVisible &&
                ui.Collection.ActualWidth < ui.Inspector.ActualWidth &&
                All<Preview>(ui.Inspector).Single().ActualHeight > 250 &&
                All<Button>(ui.Inspector).Any(b => AutomationProperties.GetName(b) == "Apply Research"),
                "Workbench opens with a compact navigator, an expanded preview and selected workspace actions");
            Invoke("Gallery");
            await capture("gallery", ui);
            double brandHeight = ui.BrandBar.ActualHeight;
            Check(ui.Rows.Columns == 3 && All<Preview>(ui.Rows).Select(p => p.Windows.Length).SequenceEqual([3, 3, 4, 3]) &&
                ui.Rows.Children[3].TranslatePoint(new Point(), ui).Y > ui.Rows.Children[0].TranslatePoint(new Point(), ui).Y,
                "four Gallery cards show the saved layouts even when every application is closed");
            Invoke("Open Design studio in Visual Editor");
            var editor = await ReadyEditor(ui, 3, "Design studio");
            Check(editor.Result.SequenceEqual(samples[1].Windows) && !editor.HasChanges, "preview opens its own saved layout");
            Invoke("Cancel");
            ui.UpdateLayout();
            fake.Open = [D, C, E];
            Invoke("Edit Research");
            editor = await ReadyEditor(ui, 3, "Research");
            editor.QuickLayout.SelectedIndex = 2;
            await capture("gallery-editor", ui);
            Invoke("Pop Out");
            var canvas = Window.GetWindow(editor.Board);
            await capture("workbench-canvas", canvas);
            await capture("workbench-options", ui);
            Check(UsesPalette(editor.Board, ui, dark: true) && !editor.HasChanges,
                "detaching preserves the selected theme and the clean draft");
            canvas.Close();
            CheckEditorHeading(ui, "Visual Editor");
            Check(!ui.BrandBar.IsVisible && ui.Commands.IsVisible && ui.AppearanceTools.IsVisible,
                "editing replaces the browsing toolbar and keeps the global menus");
            Check(editor.Result.SequenceEqual(MonitorProfiles.Select(samples[0], fake.Monitors).Windows) &&
                fake.Launches == 0 && fake.Moves == 0 && !editor.HasChanges, "Edit uses the matching alternate profile without applying it");
            Invoke("Cancel");
            ui.UpdateLayout();
            Console.WriteLine($"SIZE gallery brand before {brandHeight:R}, after {ui.BrandBar.ActualHeight:R}");
            Check(ui.BrandBar.IsVisible && ui.AppearanceTools.IsAncestorOf(ui.OpenThemes) &&
                ui.AppearanceTools.IsAncestorOf(ui.SwitchAppearance) && Math.Abs(ui.BrandBar.ActualHeight - brandHeight) < 1,
                "leaving the editor restores the original Gallery header and both appearance buttons");
            Invoke("List");
            ui.UpdateLayout();
            Check(ui.Inspector.IsVisible && ui.Divider.IsVisible && ui.Rows.Columns == 1 &&
                All<Preview>(ui.Inspector).Single().Windows.Length == 3, "List opens with the selected placement details");
            await capture("list-details", ui);
            ui.Search.Text = "team CHAT";
            ui.UpdateLayout();
            Check(ui.Rows.Children.Count == 1 && All<Preview>(ui.Inspector).Single().Windows.Length == 4,
                "search finds an application and selects its workspace");
            ui.Search.Clear();
            ui.BrowseKey(Key.Home, ModifierKeys.None);
            ui.BrowseKey(Key.Down, ModifierKeys.None);
            ui.UpdateLayout();
            Check(All<TextBlock>(ui.Inspector).Any(b => b.Text == "Design studio"), "arrow keys update details");
            ui.BrowseKey(Key.F4, ModifierKeys.None);
            ui.UpdateLayout();
            Check(!ui.Inspector.IsVisible && ui.Rows.List, "F4 keeps the list visible when closing details");
            ui.BrowseKey(Key.F4, ModifierKeys.None);
            ui.BrowseKey(Key.Home, ModifierKeys.None);
            ui.UpdateLayout();
            Invoke("Side by side");
            editor = await ReadyEditor(ui, 3, "Research");
            Check(editor.QuickLayout.SelectedIndex == 0 && editor.HasChanges && fake.Moves == 0 &&
                fake.Launches == 0 && store.Load()[0].Windows.SequenceEqual(samples[0].Windows),
                "a preset changes the editor draft only");
            Invoke("Cancel");
            ui.UpdateLayout();
            Invoke("Gallery");
            ui.FontSize = 22;
            await capture("gallery-scaled", ui);
            Check(ui.Rows.Columns is 1 or 2 &&
                All<TextBlock>(ui.Rows).Single(b => b.Text == "Research").FontSize > ui.FontSize,
                "large text scales captions and keeps Gallery actions in a scrolling layout");
            ui.Width = ui.MinWidth;
            ui.Height = ui.MinHeight;
            await capture("gallery-scaled-narrow", ui);
            Check(ui.Scroll.ViewportHeight >= 100 && ui.Rows.Columns == 1 && ui.Scroll.ScrollableHeight > 0,
                "minimum-size Gallery remains scrollable with large text");
        }
        finally { ui.Close(); }
        var own = new AppId(Environment.ProcessPath!, "");
        var request = AppIcons.LoadAsync(own);
        Check(await request is { IsFrozen: true } && AppIcons.LoadAsync(own) == request &&
            await AppIcons.LoadAsync(new("", "package")) == null &&
            await AppIcons.LoadAsync(new("relative.exe", "")) == null &&
            await AppIcons.LoadAsync(A.App) == null, "local disposable executable icon is cached with fallback for missing or unsupported apps");
    }

    static void CheckEditorHeading(MainWindow ui, string title)
    {
        ui.UpdateLayout();
        Button Find(string action) => All<Button>(ui.HeadingTools).Single(b => AutomationProperties.GetName(b) == action);
        Button[] tools = [Find("Refresh"), Find("Cancel"), Find("Save")];
        Rect Bounds(FrameworkElement e) => new(e.TranslatePoint(new Point(), ui), e.RenderSize);
        var buttons = tools.Select(Bounds).ToArray();
        var controls = Bounds(ui.EditorHeadingContent);
        var editor = (VisualEditor)ui.EditorHost.Content;
        Check(ui.Heading.Text == title && !ui.BrandBar.IsVisible && ui.Title == "JAM WorkSpaces" &&
            ui.SwitchAppearance.IsVisible && ui.OpenThemes.IsVisible && ui.EditorBack.IsVisible && ui.EditorHeadingContent.IsAncestorOf(editor.WorkspaceControls) &&
            tools.All(b => b.IsVisible && b.Focusable && b.IsTabStop) &&
            buttons.All(r => r.Left >= 0 && r.Right <= ui.ClientArea.ActualWidth &&
                (controls.Right <= r.Left || controls.Bottom <= r.Top)) &&
            buttons.Zip(buttons.Skip(1)).All(pair => pair.First.Right <= pair.Second.Left) &&
            (ui.ActualWidth < 75 * ui.FontSize || buttons[0].Top < controls.Bottom),
            $"{title} keeps the workspace switcher and ordered editor commands accessible across header sizes");
    }

    static void CheckHomeTargets(MainWindow ui)
    {
        ui.UpdateLayout();
        Button Find(string title) => All<Button>(ui).Single(b => AutomationProperties.GetName(b) == title);
        var create = Find("+  New workspace");
        var open = Find("Open Visual Editor");
        var apply = Find("Apply Art studio");
        var update = Find("Quick Update Art studio");
        var edit = Find("Edit Art studio");
        var preview = Find("Edit layout preview");
        Rect Bounds(Button button) => new(button.TranslatePoint(new Point(), ui), button.RenderSize);
        var top = Bounds(create);
        var above = Bounds(open);
        Check(top.Right <= above.Left && top.Bottom <= ui.Scroll.TranslatePoint(new Point(), ui).Y &&
              !above.IntersectsWith(Bounds(ui.OpenThemes)), "editor shortcut and New workspace are above the navigator");
        Check(ui.Rows.Columns == 1 && Bounds(preview).Height >= 195 &&
              (ui.Width == ui.MinWidth ? ui.Divider.ResizeDirection == GridResizeDirection.Rows :
               ui.Divider.ResizeDirection == GridResizeDirection.Columns && Hit(preview, 50, 40)),
              "Workbench adapts from side-by-side to stacked views");
        apply.BringIntoView();
        ui.UpdateLayout();
        var hit = Bounds(apply);
        Check(hit.Width >= 69 && hit.Height >= 29 && !hit.IntersectsWith(Bounds(edit)) &&
              !Bounds(edit).IntersectsWith(Bounds(update)) && hit.Right < ui.ActualWidth &&
              ui.MinWidth == 560 && ui.MinHeight == 420, "gallery actions fit without overlapping");
        bool Hit(Button button, double x, double y)
        {
            var target = ui.InputHitTest(button.TranslatePoint(new Point(x, y), ui));
            bool accepted = target == button || target is DependencyObject child && button.IsAncestorOf(child);
            if (!accepted) Console.WriteLine($"Miss {AutomationProperties.GetName(button)} {x},{y} {Bounds(button)} {target}");
            return accepted;
        }
        Check(Hit(apply, 5, 5) && Hit(apply, hit.Width - 5, hit.Height - 5) &&
              Hit(apply, hit.Width / 2, hit.Height / 2) && Hit(update, 8, 8) && Hit(edit, 8, 8) && Hit(open, 8, 8),
              "Apply edges and center, Quick Update and editor button accept hits");
        Console.WriteLine($"SIZE window {ui.ActualWidth} x {ui.ActualHeight}, row {((Border)ui.Rows.Children[0]).ActualHeight} " +
            $"at {ui.Rows.TranslatePoint(new Point(), ui).Y}, Apply {hit.Width} x {hit.Height}, Quick Update {update.ActualWidth} x {update.ActualHeight}");
    }

    static async Task<VisualEditor> ReadyEditor(MainWindow ui, int rows, string? expected = null)
    {
        await Until(() => ui.Footer.IsEnabled && ui.EditorHost.Content is VisualEditor editor &&
            editor.Board.IsVisible && All<CheckBox>(editor.WindowsList).Count() == rows &&
            (expected == null || editor.WorkspacePicker.SelectedItem is Layout selected && selected.Name == expected));
        var ready = (VisualEditor)ui.EditorHost.Content;
        bool creating = ui.Heading.Text == "New workspace";
        Check(ready.WorkspaceName.IsVisible == creating && ready.WorkspacePicker.IsVisible == !creating &&
              ready.Rename.IsVisible == !creating &&
              (creating || !string.IsNullOrWhiteSpace(AutomationProperties.GetName(ready.WorkspacePicker))),
              "only a new workspace starts with a name field in place of the workspace selector");
        Check(ready.FocusMode.IsVisible && ready.Board.Focusable == (ready.Result.Length > 0) &&
              !string.IsNullOrWhiteSpace(AutomationProperties.GetName(ready.WorkspaceName)) &&
              !string.IsNullOrWhiteSpace(AutomationProperties.GetName(ready.FocusMode)),
              "workspace details and accessible layout controls open together");
        return ready;
    }

    static async Task WorkspaceSwitchTests(string folder)
    {
        var store = new Store(folder);
        var desktop = new Fake { Open = [A, D] };
        store.Save([MonitorProfiles.Create("Studio", [A], false, desktop.Monitors),
                    MonitorProfiles.Create("Planning", [D], true, desktop.Monitors)]);
        var questions = new List<string>();
        bool discard = false;
        var ui = new MainWindow(store, desktop, prompt => { questions.Add(prompt); return discard; })
            { ShowActivated = false };
        void Click(string action) => All<Button>(ui).Single(b => AutomationProperties.GetName(b) == action)
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        ui.Show();
        try
        {
            await Until(() => ui.Heading.Text == "Workspaces");
            Click("Open Visual Editor");
            var first = await ReadyEditor(ui, 2, "Studio");
            Check(first.Result.SequenceEqual([A]) && first.WorkspacePicker.Items.Count == 2,
                  "a fresh session opens the first saved layout and lists both workspaces");
            first.MoveSidebar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            first.UpdateLayout();
            Check(first.Inspector.TranslatePoint(new Point(), first).X >
                  first.Board.TranslatePoint(new Point(first.Board.ActualWidth, 0), first).X && !first.HasChanges &&
                  AutomationProperties.GetName(first.MoveSidebar) == "Move Windows panel to the left",
                  "moving Windows to the right updates the accessible action without marking the draft changed");
            Click("Pop Out");
            var firstCanvas = Window.GetWindow(first.Board);
            Check(firstCanvas.Owner == ui && firstCanvas.IsVisible && !first.HasChanges,
                  "detaching the canvas does not mark the draft changed");
            first.WorkspacePicker.IsDropDownOpen = true;
            await Until(() => first.WorkspacePicker.ItemContainerGenerator.ContainerFromIndex(1)
                is ComboBoxItem { IsVisible: true });
            first.WorkspacePicker.SelectedIndex = 1;
            var next = await ReadyEditor(ui, 2, "Planning");
            Check(Grid.GetColumn(next.Inspector) == 2 && !firstCanvas.IsVisible && Window.GetWindow(next.Board) == ui,
                  "the next workspace retains the panel side and closes the previous draft's canvas");
            next.MoveSidebar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!first.WorkspacePicker.IsDropDownOpen && next != first && next.FocusMode.IsChecked == true && next.Result.SequenceEqual([D]) &&
                  questions.Count == 0, "switching a clean draft replaces its settings and canvas without prompting");
            Click("Cancel");
            ui.UpdateLayout();
            Click("Open Visual Editor");
            next = await ReadyEditor(ui, 2, "Planning");
            desktop.Monitors = [];
            next.WorkspacePicker.SelectedIndex = 0;
            Check(ui.Notice.IsVisible && next.WorkspacePicker.SelectedIndex == 1 && ui.EditorHost.Content == next,
                  "a failed display check restores the current selection");
            desktop.Monitors = [MainScreen, Left];
            Click("Rename workspace");
            Check(next.WorkspaceName.IsVisible && !next.WorkspacePicker.IsVisible &&
                  next.WorkspaceName.Text == "Planning", "rename opens the current workspace name for editing");
            next.WorkspaceName.Text = "   ";
            Click("Save");
            Check(ui.Notice.IsVisible && next.WorkspaceName.IsVisible, "Save rejects an empty rename");
            next.WorkspaceName.Text = "  STUDIO  ";
            Click("Save");
            Check(ui.Notice.IsVisible && next.WorkspaceName.IsVisible && store.Load().Last().Name == "Planning",
                  "Save rejects a duplicate name even with different spacing and case");
            next.WorkspaceName.Text = "Agenda";
            Click("Done renaming");
            Click("Rename workspace");
            next.WorkspaceName.Text = "Temporary";
            next.RenameCancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Click("Rename workspace");
            Check(next.WorkspaceName.Text == "Agenda" && store.Load().Last().Name == "Planning",
                  "canceling a second rename restores the prior draft without saving");
            Click("Done renaming");
            Click("Pop Out");
            var planningCanvas = Window.GetWindow(next.Board);
            next.WorkspacePicker.SelectedIndex = 0;
            Check(planningCanvas.IsVisible && questions.Single().Contains("Discard") && ui.EditorHost.Content == next &&
                  next.WorkspacePicker.SelectedIndex == 1 && next.Result.SequenceEqual([D]),
                  "declining to discard a pending rename restores the selection and keeps the draft");
            Click("Rename workspace");
            Check(next.WorkspaceName.Text == "Agenda", "a declined switch keeps the staged name");
            Click("Done renaming");
            next.State.SelectedIndex = 1;
            discard = true;
            next.WorkspacePicker.SelectedIndex = 0;
            var restored = await ReadyEditor(ui, 2, "Studio");
            Check(!planningCanvas.IsVisible && questions.Count == 2 && restored.Result.SequenceEqual([A]) && restored.FocusMode.IsChecked == false &&
                  store.Load().Last() is { Name: "Planning", Windows: [var saved] } && saved == D &&
                  desktop.Moves == 0 && desktop.Launches == 0 && desktop.Focused.Count == 0,
                  "confirmed switching discards edits without saving or applying either workspace");
            restored.WorkspacePicker.SelectedIndex = 1;
            next = await ReadyEditor(ui, 2, "Planning");
            next.FocusMode.IsChecked = false;
            Click("Rename workspace");
            next.WorkspaceName.Text = "Agenda";
            Click("Pop Out");
            var saveCanvas = Window.GetWindow(next.Board);
            Click("Save");
            var layouts = store.Load();
            Check(!saveCanvas.IsVisible && layouts.First() is { Name: "Studio", Windows: [var studio] } && studio == A &&
                  layouts.Last() is { Name: "Agenda", FocusMode: false, Windows: [var agenda] } && agenda == D,
                  "Save after switching changes only the selected workspace");
        }
        finally { discard = true; ui.Close(); }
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
            await Until(() => ui.Heading.Text == "Workspaces");
            Click("Open Visual Editor");
            var editor = await ReadyEditor(ui, 2, "Studio");
            Click("Pop Out");
            var canvas = Window.GetWindow(editor.Board);
            editor.State.SelectedIndex = 1;
            Click("Cancel");
            Check(canvas.IsVisible && questions.Single().Contains("Discard") && editor.Result.Single().Maximized &&
                  ui.EditorHost.Content == editor, "declining discard preserves a visual-only change");
            Click("Rename workspace");
            editor.WorkspaceName.Text = "Draft";
            Click("Done renaming");
            editor.FocusMode.IsChecked = true;
            All<CheckBox>(editor.WindowsList).Last().IsChecked = true;
            answer = true;
            Click("Cancel");
            var saved = store.Load().Single();
            Check(!canvas.IsVisible && questions.Count == 2 && ui.Heading.Text == "Workspaces" && saved.Name == "Studio" &&
                  !saved.FocusMode && saved.Windows.Single() == A && desktop.Moves == 0 && desktop.Launches == 0,
                  "confirmed Cancel discards all edits together without touching apps");
            ui.UpdateLayout();
            Click("Open Visual Editor");
            editor = await ReadyEditor(ui, 2, "Studio");
            answer = false;
            Click("Delete");
            Check(questions.Last().Contains("Delete") && store.Load().Length == 1 && ui.EditorHost.Content == editor,
                  "declining Delete keeps the saved layout and editor");
            answer = true;
            Click("Delete");
            Check(store.Load().Length == 0 && ui.Heading.Text == "Workspaces", "confirmed Delete returns to the list");
        }
        finally { answer = true; ui.Close(); }
    }

    static async Task CanvasWindowTests(VisualEditor editor, Window host, Live[] source)
    {
        void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        void Press(Key key)
        {
            var args = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(editor.Board), 0, key)
                { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            editor.Board.RaiseEvent(args);
            Check(args.Handled, $"detached canvas handles {key}");
        }

        Check(editor.PopOut.IsVisible && editor.PopOut.IsTabStop && editor.PopLabel.Text == "Pop Out" &&
              AutomationProperties.GetName(editor.PopOut) == "Pop Out", "the canvas offers a labeled Pop Out button");
        var tile = editor.Board.Children.OfType<ContentControl>().First();
        Click(editor.PopOut);
        var canvas = Window.GetWindow(editor.Board);
        await Until(() => canvas.IsVisible && editor.Board.ActualWidth > 0);
        Check(canvas.Owner == host && canvas.ResizeMode == ResizeMode.CanResize && editor.DetachedNotice.IsVisible &&
              editor.Monitor.IsEnabled && Window.GetWindow(editor.Monitor) == host && !editor.HasChanges &&
              editor.Board.Children.Contains(tile) && editor.Result.SequenceEqual(source),
              "Pop Out moves the same live board to a resizable window while the host remains editable");
        canvas.Width = 680;
        canvas.Height = 450;
        canvas.UpdateLayout();
        Check(editor.Board.ActualWidth <= 680 && editor.Board.ActualHeight <= 450 &&
              editor.Result.SequenceEqual(source), "resizing the separate canvas preserves the draft");
        editor.LayoutArea.IsEnabled = false;
        Check(!editor.Board.IsEnabled, "a refresh also locks editing in the detached canvas");
        editor.LayoutArea.IsEnabled = true;
        editor.State.SelectedIndex = 1;
        canvas.UpdateLayout();
        Check(editor.Result[0].Maximized && editor.Board.Children.Contains(tile) &&
              tile.Width > editor.Board.ActualWidth * .4, "window state in the host updates the detached preview");
        Click(editor.Reset);
        Press(Key.Right);
        var changed = editor.Result[0];
        Check(changed.Bounds.X == source[0].Bounds.X + 10 && editor.Details.Text.Contains("X 10") &&
              editor.Reset.IsEnabled, "arrow edits in the separate canvas update the main properties");
        editor.BeginDrag(new(50, 50), false);
        editor.DragToPoint(new(80, 50), true);
        Press(Key.Escape);
        Check(editor.Result[0] == changed && canvas.IsVisible, "Escape during a drag rolls back only that gesture");
        canvas.Close();
        host.UpdateLayout();
        Check(Window.GetWindow(editor.Board) == host && editor.Result[0] == changed &&
              !editor.DetachedNotice.IsVisible && editor.PopLabel.Text == "Pop Out",
              "closing the separate window returns the edited board to the host");
        Click(editor.PopOut);
        Click(editor.DockButton);
        Check(Window.GetWindow(editor.Board) == host && editor.Result[0] == changed, "Dock in the host retains the draft");
        Click(editor.PopOut);
        Click(editor.PopOut);
        Check(Window.GetWindow(editor.Board) == host && editor.Result[0] == changed, "Dock on the canvas retains the draft");
        Click(editor.PopOut);
        Press(Key.Escape);
        Check(Window.GetWindow(editor.Board) == host && editor.Result[0] == changed, "Escape without a drag docks the canvas");
        Click(editor.Reset);
        Check(editor.Result.SequenceEqual(source), "the redocked canvas can still reset the edited window");
    }

    static async Task VisualEditorTests(MainWindow owner)
    {
        Display[] screens = [MainScreen, Left];
        var frames = Geometry.Frames(screens, new(900, 400));
        var preview = Geometry.Preview(A, Left, frames[1]);
        Check(Math.Abs(frames[1].Right - frames[0].Left) < .001 && preview.Left == frames[1].Left &&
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
            Check(editor.Inspector.TranslatePoint(new Point(editor.Inspector.ActualWidth, 0), editor).X <
                  editor.Board.TranslatePoint(new Point(), editor).X &&
                  editor.FocusMode.TranslatePoint(new Point(), editor).Y < editor.Board.TranslatePoint(new Point(), editor).Y &&
                  editor.ActiveName.Text == A.Name && editor.Details.Text.Contains("800 × 960 · X 0 Y 0") &&
                  editor.ActiveIcon.Content is FrameworkElement,
                  "wide editor shows the windows panel on the left and the active window's size and display-relative coordinates");
            var tile = editor.Board.Children.OfType<ContentControl>().First();
            Check(tile.InputHitTest(new Point(tile.ActualWidth - 12, tile.ActualHeight - 12))
                  is Border { Name: "Grip" }, "selected miniature has a reachable corner resize grip");
            Check(Rows().Select(row => row.IsChecked).SequenceEqual([true, true, true, false, false]) &&
                  AutomationProperties.GetName(Rows()[1]).Contains("Saved position only"),
                  "saved windows stay checked even if closed, with additional open windows available");
            await CanvasWindowTests(editor, host, source);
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
            editor.MoveSidebar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            host.UpdateLayout();
            Check(editor.Inspector.TranslatePoint(new Point(), editor).Y >
                  editor.Board.TranslatePoint(new Point(0, editor.Board.ActualHeight), editor).Y && editor.Result[2] == draft &&
                  editor.ActiveName.Text == draft.Name && Tiles() == 3 &&
                  AutomationProperties.GetName(editor.MoveSidebar) == "Move Windows panel to the top",
                  "stacked Windows panel moves below the canvas and keeps the active draft");
            editor.MoveSidebar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            host.UpdateLayout();
            Check(Grid.GetRow(editor.Inspector) == 0, "stacked Windows panel moves back above the canvas");
            Rows()[2].IsChecked = false;
            Check(Tiles() == 2 && editor.Result.SequenceEqual([A, minimized]),
                  "unchecking the active window removes just its tile");
            Rows()[2].IsChecked = true;
            Check(Tiles() == 3 && editor.Result.SequenceEqual([A, minimized, draft]),
                  "rechecking a window restores its draft");
            for (int i = 0; i < 3; i++) Rows()[i].IsChecked = false;
            Check(Tiles() == 0 && editor.Result.Length == 0 && !editor.State.IsEnabled && !editor.Monitor.IsEnabled,
                  "empty selection disables placement controls");
            int EmptyDisplays() => All<TextBlock>(editor.Board).Count(t => t.Text == "No windows" && t.IsVisible);
            Check(EmptyDisplays() == 2 && editor.ActiveIcon.Content == null,
                  "empty work areas are labeled and clear the previous app icon");
            Rows()[3].IsChecked = true;
            Check(Tiles() == 1 && EmptyDisplays() == 1 && editor.Result.SequenceEqual([D]) && editor.State.IsEnabled &&
                  editor.Monitor.SelectedIndex == 0, "checking an open window activates it on the empty board");
            var many = Enumerable.Range(1, 70).Select(i =>
                Sample($"Example {i}", i, MainScreen, MainScreen.Work)).ToArray();
            editor.SetWindows([], many, false);
            await Until(() => editor.WindowScroll.ScrollableHeight > 0);
            Rows()[^1].IsChecked = true;
            await Until(() => editor.WindowScroll.VerticalOffset > 0);
            Check(editor.Result.Single() == many.Last() && Tiles() == 1 && editor.Board.IsVisible,
                  "a long sidebar scrolls to the active row independently of the canvas");
            editor.SetWindows([A, C, D, E], [B], false);
            editor.QuickLayout.SelectedIndex = 2;
            Check(!editor.ArrangeButton.IsEnabled && editor.Snap.IsChecked == true &&
                  AutomationProperties.GetName(editor.QuickLayout) == "Quick layout",
                  "presets require enough checked windows on the active display");
            editor.SelectWindow(3);
            Check(editor.InitialPreset() == 2 && editor.ArrangeButton.IsEnabled &&
                  editor.PresetHint.Text.Contains($"{E.Name} → {C.Name} → {D.Name}"),
                  "layout hint identifies the draft windows in slot order");
            editor.ArrangeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(editor.Result[0] == A && editor.Result[3].Bounds == D.Bounds &&
                  editor.Result[1].Bounds == new Box(1280, 0, 640, 540) && !editor.Result[1].Maximized &&
                  editor.Result[2].Bounds == new Box(1280, 540, 640, 540) && editor.HasChanges,
                  "Arrange uses the active window first and leaves other displays alone");
            editor.Reset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(editor.Result[3] == E && editor.Result[2] != D, "reset after arranging affects one draft window");
            editor.SetWindows([], [], false);
            Check(Rows().Length == 0 && Tiles() == 0 && editor.Result.Length == 0,
                  "an empty scan leaves no stale windows");
            editor.PopOut.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var emptyCanvas = Window.GetWindow(editor.Board);
            host.Close();
            Check(!emptyCanvas.IsVisible, "closing the owner closes even an empty detached canvas");
        }
        finally { if (host.IsVisible) host.Close(); }
        Check(source.SequenceEqual([A, minimized, C]), "closing visual editor leaves the input unchanged");
    }
}
