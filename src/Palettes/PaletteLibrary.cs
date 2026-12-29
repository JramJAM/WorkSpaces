// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace Jam;

internal static class AppearanceTransition
{
    internal const int DurationMs = 200;
}

// A read-only view over a validated local copy, never an editable theme draft.
internal sealed class AppPalette(JsonObject theme)
{
    internal string Id { get; } = theme["id"]!.GetValue<string>();
    internal string? PairedThemeId { get; } = theme["pairedThemeId"]?.GetValue<string>();
    internal string Name { get; } = theme["name"]!.GetValue<string>();
    internal string Description { get; } = theme["description"]?.GetValue<string>() ?? "";
    internal bool Dark { get; } = theme["appearance"]!.GetValue<string>() == "dark";
    internal string Mode => Dark ? "Dark" : "Light";
    internal double ScrimOpacity { get; } = double.Parse(theme["scrimOpacity"]?.ToString() ??
        ThemeFields.DefaultOpacity, CultureInfo.InvariantCulture);
    internal string Swatch(string key) => theme["swatches"]![key]!.GetValue<string>();
    internal string Color(string role) => Swatch(theme["roles"]![role]!.GetValue<string>());
}

// Each open picker owns these previews. Only selecting a card changes the library.
internal sealed class PalettePreview(AppPalette current, AppPalette? alternate, int libraryIndex)
{
    private bool? appDark;
    private int LibraryIndex { get; } = libraryIndex;
    internal AppPalette Current => current;
    internal AppPalette? Alternate => alternate;
    internal bool ChangesName => alternate != null && current.Name != alternate.Name;
    internal string ToggleHelp => alternate == null ? "" :
        $"Preview {alternate.Name} ({alternate.Mode}). Select the card to apply it.";

    internal void Toggle()
    {
        if (alternate != null) (current, alternate) = (alternate, current);
    }

    // Repeated notifications in the same mode must leave a manual preview alone.
    internal bool FollowMode(bool dark)
    {
        if (appDark == dark) return false;
        appDark = dark;
        if (alternate == null || current.Dark == dark) return false;
        Toggle();
        return true;
    }

    internal bool HasOverride(bool dark) => appDark == dark && alternate != null && current.Dark != dark;

    // The System Default card has no preview. Equal names keep their library
    // order even after switching between partners with different names.
    internal static int Compare(PalettePreview? left, PalettePreview? right)
    {
        if (left == right) return 0;
        if (left == null) return -1;
        if (right == null) return 1;
        int byName = StringComparer.CurrentCultureIgnoreCase.Compare(left.Current.Name, right.Current.Name);
        return byName != 0 ? byName : left.LibraryIndex.CompareTo(right.LibraryIndex);
    }
}

internal enum AppAppearance { System, Light, Dark }

internal sealed partial class PaletteLibrary
{
    internal const string DefaultName = "JAM Themes";
    internal static string DefaultPath => Path.Combine(AppContext.BaseDirectory,
        OperatingSystem.IsWindows() ? "app" : "", "assets", DefaultName + ".json");

    // This versioned profile is the migration boundary. Never open, replace or
    // merge a previous WorkSpaces library, even if a legacy ID matches a default.
    private readonly string folder;
    internal string PalettePath => Path.Combine(folder, "color-themes.json");
    private string PreferencePath => Path.Combine(folder, "appearance.dat");
    private JsonObject document = new() { ["themes"] = new JsonArray() };
    private byte[]? original;
    private string? unavailable, preferenceWarning, defaultsWarning;
    internal IReadOnlyList<AppPalette> Themes { get; private set; } = [];
    internal AppPalette? Selected { get; private set; }
    internal AppAppearance Mode { get; private set; }
    internal string? Warning => unavailable ?? preferenceWarning ?? defaultsWarning;
    internal string CurrentName => Selected?.Name ?? Mode switch
    {
        AppAppearance.Light => "Light mode",
        AppAppearance.Dark => "Dark mode",
        _ => "System Default"
    };
    // Capture the current display before Changed restyles any windows.
    // Library-only changes (such as imports) should not start a transition.
    internal event Action? AppearanceChanging;
    internal event Action? Changed;

    internal PaletteLibrary(string profile)
    {
        folder = Path.Combine(profile, "palettes-v1");
        try
        {
            FileAccessPolicy.RejectLink(folder);
            document = ThemeFile.Read(PalettePath, out original);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { }
        catch (Exception ex) when (FileError(ex))
        {
            unavailable = "Cannot read saved color themes. Check palettes-v1/color-themes.json and restart.";
        }
        if (unavailable == null)
        {
            try { LoadDefaults(); }
            catch (Exception ex) when (FileError(ex))
            {
                defaultsWarning = $"Cannot load {DefaultName}.json. Check the app's assets folder.";
            }
        }
        Refresh();
        if (original == null && Warning == null)
        {
            try
            {
                if (OperatingSystem.IsWindows()) Directory.CreateDirectory(folder);
                else Directory.CreateDirectory(folder, FileAccessPolicy.PrivateFile | UnixFileMode.UserExecute);
                original = ThemeFile.Save(PalettePath, document, null);
            }
            catch (Exception ex) when (FileError(ex))
            {
                unavailable = "Cannot create the color theme library. Check your settings folder and restart.";
            }
            // Keep ordinary light/dark preferences. No old custom ID is active.
            string? legacy = ReadPreference(Path.Combine(profile, "appearance.txt"));
            Mode = legacy switch { "light" => AppAppearance.Light, "dark" => AppAppearance.Dark, _ => AppAppearance.System };
            if (Mode != AppAppearance.System) Remember();
            return;
        }

        if (unavailable != null) return;
        var choice = ReadPreference(PreferencePath);
        switch (choice)
        {
            case null or "System": break;
            case "Light": Mode = AppAppearance.Light; break;
            case "Dark": Mode = AppAppearance.Dark; break;
            default:
                if (choice.StartsWith("theme:", StringComparison.Ordinal)) Selected = Find(choice[6..]);
                if (Selected == null) preferenceWarning = "The selected color theme is unavailable. Using System Default.";
                break;
        }
    }

    private string? ReadPreference(string path)
    {
        try
        {
            FileAccessPolicy.RejectLink(path);
            using var input = File.OpenRead(path);
            if (input.Length > ThemeFile.MaxBytes) throw new InvalidDataException();
            using var reader = new StreamReader(input);
            return reader.ReadToEnd().Trim();
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { }
        catch (Exception ex) when (FileError(ex))
        {
            preferenceWarning = "Cannot read the saved appearance. Using System Default.";
        }
        return null;
    }

    private void Remember()
    {
        string temp = Path.Combine(folder, Path.GetRandomFileName());
        bool created = false;
        try
        {
            FileAccessPolicy.RejectLink(folder);
            FileAccessPolicy.RejectLink(PreferencePath);
            using (var output = FileAccessPolicy.CreateTemporary(temp))
            {
                created = true;
                using var writer = new StreamWriter(output);
                writer.Write(Selected == null ? Mode.ToString() : "theme:" + Selected.Id);
            }
            File.Move(temp, PreferencePath, overwrite: true);
            created = false;
            preferenceWarning = null;
        }
        catch (Exception ex) when (FileError(ex))
        {
            preferenceWarning = "Could not remember the appearance. It applies only to this session.";
        }
        finally
        {
            if (created)
                try { File.Delete(temp); }
                catch (Exception ex) when (FileError(ex)) { }
        }
    }

    // Remember every offered ID so removals persist, even for a cleared library.
    // A future bundle can add new IDs without replacing user copies or metadata.
    private void LoadDefaults()
    {
        var bundled = ThemeFile.Read(DefaultPath, out _)["themes"]!.AsArray();
        var installed = document["themes"]!.AsArray();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (document["jamDefaultThemes"] is JsonArray previous)
            foreach (var id in previous.OfType<JsonValue>())
                if (id.TryGetValue<string>(out var value)) seen.Add(value);
        var ids = installed.Select(t => t!["id"]!.ToString()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var theme in bundled)
        {
            string id = theme!["id"]!.ToString();
            if (seen.Add(id) && !ids.Contains(id)) installed.Add(theme.DeepClone());
        }
        document["jamDefaultThemes"] = new JsonArray(seen.Order(StringComparer.OrdinalIgnoreCase)
            .Select(id => JsonValue.Create(id)).ToArray());
    }

    private static bool FileError(Exception ex) => ex is IOException or InvalidDataException or
        UnauthorizedAccessException or ArgumentException or NotSupportedException or JsonException;

    private void Refresh()
    {
        var active = Selected?.Id;
        Themes = document["themes"]!.AsArray().Select(node => new AppPalette(node!.AsObject())).ToArray();
        Selected = active == null ? null : Find(active);
    }

    private AppPalette? Find(string id) => Themes.FirstOrDefault(theme =>
        string.Equals(theme.Id, id, StringComparison.OrdinalIgnoreCase));

    internal string SelectionLabel => Selected is { } active && Partner != null
        ? $"{active.Name} ({active.Mode})" : CurrentName;

    internal IReadOnlyList<PalettePreview> CreatePreviews(bool dark, IEnumerable<PalettePreview?>? previous = null)
    {
        // Keep manual previews when adding or removing unrelated themes in this picker.
        var overrides = previous?.OfType<PalettePreview>().Where(p => p.HasOverride(dark))
            .Select(p => p.Current.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var cards = new List<PalettePreview>();
        foreach (var (first, partner) in ThemeLinks.Groups(document["themes"]!.AsArray()))
        {
            var card = new PalettePreview(Themes[first], partner is int i ? Themes[i] : null, first);
            card.FollowMode(dark);
            if (card.Alternate != null && overrides?.Contains(card.Alternate.Id) == true) card.Toggle();
            cards.Add(card);
        }
        cards.Sort(PalettePreview.Compare);
        return cards;
    }

    private AppPalette? Partner => PairedWith(Selected);
    internal bool HasPair(string id) => PairedWith(Find(id)) != null;

    private AppPalette? PairedWith(AppPalette? current)
    {
        if (current?.PairedThemeId is not string id ||
            Find(id) is not { } other || other.Dark == current.Dark) return null;
        return ThemeLinks.Same(other.PairedThemeId, current.Id) ? other : null;
    }

    internal void ToggleAppearance(bool dark, bool reset)
    {
        if (reset) Switch(AppAppearance.System);
        else if (Partner is { } other) Choose(other, AppAppearance.System);
        else Switch(dark ? AppAppearance.Light : AppAppearance.Dark);
    }

    internal string ToggleHelp(bool dark)
    {
        string target = Partner is { } partner ? $"{partner.Name} ({partner.Mode})" : dark ? "light mode" : "dark mode";
        return $"Click to switch to {target}. Right-click or Shift-click to restore System Default.";
    }

    internal void Switch(AppAppearance mode) => Choose(null, mode);

    internal void Select(string id)
    {
        if (Find(id) is AppPalette palette) Choose(palette, AppAppearance.System);
    }

    private void Choose(AppPalette? selected, AppAppearance mode, bool replaced = false)
    {
        bool changed = replaced || Selected != selected || Mode != mode;
        Selected = selected;
        Mode = mode;
        Remember();
        if (changed) AppearanceChanging?.Invoke();
        Changed?.Invoke();
    }

    // Import just the theme records. Collection-level metadata belongs to the
    // source collection, and must not conflict across independent sources.
    private static List<JsonNode> ReadImport(string[] paths)
    {
        // Preserve WorkSpaces' multi-file selection. Validate the entire batch
        // before changing the library, including the combined size limit.
        var result = new List<JsonNode>();
        long total = 0;
        foreach (string path in paths)
        {
            var incoming = ThemeFile.Read(path, out var bytes, allowSingle: true);
            total += bytes.Length;
            if (total > ThemeFile.MaxBytes) throw new InvalidDataException("Choose up to 16 MiB of themes at once.");
            result.AddRange(incoming["themes"]!.AsArray().OfType<JsonNode>());
        }
        return result;
    }

    internal string Import(params string[] paths)
    {
        try { return Add(ReadImport(paths)); }
        catch (Exception ex) when (FileError(ex)) { return $"Could not add themes. {ex.Message}"; }
    }

    internal async Task<string> ImportAsync(params string[] paths)
    {
        try { return Add(await Task.Run(() => ReadImport(paths))); }
        catch (Exception ex) when (FileError(ex)) { return $"Could not add themes. {ex.Message}"; }
    }

    private string Add(List<JsonNode> incoming)
    {
        if (unavailable != null) return unavailable;
        if (incoming.Count == 0) return "This collection has no themes.";
        var next = document.DeepClone().AsObject();
        var items = next["themes"]!.AsArray();
        var known = Themes.Select(x => x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var item in incoming)
            if (known.Add(item["id"]!.GetValue<string>())) items.Add(item.DeepClone());
        int added = items.Count - Themes.Count;
        int skipped = incoming.Count - added;
        if (added == 0) return $"Skipped {skipped}. All theme IDs are already in your library.";
        Save(next);
        Changed?.Invoke();
        return (added == 1 ? "Added 1 theme." : $"Added {added} themes.") +
            (skipped == 0 ? "" : $" Skipped {skipped} existing {(skipped == 1 ? "ID" : "IDs")}.");
    }

    internal string Remove(string id)
    {
        if (unavailable != null) return unavailable;
        var match = Find(id);
        if (match == null) return "Choose a theme in your library.";
        bool active = match == Selected;
        var next = document.DeepClone().AsObject();
        next["themes"]!.AsArray().RemoveAt(Themes.TakeWhile(x => x != match).Count());
        try { Save(next); }
        catch (Exception ex) when (FileError(ex)) { return $"Could not remove theme. {ex.Message}"; }
        if (active) Choose(null, AppAppearance.System, replaced: true);
        else Changed?.Invoke();
        return active ? "Theme removed. System Default selected." : "Theme removed.";
    }

    private void Save(JsonObject next)
    {
        FileAccessPolicy.RejectLink(folder);
        original = ThemeFile.Save(PalettePath, next, original);
        document = next;
        Refresh();
    }
}
