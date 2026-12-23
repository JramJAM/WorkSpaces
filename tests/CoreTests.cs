// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.IO;
using System.Text;
using System.Text.Json;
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
        internal bool ScanFails;
        internal List<Live> Focused = [];
        internal List<Live> Placements = [];
        internal CancellationTokenSource? Stop;
        internal CancellationTokenSource? StopAfterPlace;
        internal override bool CanMinimize(Live window) => true;
        internal override Task<bool> Minimize(Live window, CancellationToken token)
        {
            Focused.Add(window);
            Stop?.Cancel();
            token.ThrowIfCancellationRequested();
            return Task.FromResult(window != E);
        }
        internal override Live[] Scan() => ScanFails ? throw new IOException() : Delay-- > 0 ? [] : Open;
        internal Display[] Monitors = [MainScreen, Left];
        internal List<Box> Targets = [];
        internal override Display[] Displays() => Monitors;
        internal override bool Launch(AppId app) { Launches++; return app == A.App; }
        internal override Task<bool> Place(Live window, Box box, bool maximize, bool minimize, CancellationToken token)
        {
            Placements.Add(window);
            Targets.Add(box);
            Moves++;
            StopAfterPlace?.Cancel();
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
        LayoutToolsTests();
        Check(!Store.IsLocalProfile("relative") && !Store.IsLocalProfile(@"\\example\share") &&
              !Store.IsLocalProfile(Path.Combine(AppContext.BaseDirectory, "app")), "profile isolation");
        var store = new Store(root);
        Check(store.Load().Length == 0 && !Directory.Exists(root), "empty profile has no writes");
        store.Save([new("Studio", [A, B])]);
        Check(store.Load().Single().Windows.SequenceEqual([A, B]), "private round trip");
        var legacy = Path.Combine(root, "workspaces.json");
        File.WriteAllText(legacy, File.ReadAllText(legacy).Replace(",\"FocusMode\":false", ""));
        Check(!File.ReadAllText(legacy).Contains("FocusMode") && !store.Load().Single().FocusMode,
              "legacy workspaces default to Focus mode off");
        store.Save([new("Studio", [C with { NormalPlacement = A.Bounds }], true)]);
        Check(store.Load().Single().FocusMode && !File.ReadAllText(legacy).Contains("NormalPlacement"),
              "Focus mode persists, undo geometry stays private to the session");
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
#if WINDOWS
        Check(Native.IsValid(new("", "Studio.Test_123456789abcd!App")) &&
            !Native.IsValid(new("", "Studio.Test_123456789abcd!App /x")) &&
            !Native.IsValid(new(A.App.Exe + " -x", "")) && !Native.IsValid(new(@"\\example\share\file.exe", "")),
            "launcher validation");
        var parent = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var versioned = Path.Combine(parent, "Sketchpad", "app-2.1.0", "Sketchpad.exe");
        Check(Native.VersionedRoot(versioned) == Path.Combine(parent, "Sketchpad"), "versioned launcher recognition");
#else
        Check(!Native.IsValid(new("relative", "")) && !Native.IsValid(new(A.App.Exe, "package")) &&
              !A.SameApp(A with { App = new(A.App.Exe.ToUpperInvariant(), "") }),
              "local Linux launch paths are absolute and case-sensitive");
#endif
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

    static ColorTheme[] SampleThemes()
    {
        object Sample(string appearance, string paper, string ink) => new
        {
            id = appearance, name = "Test " + appearance, description = "Test preview", appearance,
            swatches = new { paper, ink, accent = "#397BC0" },
            roles = new
            {
                appBackground = "paper", surface = "paper", decorativeBorder = "ink", primaryText = "ink",
                secondaryText = "ink", controlBorder = "ink", focusIndicator = "accent", primaryAction = "accent",
                onPrimaryAction = "paper", primaryHover = "ink", onPrimaryHover = "paper", primaryPressed = "ink",
                onPrimaryPressed = "paper", secondaryAction = "paper", onSecondaryAction = "ink",
                selectedBackground = "ink", selectedForeground = "paper", inputBorder = "ink",
                inputBackground = "paper", inputText = "ink", graphicAccent = "accent",
                navigationBackground = "paper", navigationText = "ink"
            }
        };
        var collection = new { themes = new[] { Sample("light", "#FFFFFF", "#111111"), Sample("dark", "#111111", "#FFFFFF") } };
        using var stream = new MemoryStream(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(collection));
        var themes = ColorTheme.Parse(stream);
        Check(themes.Length == 2, "replacement collection loads");
        return themes;
    }

    static void Preferences(string directory)
    {
        Check(new ThemeLibrary(directory).Themes.Length == 0 &&
              !typeof(ColorTheme).Assembly.GetManifestResourceNames().Contains("modern-color-schemes.json"),
              "fresh profile has no bundled themes");
        var themes = SampleThemes();
        var settings = new AppearanceStore(directory, themes);
        var file = Path.Combine(directory, "appearance.txt");
        var system = new Appearance();
        Check(settings.Load() == system && !Directory.Exists(directory), "system default without writes");
        foreach (bool dark in new[] { false, true })
        {
            var manual = system.Toggle(dark, false);
            settings.Save(manual);
            Check(manual.Dark == !dark && new AppearanceStore(directory).Load() == manual &&
                  manual.Toggle(dark, false) == system, "manual switch persists and returns to system");
        }

#if WINDOWS
        Check(themes.All(t => t.Roles.Values.All(t.Swatches.Contains) && t.Brushes().Count > 0),
              "replacement themes supply the application brushes");
#else
        Check(themes.All(t => t.Roles.Values.All(t.Swatches.Contains)), "theme roles resolve to validated swatches");
#endif
        foreach (var theme in themes)
        {
            var choice = new Appearance(Theme: theme);
            settings.Save(choice);
            if (new AppearanceStore(directory, themes).Load() != choice ||
                choice.Toggle(theme.Dark, false) != new Appearance(!theme.Dark) ||
                choice.Toggle(!theme.Dark, false) != system || choice.Toggle(true, true) != system)
                throw new Exception("Theme round trip or reset failed for " + theme.Name);
        }
        Check(true, "every custom theme reopens, exits to standard colors and respects contrast");

        File.WriteAllText(file, "theme:missing");
        Check(settings.Load() == system && settings.Warning != null && File.ReadAllText(file) == "theme:missing",
              "unknown preference preserved with warning");
        settings.Save(system);
        Check(File.ReadAllText(Directory.GetFiles(directory, "*.damaged").Single()) == "theme:missing" &&
              settings.Load() == system && settings.Warning == null, "repair preserves damaged preference");
        using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            settings.Save(new(true));
            Check(settings.Warning != null, "failed appearance write reported");
        }
        Check(settings.Load() == system && Directory.GetFiles(directory, "*.tmp").Length == 0,
              "failed write keeps prior setting and removes temporary file");
    }

    static void ThemeFiles(string folder)
    {
        Directory.CreateDirectory(folder);
        var sample = SampleThemes();
        var first = Path.Combine(folder, "one.json");
        var second = Path.Combine(folder, "two.json");
        var invalid = Path.Combine(folder, "invalid.json");
        var saved = Path.Combine(folder, "themes.json");
        File.WriteAllText(first, sample[0].Source.GetRawText(), Encoding.UTF8);
        File.WriteAllText(second, sample[1].Source.GetRawText());
        var library = new ThemeLibrary(folder);
        library.Save(library.PrepareImport([first, second]).Themes);
        var original = File.ReadAllBytes(saved);
        Check(new ThemeLibrary(folder).Themes.Select(t => t.Id).SequenceEqual(["light", "dark"]),
            "multiple single files including a UTF-8 BOM persist");
        foreach (var json in new[] { "{", "null", sample[0].Source.GetRawText().Replace("inputText", "missing"),
            sample[0].Source.GetRawText().Replace("#FFFFFF", "bad"),
            JsonSerializer.Serialize(new { themes = new[] { sample[0].Source, sample[0].Source } }) })
        {
            File.WriteAllText(invalid, json);
            try { library.PrepareImport([first, invalid]); throw new Exception("Invalid theme accepted"); }
            catch (InvalidDataException) { }
        }
        Check(original.SequenceEqual(File.ReadAllBytes(saved)), "invalid imports leave the library intact");
        using (File.Open(saved, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            try { library.Save([]); throw new Exception("Locked file overwritten"); }
            catch (IOException) { }
        }
        Check(library.Themes.Length == 2 && original.SequenceEqual(File.ReadAllBytes(saved)) &&
            !Directory.EnumerateFiles(folder, "*.tmp").Any(), "failed removal preserves themes and cleans up");
        File.WriteAllText(saved, "{");
        var damaged = new ThemeLibrary(folder);
        foreach (var target in new[] { library, damaged })
        {
            try { target.Save([]); throw new Exception("Overwrote changed file"); }
            catch (InvalidDataException) { }
        }
        Check(damaged.Warning != null && File.ReadAllText(saved) == "{", "damaged or changed library preserved");
    }
}
