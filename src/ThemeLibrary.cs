// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.IO;
using System.Text.Json;

namespace Jam;

internal sealed class ThemeLibrary
{
    readonly string path;
    byte[]? original;
    internal ColorTheme[] Themes { get; private set; } = [];
    internal string? Warning { get; }

    internal ThemeLibrary(string folder, ColorTheme[]? initial = null)
    {
        path = Path.Combine(folder, "themes.json");
        if (initial != null) { Themes = initial; return; }
        try
        {
            original = ReadCurrent();
            if (original != null) Themes = ColorTheme.Parse(new MemoryStream(original));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            var location = OperatingSystem.IsWindows() ? $@"%LOCALAPPDATA%\{Path.GetFileName(folder)}\themes.json"
                : "themes.json in your jam-workspaces settings folder";
            Warning = $"Can't read your themes. Check {location} " +
                "or move it aside, then restart JAM WorkSpaces. The file hasn't been changed.";
        }
    }

    byte[]? ReadCurrent()
    {
        try
        {
            using var input = File.OpenRead(path);
            if (input.Length > ColorTheme.MaxBytes) throw new InvalidDataException();
            byte[] data = new byte[input.Length];
            input.ReadExactly(data);
            return data;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return null; }
    }

    internal (ColorTheme[] Themes, int Skipped) PrepareImport(string[] paths)
    {
        var result = Themes.ToList();
        var ids = Themes.Select(t => t.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        int skipped = 0;
        long bytes = 0;
        foreach (string file in paths)
        {
            using var input = File.OpenRead(file);
            bytes += input.Length;
            if (bytes > ColorTheme.MaxBytes) throw new InvalidDataException("Select up to 16 MB at a time.");
            foreach (var theme in ColorTheme.Parse(input))
            {
                if (!ids.Add(theme.Id)) { skipped++; continue; }
                if (result.Count >= ColorTheme.MaxThemes)
                    throw new InvalidDataException($"You can install up to {ColorTheme.MaxThemes} themes.");
                result.Add(theme);
            }
        }
        return (result.ToArray(), skipped);
    }

    internal void Save(ColorTheme[] next)
    {
        if (Warning != null) throw new InvalidDataException(Warning);
        byte[] bytes;
        try
        {
            bytes = JsonSerializer.SerializeToUtf8Bytes(new
            {
                schemaVersion = 2, collectionVersion = "2.0.0", themes = next.Select(t => t.Source)
            });
            // Wrapping a standalone theme can increase JSON depth and encoded size.
            _ = ColorTheme.Parse(new MemoryStream(bytes));
        }
        catch (JsonException ex) { throw new InvalidDataException("The theme data is nested too deeply.", ex); }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temp, bytes);
            var current = ReadCurrent();
            if (original == null ? current != null : current == null || !original.AsSpan().SequenceEqual(current))
                throw new InvalidDataException("Your saved themes changed. Restart JAM WorkSpaces before editing them.");
            if (original == null) File.Move(temp, path);
            else File.Replace(temp, path, null);
            original = bytes;
            Themes = next;
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
