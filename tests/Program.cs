using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Jam;

static class Program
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
        internal override Task<bool> Place(Live window, Box box, bool maximize, CancellationToken token)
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

    static async Task RealWindow(string root)
    {
        // Launch only this test executable. The child identifies itself using an isolated file.
        string signal = Path.Combine(root, "child");
        Environment.SetEnvironmentVariable("JAM_DISPOSABLE", signal);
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
        }
        finally
        {
            Environment.SetEnvironmentVariable("JAM_DISPOSABLE", null);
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
        var desktop = new Fake();
        var ui = new MainWindow(store, desktop) { ShowActivated = false };
        // Mica is composed outside WPF. Use its system opaque fallback for offline captures.
        ui.SetResourceReference(Control.BackgroundProperty, "SolidBackgroundFillColorBaseBrush");
        ui.Show();
        async Task Capture(string name)
        {
            await Task.Delay(300);
            ui.UpdateLayout();
            if (shots == null) return;

            var image = new RenderTargetBitmap((int)((FrameworkElement)ui.Content).ActualWidth + 60, (int)((FrameworkElement)ui.Content).ActualHeight + 46, 96, 96, PixelFormats.Pbgra32);
            image.Render(ui);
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
        All<TextBox>(ui).Single().Text = "Planning";
        foreach (var choice in All<CheckBox>(ui).Where(c => new[] { D.Name, E.Name }.Any(AutomationProperties.GetName(c).StartsWith)))
            choice.IsChecked = true;
        Invoke("Save");
        Invoke("+  New workspace");
        await Until(() => All<CheckBox>(ui).Count() == 5);
        All<TextBox>(ui).Single().Text = "Art studio";
        foreach (var choice in All<CheckBox>(ui).Where(c => new[] { A.Name, B.Name, C.Name }.Any(AutomationProperties.GetName(c).StartsWith)))
            choice.IsChecked = true;
        Invoke("Save");
        Check(store.Load().First().Windows.Length == 3, "picker and multiple saves");
        await Capture("workspaces");
        desktop.Open = [A with { Bounds = B.Bounds }, B, C, D, E];
        Invoke("Edit Art studio");
        await Until(() => All<CheckBox>(ui).Count() == 5);
        await Capture("editor");
        All<TextBox>(ui).Single().Text = "Studio";
        Invoke("Save");
        Check(store.Load().First().Name == "Studio" && store.Load().First().Windows.Contains(A), "rename keeps saved geometry");
        Invoke("Edit Studio");
        await Until(() => All<CheckBox>(ui).Count() == 5);
        Invoke("Refresh");
        await Until(() => All<Button>(ui).Any(b => b.IsEnabled && AutomationProperties.GetName(b) == "Save"));
        Invoke("Save");
        Check(store.Load().First().Windows.Single(w => w.Name == A.Name).Bounds == B.Bounds, "refresh updates geometry");
        Invoke("Restore Studio");
        await Until(() => All<TextBlock>(ui).Any(t => t.Text == "Workspace restored"));
        Check(true, "restore through the interface with simulated apps");
        Invoke("Done");
        app.ThemeMode = ThemeMode.Dark;
        await Capture("dark");
        app.ThemeMode = ThemeMode.Light;
        ui.Width = 570;
        await Capture("light");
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
            File.WriteAllText(signal, Environment.ProcessId.ToString());
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
            timer.Tick += (_, _) => test.Close();
            timer.Start();
            return app.Run();
        }
        app.Startup += async (_, _) =>
        {
            var root = Directory.CreateTempSubdirectory("WorkspaceTests-");
            int result = 0;
            try
            {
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
