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
    static readonly Display Left = new("left", "Display 1", new(-1600, 0, 1600, 960), false);
    static readonly Display MainScreen = new("main", "Display 2", new(0, 0, 1920, 1080), true);
    static Live Sample(string name, int id, Display screen, Box box) =>
        new(new(Path.Combine(Path.GetTempPath(), name + ".exe"), ""), name, id, id, id, screen, box, false, false);
    static readonly Live A = Sample("Sketchpad", 1, Left, new(-1600, 0, 800, 960));
    static readonly Live B = Sample("Color Lab", 2, Left, new(-800, 0, 800, 960));
    static readonly Live C = Sample("Field Notes", 3, MainScreen, MainScreen.Work) with { Maximized = true };
    static readonly Live D = Sample("Daybook", 4, MainScreen, new(0, 0, 1280, 1080));
    static readonly Live E = Sample("Ledger", 5, MainScreen, new(1280, 0, 640, 1080));

    sealed class Fake : Desktop
    {
        internal Live[] Open = [A, B, C, D, E];
        internal int Launches, Moves, Delay;
        internal override Live[] Scan() => Delay-- > 0 ? [] : Open;
        internal override Display[] Displays() => [MainScreen, Left];
        internal override bool Launch(AppId app) { Launches++; return app == A.App; }
        internal override Task<bool> Place(Live window, Box box, bool maximize, bool minimize, CancellationToken token)
        {
            Moves++;
            return Task.FromResult(window != E);
        }
    }

    static void Check(bool value, string label)
    {
        if (!value) throw new Exception("Failed " + label);
        Console.WriteLine("PASS " + label);
    }

    static void Profiles(string root)
    {
        var current = Path.Combine(root, "JAM WorkSpaces");
        var legacy = Path.Combine(root, "JAM Workspace");
        Check(Store.ProfileFolder(root) == current && !Directory.Exists(root), "new profile uses plural name");
        var old = new Store(legacy);
        old.Save([new("Studio", [A, B])]);
        old.Save([new("Studio", [C])]);
        var path = Path.Combine(legacy, "workspaces.json");
        var original = File.ReadAllBytes(path);
        var backup = File.ReadAllBytes(path + ".bak");
        var upgraded = new Store(Store.ProfileFolder(root));
        Check(upgraded.Load().Single().Windows.Single() == C && original.SequenceEqual(File.ReadAllBytes(path)) &&
              backup.SequenceEqual(File.ReadAllBytes(path + ".bak")) && !Directory.Exists(current),
              "upgrade reads original data in place without touching either save");
        upgraded.Save([new("Studio", [A])]);
        Check(old.Load().Single().Windows.Single() == A, "earlier version can read updated layouts");
        File.Move(path, path + ".saved");
        Check(Store.ProfileFolder(root) == legacy, "legacy backup remains discoverable");
        File.Move(path + ".saved", path);
        new Store(current).Save([new("Planning", [D])]);
        Check(Store.ProfileFolder(root) == current && old.Load().Single().Windows.Single() == A,
              "both profiles remain independent");
    }

    static async Task Logic(string root)
    {
        Check(!Store.IsLocalProfile("relative") && !Store.IsLocalProfile(@"\\example\share") &&
              !Store.IsLocalProfile(Path.Combine(AppContext.BaseDirectory, "app")), "profile isolation");
        var store = new Store(root);
        Check(store.Load().Length == 0 && !Directory.Exists(root), "empty profile has no writes");
        store.Save([new("Studio", [A, B])]);
        Check(store.Load().Single().Windows.SequenceEqual([A, B]), "private round trip");
        store.Save([new("Studio", [A])]);
        var path = Path.Combine(root, "workspaces.json");
        var original = File.ReadAllBytes(path);
        try { store.Save([new("Studio", [A]), new("studio", [B])]); throw new Exception(); }
        catch (InvalidDataException) { }
        Check(File.Exists(path + ".bak") && original.SequenceEqual(File.ReadAllBytes(path)), "invalid save preserves file");
        File.WriteAllText(path, "{");
        try { store.Load(); throw new Exception(); }
        catch (System.Text.Json.JsonException) { }
        Check(File.ReadAllText(path) == "{", "corrupt file preserved");
        Check(Native.IsValid(new("", "Studio.Test_123456789abcd!App")) &&
            !Native.IsValid(new("", "Studio.Test_123456789abcd!App /x")) &&
            !Native.IsValid(new(A.App.Exe + " -x", "")) && !Native.IsValid(new(@"\\example\share\file.exe", "")),
            "launcher validation");
        var parent = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var versioned = Path.Combine(parent, "Sketchpad", "app-2.1.0", "Sketchpad.exe");
        Check(Native.VersionedRoot(versioned) == Path.Combine(parent, "Sketchpad"), "versioned launcher recognition");
        Check(A.Map([MainScreen]) == (new Box(0, 0, 960, 1080), true) &&
              B.Map([MainScreen, Left]) == (B.Bounds, false), "negative origin and missing display");
        var scaled = Left with { Work = new(-2400, 100, 2400, 1440) };
        Check(B.Map([scaled]).Target == new Box(-1200, 100, 1200, 1440), "scaled work area");
        var other = A with { Handle = 26, Pid = 26 };
        Check(Matching.Pair([A], [A, other])[A] == A && Matching.Pair([A], [other, other with { Handle = 27 }]).Count == 0,
              "exact and ambiguous matches");
        var fake = new Fake { Open = [A], Delay = 2 };
        var run = new Restore(fake, 5, 1);
        var progress = new Progress<string>();
        var outcomes = await run.Run(new("Test", [A, B]), progress, default);
        Check(outcomes.Count(x => x.Placed) == 1 && fake.Moves == 1 && fake.Launches == 2, "delayed and failed launches");
        fake.Open = [];
        Check(!(await run.Run(new("Timeout", [A]), progress, default)).Single().Placed && fake.Launches == 3,
              "bounded timeout without duplicate launch");
        fake.Open = [A, E];
        Check((await run.Run(new("Partial", [A, E]), progress, default)).Count(r => r.Placed) == 1 &&
              fake.Launches == 3, "reuse with partial placement");
        try { await run.Run(new("Cancel", [A]), progress, new(true)); throw new Exception(); }
        catch (OperationCanceledException) { Check(true, "cancellation"); }
    }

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
            await Until(() => File.Exists(signal));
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
            Check(await Native.PlaceAsync(w, target, false, default), "native normal restore");
            Live Current() => Native.Scan(child.Id).Single();
            ShowWindowAsync((nint)w.Handle, 6);
            await Until(() => Current().Minimized);
            var small = Current();
            Check(!small.Maximized && small.Bounds != area && Current() == small, "capture without unminimizing");
            var moved = small.Bounds with { X = area.X + 95, Y = area.Y + 90 };
            Check(await Native.PlaceAsync(small, moved, false, default, true) &&
                Current().Bounds == moved, "change restore bounds while minimized");
            Check(await Native.PlaceAsync(small, area, true, default), "visible layout overrides minimized");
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
            var run = new Restore(desktop, 30, 150);
            Check((await run.Run(layout, new Progress<string>(), default)).Single().Placed &&
                  Current().Minimized && Current().Bounds == moved, "minimize reused window");
            child.CloseMainWindow();
            Check(child.WaitForExit(4000), "close before relaunch");
            child.Dispose();
            child = null;
            desktop.Child = null;
            File.Delete(signal);
            var result = await run.Run(layout, new Progress<string>(), default);
            child = desktop.Child;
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

    static async Task Until(Func<bool> ready)
    {
        for (int i = 0; i < 120; i++) { await Task.Delay(65); if (ready()) return; }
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
        var store = new Store(folder);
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
            var image = new RenderTargetBitmap((int)content.ActualWidth + (int)(content.Margin.Left + content.Margin.Right),
                (int)content.ActualHeight + (int)(content.Margin.Top + content.Margin.Bottom), 96, 96, PixelFormats.Pbgra32);
            image.Render(window);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using var file = File.Create(Path.Combine(shots, name + ".png"));
            encoder.Save(file);
        }
        void Invoke(string label) => All<Button>(ui).Single(b => AutomationProperties.GetName(b) == label)
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Capture("empty");
        Invoke("+  New workspace");
        await Until(() => All<CheckBox>(ui).Count() == 5);
        Check(!ui.Notice.IsVisible && ui.Footer.IsVisible, "new workspace has no empty notice");
        Invoke("Save");
        Check(ui.Notice.IsVisible && ui.Notice.Text.Length > 0, "validation still visible");
        All<TextBox>(ui).Single().Text = "Planning";
        foreach (var choice in All<CheckBox>(ui).Where(c => new[] { D.Name, E.Name }.Any(AutomationProperties.GetName(c).StartsWith)))
            choice.IsChecked = true;
        Invoke("Save");
        Invoke("+  New workspace");
        await Until(() => All<CheckBox>(ui).Count() == 5);
        Check(All<CheckBox>(ui).Any(c => AutomationProperties.GetName(c).Contains("Minimized")), "new picker includes minimized");
        All<TextBox>(ui).Single().Text = "Art studio";
        foreach (var choice in All<CheckBox>(ui).Where(c => new[] { A.Name, B.Name, C.Name }.Any(AutomationProperties.GetName(c).StartsWith)))
            choice.IsChecked = true;
        Invoke("Save");
        Check(store.Load().First().Windows.Length == 3, "picker and multiple saves");
        Check(ui.Heading.Text == ui.Title, "home heading matches application name");
        await Capture("workspaces");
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
                    Check(picker.Choices.Children.Count == 23, "system plus all theme cards");
                    var option = (RadioButton)picker.Choices.Children[index];
                    option.RaiseEvent(new RoutedEventArgs(RadioButton.ClickEvent));
                    Check(option.IsChecked == true && store.Appearance.Load().Theme == (ColorTheme?)option.Tag,
                          "card applies and saves immediately");
                    if (shot != null) await Capture(shot, picker);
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
        await Capture("sage");
        Pick(2, "themes-dark");
        await Capture("blush");
        ui.ApplyAppearance(false, true);
        Check(app.ThemeMode == ThemeMode.System && store.Appearance.Load().Theme == ColorTheme.All[1],
              "contrast suspends custom colors without changing preference");
        ui.ApplyAppearance(false, false);
        ui.UpdateLayout();
        Check(app.ThemeMode == ThemeMode.Dark && ui.MoonIcon.IsVisible, "custom dark restored");
        Pick(0);
        Check(store.Load().First().Windows.Contains(minimized), "minimized state persisted");
        desktop.Open = [A with { Bounds = B.Bounds }, minimized, C, D, E];
        Invoke("Edit Art studio");
        await Until(() => All<CheckBox>(ui).Count() == 5);
        Check(All<CheckBox>(ui).Any(c => c.IsChecked == true && AutomationProperties.GetName(c).Contains("Minimized")),
              "edit picker checks minimized window");
        Check(!ui.Notice.IsVisible && ui.Footer.IsVisible, "edit workspace has no empty notice");
        await Capture("editor");
        Pick(2);
        await Capture("editor-dark");
        ui.Width = 560;
        await Capture("editor-narrow");
        Check(ui.Footer.ActualWidth > 0 && ui.Footer.TranslatePoint(new Point(ui.Footer.ActualWidth, 0), ui).X <=
              ui.OpenThemes.TranslatePoint(new Point(), ui).X, "editor and appearance controls stay separate");
        ui.Width = 780;
        Pick(0);
        desktop.Open = [A with { Bounds = B.Bounds, Minimized = true }, B, C, D, E];
        All<TextBox>(ui).Single().Text = "Studio";
        Invoke("Save");
        Check(store.Load().First().Name == "Studio" && store.Load().First().Windows.Contains(A), "rename keeps saved geometry");
        Invoke("Edit Studio");
        await Until(() => All<CheckBox>(ui).Count() == 5);
        Invoke("Refresh");
        await Until(() => All<Button>(ui).Any(b => b.IsEnabled && AutomationProperties.GetName(b) == "Save"));
        Invoke("Save");
        Check(store.Load().First().Windows.Single(w => w.Name == A.Name).Bounds == B.Bounds, "refresh updates geometry");
        Check(store.Load().First().Windows.Single(w => w.Name == A.Name).Minimized &&
              !store.Load().First().Windows.Single(w => w.Name == B.Name).Minimized, "refresh both state changes");
        Invoke("Restore Studio");
        await Until(() => All<TextBlock>(ui).Any(t => t.Text == "Workspace restored"));
        Check(true, "restore through the interface with simulated apps");
        Invoke("Done");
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
            File.WriteAllText(signal, Environment.ProcessId.ToString());
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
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
                Profiles(Path.Combine(root.FullName, "profiles"));
                Preferences(Path.Combine(root.FullName, "preferences"));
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
