// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.IO;
using System.Security.Cryptography;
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

    static void Preferences(string directory)
    {
        var library = new PaletteLibrary(directory);
        var bytes = File.ReadAllBytes(PaletteLibrary.DefaultPath);
        Check(Convert.ToHexString(SHA256.HashData(bytes)) ==
            "DF238752347D2EE49EBA945CB3367971075F4983D7BC2478371C96F78CB1CC0F", "canonical JAM Themes bytes");
        var cards = library.CreatePreviews(false);
        Check(library.Warning == null && library.Mode == AppAppearance.System && library.Selected == null &&
            cards.Count == 13 && cards.All(c => !c.Current.Dark && c.Alternate?.Dark == true) &&
            cards.Select(c => c.Current.Name).SequenceEqual(cards.Select(c => c.Current.Name)
                .Order(StringComparer.CurrentCultureIgnoreCase)) &&
            JsonNode.DeepEquals(ReadThemes(library.PalettePath), ReadThemes(PaletteLibrary.DefaultPath)),
            "fresh private collection has the 13 original pairs and preserves file order");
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
            new PaletteLibrary(directory).Selected?.Id == sky.Current.Id, "apply once and reopen Sky Dark");
        library.ToggleAppearance(true, false);
        Check(transitions == 2 && library.Selected == sky.Alternate && library.SelectionLabel == "Sky (Light)",
            "toolbar switches to the linked partner");
        library.ToggleAppearance(false, true);
        Check(library.Selected == null && new PaletteLibrary(directory).Mode == AppAppearance.System,
            "reset restores System Default");
        foreach (bool dark in new[] { false, true })
        {
            library.ToggleAppearance(dark, false);
            Check(new PaletteLibrary(directory).Mode == (dark ? AppAppearance.Light : AppAppearance.Dark),
                "manual mode stays explicit");
        }
        var preference = Path.Combine(directory, "palettes-v1", "appearance.dat");
        File.WriteAllText(preference, "theme:missing");
        Check(new PaletteLibrary(directory) is { Mode: AppAppearance.System, Selected: null, Warning: not null } &&
            File.ReadAllText(preference) == "theme:missing", "missing selection falls back without rewriting settings");

        var manual = Directory.CreateDirectory(Path.Combine(directory, "old")).FullName;
        File.WriteAllText(Path.Combine(manual, "appearance.txt"), "dark");
        var upgraded = new PaletteLibrary(manual);
        Check(upgraded.Mode == AppAppearance.Dark, "ordinary dark preference retained on upgrade");
        upgraded.Switch(AppAppearance.System);
        Check(new PaletteLibrary(manual).Mode == AppAppearance.System, "legacy preference only read once");
    }

    static void ThemeFiles(string folder)
    {
        Directory.CreateDirectory(folder);
        string At(string file) => Path.Combine(folder, file);
        var bundle = ReadThemes(PaletteLibrary.DefaultPath);
        var prior = bundle[0]!.DeepClone();
        prior["name"] = "Former default";
        File.WriteAllText(At("themes.json"), new JsonObject { ["themes"] = new JsonArray(prior) }.ToJsonString());
        File.WriteAllText(At("appearance.txt"), "theme:" + prior["id"]);
        File.WriteAllText(At("workspaces.json"), "untouched");
        var old = Directory.GetFiles(folder).ToDictionary(path => path, File.ReadAllBytes);
        var library = new PaletteLibrary(folder);
        Check(JsonNode.DeepEquals(ReadThemes(library.PalettePath), bundle) && library.Selected == null &&
            library.Mode == AppAppearance.System, "legacy collection and even a colliding ID replaced exactly once");

        var brokenLinks = bundle.DeepClone().AsArray();
        brokenLinks[0]!.AsObject().Remove("pairedThemeId");
        brokenLinks[3]!["appearance"] = "light";
        brokenLinks[5]!["name"] = "Zinnia";
        var links = new PaletteLibrary(At("links"));
        var custom = ThemeFile.Read(links.PalettePath, out var expected);
        custom["themes"] = brokenLinks;
        ThemeFile.Save(links.PalettePath, custom, expected);
        links = new PaletteLibrary(At("links"));
        var previews = links.CreatePreviews(false);
        var orange = previews.Single(p => p.Current.Name == "Orange");
        orange.Toggle();
        Check(previews.Count(p => p.Alternate == null) == 4 && !links.HasPair(links.Themes[1].Id) &&
            !links.HasPair(links.Themes[3].Id) && links.CreatePreviews(false, previews).Last().Current.Name == "Zinnia",
            "one-way and same-mode links stay separate, renamed previews sort by the visible name");
        links.ExportSeparate(orange.Current.Id, At("links"));
        Check(File.Exists(At("links/Orange.json")) && File.Exists(At("links/Zinnia.json")),
            "partners with different names keep both names in separate exports");

        var local = ThemeFile.Read(library.PalettePath, out var before);
        local["extra"] = new JsonObject { ["Source"] = "keep" };
        ThemeFile.Save(library.PalettePath, local, before);
        library = new PaletteLibrary(folder);
        var imported = bundle[0]!.DeepClone().AsObject();
        imported["id"] = "test-one";
        imported["name"] = "Night garden";
        imported["pairedThemeId"] = "TEST-two";
        imported["schemaVersion"] = 2;
        imported["sourceOrder"] = 3;
        imported["description"] = "";
        imported.Remove("scrimOpacity");
        imported["treatments"] = new JsonObject { ["scrimOpacity"] = 0, ["hover"] = "unused", ["extra"] = 42 };
        File.WriteAllText(At("one.json"), imported.ToJsonString(), Encoding.UTF8);
        byte[] input = File.ReadAllBytes(At("one.json"));
        int transitions = 0;
        library.AppearanceChanging += () => transitions++;
        Check(library.Import(At("one.json")).Contains("Added 1") && transitions == 0 &&
            !library.HasPair("test-one") && library.Themes.Last().ScrimOpacity == 0,
            "single theme with BOM, legacy dimming and missing partner");
        library.Select("TEST-ONE");
        library.ToggleAppearance(false, false);
        Check(library.Selected == null && library.Mode == AppAppearance.Dark, "unpaired toggle uses manual mode");

        var other = bundle[1]!.DeepClone();
        other["id"] = "test-two";
        other["name"] = "Night garden";
        other["pairedThemeId"] = "Test-one";
        var duplicate = imported.DeepClone();
        duplicate["id"] = "TEST-ONE";
        File.WriteAllText(At("more.json"), new JsonObject
        {
            ["Source"] = "ignore", ["schemaVersion"] = 2, ["extra"] = "other",
            ["themes"] = new JsonArray(duplicate, other)
        }.ToJsonString());
        Check(library.Import(At("more.json")).Contains("Skipped 1") && library.HasPair("test-two") &&
            library.Import(At("more.json")).Contains("Skipped 2"), "append in order and skip existing IDs ignoring case");
        library.Select("test-two");
        library.Remove(library.Themes[0].Id);
        library = new PaletteLibrary(folder);
        var saved = ReadThemes(library.PalettePath);
        Check(saved.Count == 27 && library.Selected?.Id == "test-two" &&
            saved[0]!["id"]!.ToString() == bundle[1]!["id"]!.ToString() &&
            saved[^2]!["id"]!.ToString() == "test-one" && saved[^2]!["schemaVersion"] == null &&
            saved[^2]!["sourceOrder"] == null && saved[^2]!["description"] == null &&
            saved[^2]!["treatments"]!["extra"]!.ToString() == "42" && saved[^2]!["treatments"]!["hover"] == null &&
            input.SequenceEqual(File.ReadAllBytes(At("one.json"))) &&
            old.All(item => item.Value.SequenceEqual(File.ReadAllBytes(item.Key))),
            "second launch preserves removal, additions, selection, metadata, original files and layouts");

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
        Check(JsonNode.DeepEquals(ReadThemes(At("all.json")), saved) && pair.Count == 2 &&
            pair[0]!["appearance"]!.ToString() == "light" && JsonNode.DeepEquals(ReadThemes(light).Single(), pair[0]) &&
            JsonNode.DeepEquals(ReadThemes(dark).Single(), pair[1]) &&
            JsonNode.DeepEquals(ReadThemes(At("single.json")).Single(), pair[1]) &&
            new[] { light, dark, At("pair.json"), At("single.json"), At("all.json") }.All(path =>
                ThemeFile.Read(path, out _)["extra"]!["Source"]!.ToString() == "keep"),
            "four export routes preserve source, links, light-first pairs and unrelated metadata");
        var recipient = new PaletteLibrary(At("recipient"));
        recipient.Import(dark);
        recipient.Import(light);
        Check(recipient.HasPair("test-two"), "split files rejoin in either order");
        library.Remove("test-two");
        Check(new PaletteLibrary(folder) is { Selected: null, Mode: AppAppearance.System },
            "removing the selected theme restores System Default");
        foreach (var path in new[] { library.PalettePath, PaletteLibrary.DefaultPath, At("themes.json"), At("workspaces.json") })
        {
            try { library.ExportAll(path); throw new Exception("Overwrote protected data"); }
            catch (IOException) { }
        }

        var batch = new PaletteLibrary(At("batch"));
        File.WriteAllText(At("invalid.json"), "{");
        Check(batch.Import(light, At("invalid.json")).StartsWith("Could not add") && batch.Themes.Count == 26 &&
            batch.Import(dark, light, dark).Contains("Skipped 1") && batch.HasPair("Test-One"),
            "multi-file import validates before adding and joins separately exported variants");

        var original = File.ReadAllBytes(library.PalettePath);
        foreach (var json in new[] { "{", "null", "{\"themes\":[],\"themes\":[]}",
            imported.ToJsonString().Replace("inputText", "missing"), imported.ToJsonString().Replace("#38272F", "bad"),
            imported.ToJsonString().Replace("\"schemaVersion\":2", "\"schemaVersion\":3"),
            new JsonObject { ["themes"] = new JsonArray(imported.DeepClone(), duplicate.DeepClone()) }.ToJsonString() })
        {
            File.WriteAllText(At("invalid.json"), json);
            if (!library.Import(At("invalid.json")).StartsWith("Could not add")) throw new Exception("Invalid theme accepted");
        }
        Check(original.SequenceEqual(File.ReadAllBytes(library.PalettePath)), "invalid imports leave library intact");
        File.WriteAllText(library.PalettePath, "{");
        library.Remove("test-one");
        var damaged = new PaletteLibrary(folder);
        damaged.Import(At("one.json"));
        Check(damaged.Warning != null && File.ReadAllText(library.PalettePath) == "{",
            "damaged or externally changed library preserved");
    }
}
