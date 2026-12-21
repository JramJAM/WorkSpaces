// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.IO;

namespace Jam;

internal record Appearance(bool? Dark = null, ColorTheme? Theme = null)
{
    internal string Value => Theme != null ? "theme:" + Theme.Id : Dark switch
    {
        true => "dark", false => "light", null => "system"
    };

    internal bool IsDark(bool systemDark, bool contrast) => contrast ? systemDark : Theme?.Dark ?? Dark ?? systemDark;

    internal Appearance Toggle(bool systemDark, bool contrast)
    {
        var next = !IsDark(systemDark, contrast);
        return contrast || next == systemDark ? new() : new(next);
    }

    internal static Appearance Parse(string value, ColorTheme[] themes) => value switch
    {
        "system" => new(), "dark" => new(true), "light" => new(false),
        _ when themes.FirstOrDefault(t => "theme:" + t.Id == value) is { } theme => new(Theme: theme),
        _ => throw new FormatException()
    };
}

internal sealed class AppearanceStore(string folder, ColorTheme[]? themes = null)
{
    internal ThemeLibrary Library { get; } = new(folder, themes);
    internal ColorTheme[] Themes => Library.Themes;
    readonly string file = Path.Combine(folder, "appearance.txt");
    internal string? Warning { get; private set; }

    Appearance Read(ColorTheme? previous = null)
    {
        using var input = File.OpenRead(file);
        if (input.Length > 160) throw new FormatException();
        using var reader = new StreamReader(input);
        string value = reader.ReadToEnd().Trim();
        // The current theme may just have been removed from the library.
        if (previous != null && value == "theme:" + previous.Id) return new(Theme: previous);
        return Appearance.Parse(value, Themes);
    }

    internal Appearance Load()
    {
        Warning = null;
        try { return Read(); }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { }
        catch (FormatException) { Warning = "Saved appearance unavailable. Using System Default. Choose a theme to repair it."; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Warning = "Can't read the saved appearance. Check folder permissions.";
        }
        return new();
    }

    internal void Save(Appearance choice, ColorTheme? previous = null)
    {
        var temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(folder);
            try
            {
                File.WriteAllText(temp, choice.Value);
                if (File.Exists(file))
                {
                    string? backup = null;
                    try { Read(previous); }
                    catch (FormatException) { backup = temp + ".damaged"; }
                    File.Replace(temp, file, backup);
                }
                else File.Move(temp, file);
                Warning = null;
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Warning = "Appearance changed for this session only. Check disk space and folder permissions.";
        }
    }
}
