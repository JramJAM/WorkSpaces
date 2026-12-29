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
        if (unavailable != null) throw new IOException(unavailable);
        var result = new JsonObject();
        foreach (var (key, value) in document)
        {
            // Tracking offered IDs belongs only to the local library.
            if (key == "jamDefaultThemes") continue;
            result[key] = key == "themes" && themes.Length != 0
                ? new JsonArray(themes.Select(t => t.DeepClone()).ToArray()) : value?.DeepClone();
        }
        return result;
    }

    private JsonNode[] Variants(string id, bool pair)
    {
        var current = Find(id) ?? throw new InvalidDataException("Choose a theme in your library.");
        var items = document["themes"]!.AsArray();
        JsonNode Record(AppPalette theme) => items.First(t => ThemeLinks.Same(t!["id"]!.ToString(), theme.Id))!;
        if (!pair) return [Record(current)];
        var other = PairedWith(current) ?? throw new InvalidDataException("Choose a linked light and dark theme.");
        return current.Dark ? [Record(other), Record(current)] : [Record(current), Record(other)];
    }

    internal void ExportAll(string path) => WriteExport(path, ExportDocument());

    internal void Export(string id, string path, bool pair) => WriteExport(path, ExportDocument(Variants(id, pair)));

    private void WriteExport(string path, JsonObject output)
    {
        // The save chooser confirms replacement. Never offer the installed
        // defaults, the live collection or other profile data as a destination.
        FileAccessPolicy.RejectLink(path);
        var profile = Path.GetDirectoryName(folder)!;
        if (FileAccessPolicy.SamePath(path, DefaultPath) || FileAccessPolicy.SamePath(path, PalettePath) ||
            FileAccessPolicy.SamePath(path, PreferencePath) ||
            new[] { "appearance.txt", "themes.json", "workspaces.json", "workspaces.json.bak" }
                .Any(file => FileAccessPolicy.SamePath(path, Path.Combine(profile, file))))
            throw new IOException("Choose a file outside the app's settings and bundled themes.");

        byte[]? expected = null;
        if (File.Exists(path))
        {
            using var input = File.OpenRead(path);
            if (input.Length > ThemeFile.MaxBytes) throw new IOException("Choose another file to export to.");
            expected = new byte[input.Length];
            input.ReadExactly(expected);
        }
        ThemeFile.Save(path, output, expected);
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
            FileAccessPolicy.RejectLink(path);
            if (Path.Exists(path)) throw new IOException($"{name}.json already exists. Choose a different folder.");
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
