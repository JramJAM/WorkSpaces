// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Jam;

static partial class Program
{
    static JsonArray ReadThemes(string file)
    {
        var collection = ThemeFile.Read(file, out var bytes);
        using var doc = JsonDocument.Parse(bytes);
        var source = doc.RootElement.EnumerateObject().Single(p => p.Name == "Source");
        if (source.Value.GetString() != "https://github.com/JramJAM") throw new Exception("Missing collection source");
        return collection["themes"]!.AsArray();
    }

    // All tests that edit defaults use disposable files, never the packaged asset.
    static JsonObject SampleTheme(string id, string name, bool dark = false, string? partner = null)
    {
        var roles = new JsonObject();
        for (int i = 0; i < ThemeFile.Roles.Count; i++)
            roles[ThemeFile.Roles[i]] = ThemeFile.Swatches[i % ThemeFile.Swatches.Count];
        var theme = new JsonObject
        {
            ["id"] = id, ["name"] = name, ["appearance"] = dark ? "dark" : "light",
            ["swatches"] = new JsonObject
            {
                ["s1"] = dark ? "#012345" : "#F0E1D2", ["s2"] = "#112233", ["s3"] = "#7799AA",
                ["s4"] = "#CCBBAA", ["s5"] = "#FFEEDD"
            },
            ["roles"] = roles
        };
        if (partner != null) theme["pairedThemeId"] = partner;
        return theme;
    }

    static void WriteCollection(string path, params JsonObject[] themes)
    {
        var items = new JsonArray(themes.Select(t => t.DeepClone()).ToArray());
        File.WriteAllText(path, new JsonObject { ["themes"] = items }.ToJsonString());
    }

    static void Preferences(string directory)
    {
        Directory.CreateDirectory(directory);
        string jam = Path.Combine(directory, "JAM Themes.json");
        WriteCollection(jam, SampleTheme("sky", "Sky", false, "night"), SampleTheme("night", "Sky", true, "sky"),
            SampleTheme("air", "Air", false, "mist"), SampleTheme("mist", "Air", true, "air"));
        PaletteLibrary Open() => new(directory, jam);
        var library = Open();
        var cards = library.CreatePreviews(false);
        Check(library.Warning == null && library.Mode == AppAppearance.System && library.Selected == null &&
            cards.All(c => !c.Current.Dark && c.Alternate?.Dark == true) &&
            cards.Select(c => c.Current.Name).SequenceEqual(["Air", "Sky"]) && !File.Exists(library.PalettePath),
            "fresh defaults appear in alphabetical pairs without creating personal themes");
        Check(ThemeFile.Roles.Count == 40 && library.Themes.All(theme =>
            ThemeFile.Roles.All(role => ThemeFile.Swatches.Select(theme.Swatch).Contains(theme.Color(role)))),
            "all 40 roles resolve through five swatches");
        int transitions = 0;
        library.AppearanceChanging += () => transitions++;
        var sky = cards.Single(c => c.Current.Name == "Sky");
        sky.Toggle();
        Check(!sky.FollowMode(false) && sky.Current.Dark && library.Selected == null && transitions == 0 &&
            library.CreatePreviews(false, cards).Single(c => c.Current.Dark).Current == sky.Current &&
            library.CreatePreviews(false).All(c => !c.Current.Dark), "preview is local to the open picker");
        library.Select(sky.Current.Id);
        library.Select(sky.Current.Id);
        Check(transitions == 1 && AppearanceTransition.DurationMs == 200 &&
            Open().Selected?.Id == sky.Current.Id, "apply once and reopen Sky Dark");
        library.ToggleAppearance(true, false);
        Check(transitions == 2 && library.Selected == sky.Alternate && library.SelectionLabel == "Sky (Light)",
            "toolbar switches to the linked partner");
        library.ToggleAppearance(false, true);
        Check(library.Selected == null && Open().Mode == AppAppearance.System, "reset restores System Default");
        File.Delete(jam);
        foreach (bool dark in new[] { false, true })
        {
            library.ToggleAppearance(dark, false);
            Check(Open().Mode == (dark ? AppAppearance.Light : AppAppearance.Dark),
                "manual mode stays explicit without either collection");
        }
        var preference = Path.Combine(directory, "palettes-v1", "appearance.dat");
        File.WriteAllText(preference, "theme:missing");
        Check(Open() is { Mode: AppAppearance.System, Selected: null, Warning: not null } &&
            File.ReadAllText(preference) == "theme:missing", "missing selection falls back without rewriting settings");
    }

    static void ThemeFiles(string folder)
    {
        string In(string name) => Directory.CreateDirectory(Path.Combine(folder, name)).FullName;
        IndependentCollections(In("collections"));
        PaletteConflicts(In("conflicts"));
        PaletteExports(In("exports"));

        string links = In("links");
        string jam = Path.Combine(links, "JAM Themes.json");
        WriteCollection(jam, SampleTheme("one", "One"), SampleTheme("two", "Two", true, "one"),
            SampleTheme("three", "Three", false, "four"), SampleTheme("four", "Four", false, "three"),
            SampleTheme("light", "Orange", false, "dark"), SampleTheme("dark", "Zinnia", true, "light"));
        var library = new PaletteLibrary(links, jam);
        var previews = library.CreatePreviews(false);
        var orange = previews.Single(p => p.Current.Name == "Orange");
        orange.Toggle();
        Check(previews.Count(p => p.Alternate == null) == 4 && !library.HasPair("two") &&
            !library.HasPair("four") && library.CreatePreviews(false, previews).Last().Current.Name == "Zinnia",
            "one-way and same-mode links stay separate, renamed previews sort by the visible name");
        library.ExportSeparate(orange.Current.Id, links);
        Check(File.Exists(Path.Combine(links, "Orange.json")) && File.Exists(Path.Combine(links, "Zinnia.json")),
            "partners with different names keep both names in separate exports");
    }

    static void IndependentCollections(string folder)
    {
        string At(string file) => Path.Combine(folder, file);
        var jam = At("JAM Themes.json");
        var personal = At("User Themes.json");
        PaletteLibrary Open() => new(folder, jam);
        Directory.CreateDirectory(At("palettes-v1"));
        WriteCollection(At("palettes-v1/color-themes.json"), SampleTheme("d0", "Old override"), SampleTheme("old", "Old"));
        WriteCollection(At("themes.json"), SampleTheme("old", "Other old"));
        File.WriteAllText(At("appearance.txt"), "dark");
        File.WriteAllText(At("workspaces.json"), "untouched");
        var old = Directory.GetFiles(folder, "*", SearchOption.AllDirectories).ToDictionary(p => p, File.ReadAllBytes);
        WriteCollection(jam, Enumerable.Range(0, 10).Select(i => SampleTheme($"d{i}", $"Default {i}")).ToArray());
        var original = File.ReadAllBytes(jam);
        var library = Open();
        Check(library.PalettePath == personal && library.Themes.Count == 10 && library.CurrentName == "System Default" &&
            library.Themes.Single(t => t.Id == "d0").Name == "Default 0" && library.Import(jam).Contains("Skipped 10") &&
            !File.Exists(personal), "legacy libraries stay inactive and unchanged defaults are never copied");
        File.WriteAllText(At("add.json"), "{");
        Check(library.Import(At("add.json")).StartsWith("Could not add") && !File.Exists(personal),
            "a failed first import creates no file");
        WriteCollection(At("add.json"), SampleTheme("a", "Amber"), SampleTheme("b", "Default 1"), SampleTheme("c", "Sun"));
        Check(library.Import(At("add.json")).Contains("Added 3") && ReadThemes(personal).Count == 3 &&
            library.Themes.Count == 13 && original.SequenceEqual(File.ReadAllBytes(jam)) &&
            library.CreatePreviews(false).Select(p => p.Current.Name).SequenceEqual(
                library.Themes.Select(t => t.Name).Order(StringComparer.CurrentCultureIgnoreCase)),
            "ten defaults and three personal themes sort together including equal names");
        library.Select("a");
        var saved = File.ReadAllBytes(personal);
        library.Remove("d0");
        library.Remove("D1");
        Check(ReadThemes(jam).Count == 8 && Open().Themes.Count == 11 &&
            !Open().Themes.Any(t => t.Id is "d0" or "d1") && saved.SequenceEqual(File.ReadAllBytes(personal)),
            "deleting two defaults edits JAM only and persists across restarts");
        WriteCollection(jam, Enumerable.Range(0, 4).Select(i => SampleTheme($"n{i}", $"New {i}")).ToArray());
        library.Reload();
        Check(library.Themes.Count == 7 && library.Themes.Count(t => t.Id.StartsWith('n')) == 4 &&
            library.Selected?.Id == "a" && Open().Selected?.Id == "a", "swapping in four new defaults leaves seven themes");
        File.WriteAllBytes(jam, original);
        library.Reload();
        Check(library.Themes.Count == 13 && library.Themes.Any(t => t.Id == "d0") &&
            library.Themes.Any(t => t.Id == "d1") && saved.SequenceEqual(File.ReadAllBytes(personal)),
            "restoring JAM brings back deleted defaults with no removal history");
        foreach (string? content in new[] { null, "{", "{\"themes\":[]}" })
        {
            if (content == null) File.Delete(jam);
            else File.WriteAllText(jam, content);
            library.Reload();
            Check(library.Themes.Count == 3 && library.Selected?.Id == "a" && Open().Selected?.Id == "a" &&
                (content == null ? !File.Exists(jam) : File.ReadAllText(jam) == content),
                "personal themes and selection survive absent, damaged or empty JAM");
        }
        File.Delete(jam);
        File.Delete(personal);
        library.Reload();
        Check(library.Themes.Count == 0 && library.Selected == null && library.Mode == AppAppearance.System &&
            library.Import(At("add.json")).Contains("Added 3") && !File.Exists(jam),
            "both files may be absent and importing then creates only the personal file");
        File.WriteAllText(personal, "{");
        File.WriteAllBytes(jam, original);
        library = Open();
        library.Import(At("add.json"));
        library.Remove("d0");
        Check(library.Warning != null && ReadThemes(jam).Count == 9 && File.ReadAllText(personal) == "{",
            "damaged personal file is protected without blocking edits to defaults");
        library.Select("d1");
        var renamed = SampleTheme("d1", "Renamed");
        renamed["swatches"]!["s1"] = "#121212";
        WriteCollection(jam, renamed);
        library.Reload();
        Check(library.Selected?.Name == "Renamed" && library.Selected.Swatch("s1") == "#121212",
            "reopening picks up name and color changes for an active default");
        library.Remove("d1");
        Check(ReadThemes(jam).Count == 0 && Open() is { Selected: null, Mode: AppAppearance.System } &&
            old.All(item => item.Value.SequenceEqual(File.ReadAllBytes(item.Key))),
            "clearing defaults writes an empty collection, resets selection and preserves old data");
    }

    static void PaletteConflicts(string folder)
    {
        string At(string file) => Path.Combine(folder, file);
        string jam = At("JAM Themes.json");
        WriteCollection(jam, SampleTheme("base", "Default"));
        var original = File.ReadAllBytes(jam);
        var first = new PaletteLibrary(folder, jam);
        var second = new PaletteLibrary(folder, jam);
        var personal = first.PalettePath;
        WriteCollection(At("mine.json"), SampleTheme("BASE", "Personal"));
        WriteCollection(At("new.json"), SampleTheme("other", "Other"));
        first.Select("base");
        first.Import(At("mine.json"));
        var saved = File.ReadAllBytes(personal);
        Check(first.Selected?.Name == "Personal" && first.Themes.Count == 1 && first.Import(At("mine.json")).Contains("Skipped 1"),
            "different personal version overrides default by case-insensitive ID");
        second.Remove("base");
        second.Import(At("new.json"));
        Check(original.SequenceEqual(File.ReadAllBytes(jam)) && saved.SequenceEqual(File.ReadAllBytes(personal)),
            "stale window cannot delete a newly shadowed default or overwrite a new personal file");
        second.Reload();
        first.Remove("base");
        second.Import(At("new.json"));
        Check(ReadThemes(personal).Count == 0 && first.Themes.Single().Name == "Default" &&
            original.SequenceEqual(File.ReadAllBytes(jam)), "deleting an override reveals default and rejects stale updates");
        WriteCollection(jam, SampleTheme("base", "Replacement"));
        var replaced = File.ReadAllBytes(jam);
        first.Remove("base");
        Check(replaced.SequenceEqual(File.ReadAllBytes(jam)), "stale default deletion is rejected");
        first.Reload();
        foreach (var file in new[] { jam, personal })
        {
            var before = File.ReadAllBytes(file);
            var attributes = File.GetAttributes(file);
            try
            {
                File.SetAttributes(file, attributes | FileAttributes.ReadOnly);
                if (file == jam) first.Remove("base");
                else first.Import(At("new.json"));
                Check(before.SequenceEqual(File.ReadAllBytes(file)) && first.Themes.Single().Name == "Replacement",
                    "read-only owner remains unchanged on disk and in memory");
            }
            finally { File.SetAttributes(file, attributes); }
        }

        WriteCollection(jam, SampleTheme("one", "One"), SampleTheme("two", "Two"));
        first.Reload();
        second.Reload();
        Parallel.Invoke(() => first.Remove("one"), () => second.Remove("two"));
        Check(ReadThemes(jam).Count == 1 && first.Themes.Count + second.Themes.Count == 3,
            "simultaneous windows cannot both publish edits to the same snapshot");
    }

    static void PaletteExports(string folder)
    {
        string At(string file) => Path.Combine(folder, file);
        var jam = At("JAM Themes.json");
        File.WriteAllText(jam, "{");
        var library = new PaletteLibrary(folder, jam);
        var imported = SampleTheme("test-one", "Night garden", false, "TEST-two");
        imported["schemaVersion"] = 2;
        imported["sourceOrder"] = 3;
        imported["description"] = "";
        imported["treatments"] = new JsonObject { ["scrimOpacity"] = 0, ["hover"] = "unused", ["extra"] = 42 };
        File.WriteAllText(At("one.json"), imported.ToJsonString(), Encoding.UTF8);
        byte[] input = File.ReadAllBytes(At("one.json"));
        int transitions = 0;
        library.AppearanceChanging += () => transitions++;
        Check(library.Import(At("one.json")).Contains("Added 1") && transitions == 0 && File.ReadAllText(jam) == "{" &&
            !library.HasPair("test-one") && library.Themes.Single().ScrimOpacity == 0,
            "single theme with BOM, legacy dimming and missing partner imports despite damaged JAM");
        library.Select("TEST-ONE");
        library.ToggleAppearance(false, false);
        Check(library.Selected == null && library.Mode == AppAppearance.Dark, "unpaired toggle uses manual mode");

        var local = ThemeFile.Read(library.PalettePath, out var before);
        local["extra"] = new JsonObject { ["Source"] = "keep" };
        ThemeFile.Save(library.PalettePath, local, before);
        var other = SampleTheme("test-two", "Night garden", true, "Test-one");
        File.WriteAllText(jam, new JsonObject { ["catalog"] = "preserve", ["themes"] = new JsonArray(other) }.ToJsonString());
        var duplicate = imported.DeepClone().AsObject();
        duplicate["id"] = "TEST-ONE";
        WriteCollection(At("more.json"), duplicate, SampleTheme("third", "Third"));
        library.Reload();
        Check(library.Import(At("more.json")).Contains("Skipped 1") && library.HasPair("test-two") &&
            library.Import(At("more.json")).Contains("Skipped 2"), "cross-source partners link and duplicate IDs skip");
        library.Select("test-two");
        library = new PaletteLibrary(folder, jam);
        var saved = ReadThemes(library.PalettePath);
        Check(saved.Count == 2 && library.Selected?.Id == "test-two" && saved[0]!["id"]!.ToString() == "test-one" &&
            saved[0]!["schemaVersion"] == null && saved[0]!["sourceOrder"] == null && saved[0]!["description"] == null &&
            saved[0]!["treatments"]!["extra"]!.ToString() == "42" && saved[0]!["treatments"]!["hover"] == null &&
            input.SequenceEqual(File.ReadAllBytes(At("one.json"))),
            "second launch preserves additions, selection, normalized metadata and original input");

        library.ExportAll(At("all.json"));
        library.Export("test-two", At("single.json"), false);
        library.Export("test-two", At("pair.json"), true);
        var split = Directory.CreateDirectory(At("split")).FullName;
        var light = Path.Combine(split, "Night garden Light.json");
        var dark = Path.Combine(split, "Night garden Dark.json");
        File.WriteAllText(dark, "keep");
        try { library.ExportSeparate("test-two", split); throw new Exception("Overwrote a split export"); }
        catch (IOException) { }
        Check(!File.Exists(light) && File.ReadAllText(dark) == "keep", "split export preflights both names");
        File.Delete(dark);
        library.ExportSeparate("test-two", split);
        var pair = ReadThemes(At("pair.json"));
        var all = ReadThemes(At("all.json"));
        Check(all.Count == 3 && all.Any(t => JsonNode.DeepEquals(t, other)) &&
            saved.All(item => all.Any(t => JsonNode.DeepEquals(t, item))) && pair.Count == 2 &&
            JsonNode.DeepEquals(pair[0], saved[0]) && JsonNode.DeepEquals(pair[1], other) &&
            JsonNode.DeepEquals(ReadThemes(light).Single(), pair[0]) && JsonNode.DeepEquals(ReadThemes(dark).Single(), pair[1]) &&
            JsonNode.DeepEquals(ReadThemes(At("single.json")).Single(), pair[1]),
            "all four export routes preserve Source, cross-source links and light-first pairs");
        foreach (var path in new[] { light, dark, At("pair.json"), At("single.json"), At("all.json") })
        {
            var doc = ThemeFile.Read(path, out _);
            Check((doc["extra"]?["Source"]?.ToString() == "keep") == (path != dark && path != At("single.json")) &&
                (doc["catalog"]?.ToString() == "preserve") == (path != light), "export metadata follows the owning files");
        }
        foreach (var path in new[] { library.PalettePath, jam, At("themes.json"), At("workspaces.json") })
        {
            try { library.ExportAll(path); throw new Exception("Overwrote protected data"); }
            catch (IOException) { }
        }
        library.Remove("test-two");
        Check(ThemeFile.Read(jam, out _)["catalog"]!.ToString() == "preserve" && ReadThemes(jam).Count == 0 &&
            new PaletteLibrary(folder, jam) is { Selected: null, Mode: AppAppearance.System },
            "removing selected default preserves collection metadata and resets selection");

        var batch = new PaletteLibrary(At("batch"), jam);
        File.WriteAllText(At("invalid.json"), "{");
        Check(batch.Import(light, At("invalid.json")).StartsWith("Could not add") && batch.Themes.Count == 0 &&
            batch.Import(dark, light, dark).Contains("Skipped 1") && batch.HasPair("Test-One"),
            "multi-file import validates before adding and rejoins separately exported variants in reverse order");

        var original = File.ReadAllBytes(library.PalettePath);
        foreach (var json in new[] { "{", "null", "{\"themes\":[],\"themes\":[]}",
            imported.ToJsonString().Replace("inputText", "missing"), imported.ToJsonString().Replace("#F0E1D2", "bad"),
            imported.ToJsonString().Replace("\"schemaVersion\":2", "\"schemaVersion\":3"),
            new JsonObject { ["themes"] = new JsonArray(imported.DeepClone(), duplicate.DeepClone()) }.ToJsonString() })
        {
            File.WriteAllText(At("invalid.json"), json);
            if (!library.Import(At("invalid.json")).StartsWith("Could not add")) throw new Exception("Invalid theme accepted");
        }
        Check(original.SequenceEqual(File.ReadAllBytes(library.PalettePath)), "invalid imports leave personal file intact");
    }
}
