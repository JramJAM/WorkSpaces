// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Jam;

static partial class Program
{
    [System.Runtime.InteropServices.DllImport("user32")]
    static extern bool ShowWindowAsync(nint window, int command);

    // Restrict restore discovery to the test executable identified by our own child.
    sealed class ChildDesktop(string signal) : Desktop
    {
        internal Process? Child;
        internal override Live[] Scan()
        {
            if (Child == null && File.Exists(signal) && int.TryParse(File.ReadAllText(signal), out int pid))
            {
                Child = Process.GetProcessById(pid);
                if (Child.MainModule?.FileName != Environment.ProcessPath)
                    throw new Exception("Unexpected child executable");
            }
            return Child == null ? [] : Native.Scan(Child.Id);
        }
        internal override bool Launch(AppId app) => app.Exe == Environment.ProcessPath && Native.Launch(app);
    }

    static async Task RealWindow(string root)
    {
        // Launch only this test executable. The child identifies itself using an isolated file.
        string signal = Path.Combine(root, "child");
        Environment.SetEnvironmentVariable("JAM_DISPOSABLE", signal);
        var desktop = new ChildDesktop(signal);
        Process? child = null;
        try
        {
            var app = new AppId(Environment.ProcessPath!, "");
            Check(Native.Launch(app), "start disposable test process");
            await Until(() => File.Exists(signal), 900);
            child = Process.GetProcessById(int.Parse(File.ReadAllText(signal)));
            if (child.MainModule?.FileName != app.Exe) throw new Exception("Wrong test binary");
            await Until(() => Native.Scan(child.Id).Length == 1);
            var w = Native.Scan(child.Id).Single();
            Check(w.App == app && Native.StillSame(w), "disposable window identity");
            var area = w.Screen.Work;
            var target = new Box(area.X + 30, area.Y + 36, 420, 300);
            Check(!await Native.PlaceAsync(w with { Started = 1 }, target, false, default), "stale process refused");
            Check(await Native.PlaceAsync(w, target, false, default), "native position and size");
            Check(await Native.PlaceAsync(w, area, true, default), "native maximize");
            var maximized = desktop.Scan().Single();
            var undo = new UndoRestore(desktop);
            undo.Remember(maximized);
            Check(!await Native.FocusMinimize(maximized with { Started = 1 }, default) && !desktop.Scan().Single().Minimized,
                  "native focus rejects stale identity");
            Check(await Native.FocusMinimize(maximized, default) && desktop.Scan().Single().Minimized,
                  "native focus minimizes only the disposable window");
            Check((await undo.Run(new Progress<string>(), default)).Single().Placed &&
                  desktop.Scan().Single() == maximized, "native undo restores maximized and hidden normal bounds");
            Check(await Native.PlaceAsync(w, target, false, default), "native normal restore");
            Live Current() => Native.Scan(child.Id).Single();
            ShowWindowAsync((nint)w.Handle, 6);
            await Until(() => Current().Minimized);
            var small = Current();
            Check(!small.Maximized && small.Bounds != area && Current() == small, "capture without unminimizing");
            var moved = small.Bounds with { X = area.X + 95, Y = area.Y + 90 };
            Check(await Native.PlaceAsync(small, moved, false, default, true) &&
                Current().Bounds == moved, "change restore bounds while minimized");
            var minimizedBefore = Current();
            undo.Remember(minimizedBefore);
            Check(await Native.PlaceAsync(small, area, true, default), "visible layout overrides minimized");
            Check((await undo.Run(new Progress<string>(), default)).Single().Placed && Current() == minimizedBefore,
                  "native undo recovers a previously minimized window and its restore bounds");
            Check(await Native.PlaceAsync(small, area, true, default), "maximize after undo");
            ShowWindowAsync((nint)w.Handle, 6);
            await Until(() => Current().Minimized);
            Check(Current().Maximized && Current().Bounds != area, "capture prior maximize");
            Check(await Native.PlaceAsync(w, target, false, default), "restore normal from minimized maximize");
            Check(await Native.PlaceAsync(w, moved, true, default, true), "minimize to reopen maximized");
            ShowWindowAsync((nint)w.Handle, 9);
            await Until(() => !Current().Minimized);
            Check(Current().Maximized, "Windows restores prior maximize");
            Check(await Native.PlaceAsync(w, moved, false, default, true), "override maximize with minimized normal");
            ShowWindowAsync((nint)w.Handle, 9);
            await Until(() => !Current().Minimized);
            Check(!Current().Maximized, "Windows restores normal");

            var layout = new Layout("Sample", [small with { Bounds = moved }]);
            // Allow a cold WPF child time to start on busy build hosts.
            // The shared restore tests separately check timeouts and duplicate launches.
            var run = new Restore(desktop, 120, 500);
            Check((await run.Run(layout, new Progress<string>(), default)).Single().Placed &&
                  Current().Minimized && Current().Bounds == moved, "minimize reused window");
            Check((await run.Undo.Run(new Progress<string>(), default)).Single().Placed && !Current().Minimized,
                  "native undo reverses a restore without closing the app");
            child.CloseMainWindow();
            Check(child.WaitForExit(4000), "close before relaunch");
            child.Dispose();
            child = null;
            desktop.Child = null;
            File.Delete(signal);
            var result = await run.Run(layout, new Progress<string>(), default);
            child = desktop.Child;
            Check(!run.Undo.Available, "newly launched app excluded from undo");
            Check(result.Single().Placed && child != null && child.Id != w.Pid &&
                  Current().Minimized && Current().Bounds == moved, "relaunch and apply minimized layout");
        }
        finally
        {
            Environment.SetEnvironmentVariable("JAM_DISPOSABLE", null);
            child ??= desktop.Child;
            if (child != null && !child.HasExited && child.MainModule?.FileName == Environment.ProcessPath)
            {
                child.CloseMainWindow();
                Check(child.WaitForExit(4000), "disposable child closed");
            }
            child?.Dispose();
        }
    }

    static async Task Until(Func<bool> ready, int attempts = 120)
    {
        for (int i = 0; i < attempts; i++) { await Task.Delay(65); if (ready()) return; }
        throw new TimeoutException();
    }

    static IEnumerable<T> All<T>(DependencyObject obj) where T : DependencyObject
    {
        if (obj is T found) yield return found;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(obj); i++)
            foreach (var child in All<T>(VisualTreeHelper.GetChild(obj, i))) yield return child;
    }

    static async Task Screens(Application app, string folder, string? shots)
    {
        var themes = SampleThemes();
        var store = new Store(folder, themes);
        var minimized = B with { Minimized = true };
        var desktop = new Fake { Open = [A, minimized, C, D, E] };
        var ui = new MainWindow(store, desktop) { ShowActivated = false };
        ui.Show();
        Check(ui.Title == "JAM WorkSpaces" &&
              typeof(MainWindow).Assembly.GetName().Name == ui.Title, "application title and assembly name");
        async Task Capture(string name, Window? window = null)
        {
            await Task.Delay(300);
            window ??= ui;
            // Mica is composed outside WPF. Use its system opaque fallback for offline captures.
            if (window.Background is not SolidColorBrush { Color.A: 255 })
                window.SetResourceReference(Control.BackgroundProperty, "SolidBackgroundFillColorBaseBrush");
            window.UpdateLayout();
            if (shots == null) return;

            var content = (FrameworkElement)window.Content;
            SaveVisual(name, window, (int)content.ActualWidth + (int)(content.Margin.Left + content.Margin.Right),
                (int)content.ActualHeight + (int)(content.Margin.Top + content.Margin.Bottom));
        }
        void SaveVisual(string name, Visual visual, int width, int height)
        {
            if (shots == null) return;
            var image = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            image.Render(visual);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using var file = File.Create(Path.Combine(shots, name + ".png"));
            encoder.Save(file);
        }
        void Invoke(string label) => All<Button>(ui).Single(b => AutomationProperties.GetName(b) == label)
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Capture("empty");
        await GalleryTests(Path.Combine(folder, "gallery"), Capture);
        Check(!All<Button>(ui).Single(b => AutomationProperties.GetName(b) == "Open Visual Editor").IsEnabled,
              "the editor needs a saved workspace");
        Invoke("+  New workspace");
        var editor = await ReadyEditor(ui, 5);
        CheckEditorHeading(ui, "New workspace");
        Check(!ui.Notice.IsVisible && ui.Footer.IsVisible, "new workspace has no empty notice");
        Check(editor.FocusMode.IsChecked == false, "new workspace defaults to Focus mode off");
        Invoke("Save");
        Check(ui.Notice.IsVisible && ui.Notice.Text.Length > 0, "validation still visible");
        editor.WorkspaceName.Text = "Planning";
        ui.SwitchAppearance.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        ui.UpdateLayout();
        Check(editor.WorkspaceName.Text == "Planning" && ui.EditorHost.Content == editor && editor.HasChanges,
              "switching appearance keeps the unsaved editor draft");
        ui.SwitchAppearance.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        ui.UpdateLayout();
        Invoke("Save");
        Check(ui.Notice.IsVisible && store.Load().Length == 0, "a named workspace still requires a window");
        foreach (var choice in All<CheckBox>(editor.WindowsList).ToArray().Where(c => new[] { D.Name, E.Name }.Any(AutomationProperties.GetName(c).StartsWith)))
            choice.IsChecked = true;
        Invoke("Save");
        Invoke("+  New workspace");
        editor = await ReadyEditor(ui, 5);
        Check(All<CheckBox>(editor.WindowsList).Any(c => AutomationProperties.GetName(c).Contains("Minimized")), "new picker includes minimized");
        editor.WorkspaceName.Text = "Art studio";
        foreach (var choice in All<CheckBox>(editor.WindowsList).ToArray().Where(c => new[] { A.Name, B.Name, C.Name }.Any(AutomationProperties.GetName(c).StartsWith)))
            choice.IsChecked = true;
        Invoke("Save");
        Check(store.Load().First().Windows.Length == 3, "picker and multiple saves");
        Check(ui.Heading.Text == "Workspaces", "Gallery heading identifies the workspaces");
        await Capture("workspaces");
        CheckHomeTargets(ui);
        double homeWidth = ui.Width, homeHeight = ui.Height;
        ui.Width = ui.MinWidth;
        ui.Height = ui.MinHeight;
        await Capture("workspaces-narrow");
        CheckHomeTargets(ui);
        ui.Width = homeWidth;
        ui.Height = homeHeight;
        Check(All<Button>(ui).Single(b => AutomationProperties.GetName(b) == "Open Visual Editor").IsEnabled &&
              All<Button>(ui.Rows).Count(b => AutomationProperties.GetName(b).StartsWith("Edit ")) == 2,
              "each card has Edit alongside the global editor shortcut");
        await VisualEditorTests(ui);
        Check(ui.OpenThemes.TranslatePoint(new Point(), ui).X < ui.SwitchAppearance.TranslatePoint(new Point(), ui).X,
              "palette precedes appearance toggle");
        ui.SwitchAppearance.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(store.Appearance.Load().Dark.HasValue, "switch to opposite Windows mode");
        ui.SwitchAppearance.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(store.Appearance.Load() == new Appearance(), "switch back to system");
        void Pick(int index, string? shot = null)
        {
            Exception? failure = null;
            _ = ui.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(async () =>
            {
                var picker = ui.OwnedWindows.OfType<ThemePicker>().Single();
                try
                {
                    Check(picker.Choices.Children.Count == themes.Length + 1, "system plus all theme cards");
                    var option = (RadioButton)picker.Choices.Children[index];
                    option.RaiseEvent(new RoutedEventArgs(RadioButton.ClickEvent));
                    Check(option.IsChecked == true && store.Appearance.Load().Theme == (ColorTheme?)option.Tag,
                          "card applies and saves immediately");
                    if (shot != null) await Capture(shot, picker);
                    if (shot == "themes-empty")
                        await ManageThemes(picker, folder, Capture);
                    if (index == 1)
                    {
                        picker.Update(store.Appearance.Load(), true, 1.5, null);
                        picker.UpdateLayout();
                        var preview = (FrameworkElement)option.Template.FindName("Sample", option);
                        Check(!preview.IsVisible && picker.Done.IsVisible, "scaled contrast picker hides samples");
                        picker.Update(store.Appearance.Load(), false, 1, null);
                        picker.UpdateLayout();
                        Check(preview.IsVisible, "samples return after contrast");
                    }
                    picker.Width = 520;
                    await Until(() => picker.Choices.ColumnDefinitions.Count == 1);
                }
                catch (Exception error) { failure = error; }
                finally { picker.Done.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
            }));
            ui.UpdateLayout();
            Invoke("Color themes");
            ui.UpdateLayout();
            if (failure != null) throw failure;
        }
        Pick(1, "themes");
        await Capture("custom-light");
        Invoke("Open Visual Editor");
        editor = await ReadyEditor(ui, 5, "Art studio");
        await Capture("visual-light");
        await CheckPicker("quick-layouts-light");
        Check(ReferenceEquals(editor.Board.FindResource("SolidBackgroundFillColorBaseBrush"), themes[0].Roles["appBackground"]),
              "the embedded editor inherits the active theme");
        Invoke("Cancel");
        Check(ui.Heading.Text == "Workspaces" && store.Load().First().Windows.Contains(minimized),
              "cancel returns to workspaces and preserves saved windows");
        desktop.ScanFails = true;
        Invoke("Open Visual Editor");
        editor = await ReadyEditor(ui, 3, "Art studio");
        Check(ui.Notice.Text.Contains("Couldn't list") && editor.Result.SequenceEqual(store.Load().First().Windows),
              "a failed scan leaves the saved draft available");
        desktop.ScanFails = false;
        Invoke("Cancel");
        Pick(2, "themes-dark");
        await Capture("custom-dark");
        ui.ApplyAppearance(false, true);
        Check(app.ThemeMode == ThemeMode.System && store.Appearance.Load().Theme == themes[1],
              "contrast suspends custom colors without changing preference");
        ui.ApplyAppearance(false, false);
        ui.UpdateLayout();
        Check(app.ThemeMode == ThemeMode.Dark && ui.MoonIcon.IsVisible, "custom dark restored");
        Pick(0);
        Check(store.Load().First().Windows.Contains(minimized), "minimized state persisted");
        desktop.Open = [A with { Bounds = B.Bounds }, minimized, C, D, E];
        Invoke("Open Visual Editor");
        editor = await ReadyEditor(ui, 5, "Art studio");
        Check(All<CheckBox>(editor.WindowsList).Any(c => c.IsChecked == true && AutomationProperties.GetName(c).Contains("Minimized")),
              "edit picker checks minimized window");
        Check(!ui.Notice.IsVisible && ui.Footer.IsVisible, "edit workspace has no empty notice");
        await Capture("editor");
        async Task CheckPicker(string shot)
        {
            var draft = editor.Result;
            var picker = editor.QuickLayout;
            picker.IsDropDownOpen = true;
            try
            {
                await Until(() => picker.ItemContainerGenerator.ContainerFromIndex(3) is ComboBoxItem { IsVisible: true });
                await Task.Delay(250);
                var rows = picker.Items.Cast<VisualEditor.Preset>()
                    .Select(p => (ComboBoxItem)picker.ItemContainerGenerator.ContainerFromItem(p)).ToArray();
                Check(rows.Length == 4 && rows.All(row =>
                    System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(row)?.GetName() ==
                        ((VisualEditor.Preset)row.Content).Label &&
                    All<System.Windows.Shapes.Rectangle>(row).Count(r => r.IsVisible && r.DataContext is Rect) ==
                    ((VisualEditor.Preset)row.Content).Panes.Length &&
                    All<TextBlock>(row).Any(t => t.IsVisible && t.Text == row.Content.ToString())),
                    "WPF picker shows each layout and its label before selection");
                var popup = (FrameworkElement)PresentationSource.FromVisual(rows[0])!.RootVisual;
                SaveVisual(shot, popup, (int)popup.ActualWidth, (int)popup.ActualHeight);
            }
            finally { picker.IsDropDownOpen = false; }
            foreach (int i in new[] { 1, 3, 0, 2 }) picker.SelectedIndex = i;
            ui.UpdateLayout();
            Check(!editor.HasChanges && editor.Result.SequenceEqual(draft) &&
                All<System.Windows.Shapes.Rectangle>(picker).Count(r => r.IsVisible && r.DataContext is Rect) == 3,
                "selecting a preset changes the closed preview without rearranging the WPF draft");
        }
        await CheckPicker("quick-layouts");
        Pick(2);
        await Capture("editor-dark");
        await CheckPicker("quick-layouts-dark");
        int Guides() => editor.Board.Children.OfType<Border>().Count(b => b.IsVisible && !b.IsHitTestVisible);
        editor.BeginDrag(new(100, 100), false);
        editor.DragToPoint(new(97, 100), false);
        await Capture("editor-guides");
        Check(Guides() == 2 && editor.Result[0] == minimized, "WPF alignment guides overlay the snapped tile");
        editor.DragToPoint(new(97, 100), true);
        Check(Guides() == 0 && editor.Result[0].Bounds.X < minimized.Bounds.X,
            "Ctrl releases magnetic edges and guides during a drag");
        editor.DragToPoint(new(97, 100), false);
        Check(editor.CancelGesture() && Guides() == 0 && !editor.HasChanges,
            "cancel clears guides and restores a clean draft");
        Check(ReferenceEquals(editor.Board.FindResource("SolidBackgroundFillColorBaseBrush"), themes[1].Roles["appBackground"]),
              "the open canvas follows a live theme change");
        double fontSize = ui.FontSize;
        ui.FontSize = 21;
        await Capture("editor-scaled");
        CheckEditorHeading(ui, "Visual Editor");
        Check(editor.Board.ActualHeight >= 160 && editor.WindowScroll.ViewportHeight > 0 &&
              (editor.WindowScroll.ScrollableHeight > 0 ||
               editor.WindowsList.Children.Cast<FrameworkElement>().All(row =>
                   row.TranslatePoint(new Point(0, row.ActualHeight), editor.WindowScroll).Y <= editor.WindowScroll.ActualHeight + 1)),
              "larger text preserves the canvas and makes every sidebar row reachable");
        ui.FontSize = fontSize;
        ui.Width = 560;
        await Capture("editor-narrow");
        CheckEditorHeading(ui, "Visual Editor");
        await CheckPicker("quick-layouts-narrow");
        Check(editor.Board.ActualWidth > 0 && editor.Board.ActualHeight > 0 && ui.Footer.ActualWidth > 0 && ui.OpenThemes.TranslatePoint(new Point(0, ui.OpenThemes.ActualHeight), ui).Y <
              ui.Footer.TranslatePoint(new Point(), ui).Y, "editor and appearance controls stay separate");
        ui.Width = 780;
        Pick(0);
        desktop.Open = [A with { Bounds = B.Bounds, Minimized = true }, B, C, D, E];
        editor.FocusMode.IsChecked = true;
        Invoke("Rename workspace");
        await Capture("rename");
        editor.WorkspaceName.Text = "Studio";
        Invoke("Done renaming");
        Check(editor.WorkspacePicker.IsVisible && !editor.WorkspaceName.IsVisible &&
              store.Load().First().Name == "Art studio", "Done stages a rename until Save");
        Invoke("Save");
        Check(store.Load().First().Name == "Studio" && store.Load().First().Windows.Contains(A), "rename keeps saved geometry");
        ui.UpdateLayout();
        Invoke("Open Visual Editor");
        editor = await ReadyEditor(ui, 5, "Studio");
        Check(editor.FocusMode.IsChecked == true &&
              !store.Load().Last().FocusMode, "Focus mode saved independently and reopened");
        Invoke("Refresh");
        await Until(() => All<Button>(ui).Any(b => b.IsEnabled && AutomationProperties.GetName(b) == "Save"));
        Invoke("Save");
        Check(store.Load().First().Windows.Single(w => w.Name == A.Name).Bounds == B.Bounds, "refresh updates geometry");
        Check(store.Load().First().Windows.Single(w => w.Name == A.Name).Minimized &&
              !store.Load().First().Windows.Single(w => w.Name == B.Name).Minimized, "refresh both state changes");
        var prior = store.Load().First();
        var path = Path.Combine(folder, "workspaces.json");
        var savedBytes = File.ReadAllBytes(path);
        desktop.Open = [D];
        Invoke("Quick Update Studio");
        await Until(() => ui.Rows.IsEnabled);
        Check(ui.Notice.Text.Contains("No unique") && File.ReadAllBytes(path).SequenceEqual(savedBytes),
              "Quick Update without matches leaves the profile intact");
        desktop.Open = [A, C, D];
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Invoke("Quick Update Studio");
            await Until(() => ui.Rows.IsEnabled);
            Check(ui.Notice.Text.Contains("Couldn't save"), "Quick Update reports a failed write");
        }
        Check(File.ReadAllBytes(path).SequenceEqual(savedBytes), "failed Quick Update preserves original");
        Invoke("Quick Update Studio");
        await Until(() => ui.Rows.IsEnabled);
        var refreshed = store.Load().First();
        Check(refreshed.Windows.SequenceEqual(prior.Windows.Select(w => w.SameApp(A) ? A : w)) &&
              refreshed.FocusMode && ui.Notice.Text.Contains("Kept 1") && desktop.Moves == 0 &&
              desktop.Launches == 0, "Quick Update saves only matched members without moving or launching");
        desktop.Open = [A, B, C, D];
        bool HasButton(string label) => All<Button>(ui).Any(b => AutomationProperties.GetName(b) == label);
        bool OnList() => ui.Heading.Text == "Workspaces" && !HasButton("Done") &&
            !All<Button>(ui.Footer).Any() && !HasButton("Undo Restore");
        Check(OnList() && HasButton("Apply Studio") && HasButton("Apply Planning"),
              "each workspace starts with Apply and the footer has no Undo");
        Invoke("Apply Studio");
        await Until(() => OnList() && HasButton("Undo Studio"));
        Check(desktop.Focused.SequenceEqual([D]) && HasButton("Apply Planning") && !HasButton("Apply Studio"),
              "successful Apply returns directly to list and only its own row offers Undo");
        await Capture("applied");
        Invoke("Undo Studio");
        await Until(() => OnList() && HasButton("Apply Studio"));
        Check(desktop.Moves == 7 && desktop.Launches == 0 && !HasButton("Undo Studio"),
              "row Undo reverses Focus mode and positions once, then returns directly to Apply");

        desktop.Open = [A, B, C, D, E with { Bounds = D.Bounds }];
        Invoke("Apply Planning");
        await Until(() => OnList() && HasButton("Undo Planning"));
        Invoke("Apply Studio");
        await Until(() => OnList() && HasButton("Undo Studio"));
        Check(HasButton("Apply Planning") && !HasButton("Undo Planning"), "Undo moves to the latest applied row");

        desktop.Open = [A with { Bounds = B.Bounds }, B, C, D];
        Invoke("Quick Update Studio");
        await Until(() => ui.Rows.IsEnabled);
        Check(HasButton("Undo Studio") && store.Load().First().Windows.Any(w => w.SameWindow(A) && w.Bounds == B.Bounds),
              "Quick Update preserves row Undo");
        ui.UpdateLayout();
        Invoke("Open Visual Editor");
        editor = await ReadyEditor(ui, 4, "Studio");
        Invoke("Rename workspace");
        editor.WorkspaceName.Text = "Design";
        Invoke("Save");
        Check(HasButton("Undo Design") && HasButton("Apply Planning"), "Undo follows a renamed workspace");

        desktop.Open = [A, B, C];
        Invoke("Apply Planning");
        await Until(() => ui.Heading.Text == "Check your windows");
        Check(HasButton("Done") && !All<Button>(ui.Footer).Any(), "failed Apply still reports errors without footer Undo");
        Invoke("Done");
        Check(HasButton("Undo Design"), "an unsuccessful attempt without changes retains the previous Undo");
        desktop.Open = [A, B, C, D, E];
        Invoke("Apply Planning");
        await Until(() => ui.Heading.Text == "Check your windows");
        Invoke("Done");
        Check(HasButton("Apply Design") && HasButton("Undo Planning"), "partial Apply moves Undo to the affected row");
        Invoke("Undo Planning");
        await Until(() => ui.Heading.Text == "Check your windows");
        Invoke("Done");
        Check(HasButton("Undo Planning"), "partial Undo can be retried from the row");
        desktop.Open = [A, B, C, D];
        Invoke("Undo Planning");
        await Until(() => ui.Heading.Text == "Check your windows");
        Invoke("Done");
        Check(HasButton("Apply Planning") && HasButton("Apply Design"), "discarded stale window clears row Undo");
        ui.ApplyAppearance(false, false);
        Check(ui.SunIcon.Visibility == Visibility.Visible, "simulated system light updates the toggle");
        ui.ApplyAppearance(true, false);
        Check(ui.MoonIcon.Visibility == Visibility.Visible, "simulated system dark updates the toggle");
        app.ThemeMode = ThemeMode.Dark;
        await Capture("dark");
        ui.ApplyAppearance(false, false);
        app.ThemeMode = ThemeMode.Light;
        ui.Width = 570;
        await Capture("light");
        ui.Close();
        Reopen(store, desktop);

        store.Appearance.Save(new(Theme: themes[1]));
        var empty = new Store(folder, []);
        ui = new MainWindow(empty, desktop) { ShowActivated = false };
        ui.Show();
        Check(empty.Appearance.Warning != null && store.Appearance.Load().Theme == themes[1],
              "missing collection preserves the saved theme and falls back to Windows");
        store = empty;
        themes = [];
        Pick(0, "themes-empty");
        Check(store.Appearance.Load() == new Appearance(), "empty palette saves System Default");
        ui.Close();
    }

    [STAThread]
    static int Main(string[] args)
    {
        var app = new Application { ThemeMode = ThemeMode.System, ShutdownMode = ShutdownMode.OnExplicitShutdown };
        if (Environment.GetEnvironmentVariable("JAM_DISPOSABLE") is { } signal)
        {
            var test = new Window { Title = "Disposable window", Width = 380, Height = 250, ShowActivated = false };
            test.Closed += (_, _) => app.Shutdown();
            test.Show();
            try { File.WriteAllText(signal, Environment.ProcessId.ToString()); }
            catch (DirectoryNotFoundException) { test.Close(); return 1; }
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
            timer.Tick += (_, _) => test.Close();
            timer.Start();
            return app.Run();
        }
        app.Startup += async (_, _) =>
        {
            var root = Directory.CreateTempSubdirectory("WorkSpacesTests-");
            int result = 0;
            try
            {
                CornerClickTests();
                DialogTests(Path.Combine(root.FullName, "dialogs"));
                if (args is ["--dialogs"]) return;
                MatchingTests.Run();
                MonitorProfileTests(Path.Combine(root.FullName, "monitors"));
                await WorkspaceSwitchTests(Path.Combine(root.FullName, "switch"));
                await DraftTests(Path.Combine(root.FullName, "draft"));
                await TrayTests(Path.Combine(root.FullName, "tray"));
                await RestoreTests();
                Profiles(Path.Combine(root.FullName, "profiles"));
                Preferences(Path.Combine(root.FullName, "preferences"));
                ThemeFiles(Path.Combine(root.FullName, "library"));
                await Logic(Path.Combine(root.FullName, "store"));
                await RealWindow(root.FullName);
                await Screens(app, Path.Combine(root.FullName, "ui"), args.FirstOrDefault());
            }
            catch (Exception e) { Console.Error.WriteLine(e); result = 1; }
            finally { root.Delete(true); app.Shutdown(result); }
        };
        return app.Run();
    }
}
