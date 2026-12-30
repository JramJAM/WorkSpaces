// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;

namespace Jam;

internal static class ThemeExports
{
    internal static bool CanUseName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 250 ||
            name.Any(c => c < ' ' || "<>:\"/\\|?*".Contains(c))) return false;
        if (!OperatingSystem.IsWindows() && Encoding.UTF8.GetByteCount(name) > 250) return false;

        // Windows also reserves device names followed by an extension.
        string stem = name.Split('.', 2)[0].TrimEnd(' ').ToUpperInvariant();
        if (stem is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$") return false;
        return !(stem.Length == 4 && (stem[..3] is "COM" or "LPT") && "123456789¹²³".Contains(stem[3]));
    }

    internal static string DefaultFileName(string name) => CanUseName(name) ? name + ".json" : "theme.json";
}

internal sealed partial class PaletteLibrary
{
    private JsonObject ExportDocument(params JsonNode[] themes)
    {
        var result = new JsonObject();
        var sources = themes.Length == 0 ? new[] { defaults, personal } :
            themes.Select(t => visible[t["id"]!.ToString()].Owner).Distinct().ToArray();
        foreach (var source in new[] { defaults, personal }.Where(sources.Contains))
            foreach (var (key, value) in source.Document)
                if (key != "themes") result[key] = value?.DeepClone();
        if (themes.Length == 0) themes = visible.Values.Select(item => item.Record).ToArray();
        result["themes"] = new JsonArray(themes.Select(t => t.DeepClone()).ToArray());
        return result;
    }

    private JsonNode[] Variants(string id, bool pair)
    {
        var current = Find(id) ?? throw new InvalidDataException("Choose a theme in your library.");
        JsonNode Record(AppPalette theme) => visible[theme.Id].Record;
        if (!pair) return [Record(current)];
        var other = PairedWith(current) ?? throw new InvalidDataException("Choose a linked light and dark theme.");
        return current.Dark ? [Record(other), Record(current)] : [Record(current), Record(other)];
    }

    internal void ExportAll(string path) => WriteExport(path, ExportDocument());

    internal void Export(string id, string path, bool pair) => WriteExport(path, ExportDocument(Variants(id, pair)));

    private void CheckDestination(string path)
    {
        FileAccessPolicy.RejectLink(path);
        if (FileAccessPolicy.SamePath(path, defaultPath) || FileAccessPolicy.SamePath(path, PalettePath) ||
            FileAccessPolicy.SamePath(path, PreferencePath) ||
            FileAccessPolicy.SamePath(path, Path.Combine(folder, "color-themes.json")) ||
            new[] { "appearance.txt", "themes.json", "workspaces.json", "workspaces.json.bak" }
                .Any(file => FileAccessPolicy.SamePath(path, Path.Combine(profile, file))))
            throw new IOException("Choose a file outside the app's settings and bundled themes.");
        if (Path.Exists(path)) throw new IOException($"{Path.GetFileName(path)} already exists. Choose a different name or folder.");
    }

    private void WriteExport(string path, JsonObject output)
    {
        CheckDestination(path);
        ThemeFile.Save(path, output, null);
    }

    internal void ExportSeparate(string id, string folder)
    {
        var pair = Variants(id, true);
        bool shared = ThemeLinks.Same(pair[0]["name"]!.ToString(), pair[1]["name"]!.ToString());
        string Target(JsonNode theme)
        {
            string name = theme["name"]!.ToString();
            if (shared) name += " " + ThemeFields.Mode(theme);
            if (!ThemeExports.CanUseName(name))
                throw new InvalidDataException("This name cannot be used as a file name. Export each theme individually.");
            string path = Path.Combine(folder, name + ".json");
            CheckDestination(path);
            return path;
        }
        // Check both destinations and stage both documents before publishing
        // either. Never overwrite a file created by someone else in between.
        string[] targets = pair.Select(Target).ToArray();
        var staged = new List<string>();
        int published = 0;
        try
        {
            foreach (var theme in pair)
            {
                string temp = Path.Combine(folder, Path.GetRandomFileName());
                ThemeFile.Save(temp, ExportDocument(theme), null);
                staged.Add(temp);
            }
            for (; published < staged.Count; published++)
                File.Move(staged[published], targets[published]);
        }
        catch (Exception ex) when (FileError(ex))
        {
            throw new IOException($"Exported {published} of 2 files. {ex.Message}", ex);
        }
        finally
        {
            for (int i = published; i < staged.Count; i++) File.Delete(staged[i]);
        }
    }
}
