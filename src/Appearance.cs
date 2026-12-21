// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using Microsoft.Win32;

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

public partial class MainWindow
{
    Appearance choice = new();
    ThemePicker? picker;
    ResourceDictionary? palette;

    static bool WindowsDark()
    {
        if (SystemParameters.HighContrast)
        {
            static double Brightness(System.Windows.Media.Color c) => .2126 * c.ScR + .7152 * c.ScG + .0722 * c.ScB;
            return Brightness(SystemColors.WindowColor) < Brightness(SystemColors.WindowTextColor);
        }
        try
        {
            return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", 1) is 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return false;
        }
    }

    void InitializeAppearance()
    {
        choice = store.Appearance.Load();
        SwitchAppearance.Click += (_, _) => Choose(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)
            ? new() : choice.Toggle(WindowsDark(), SystemParameters.HighContrast));
        OpenThemes.Click += (_, _) =>
        {
            picker = new ThemePicker(this, store.Appearance.Library, theme => Choose(new(Theme: theme)), RefreshAppearance);
            picker.SourceInitialized += (_, _) => RefreshAppearance();
            picker.ShowDialog();
            picker = null;
            OpenThemes.Focus();
        };
        SourceInitialized += (_, _) => RefreshAppearance();
    }

    void Choose(Appearance next)
    {
        store.Appearance.Save(next, choice.Theme);
        choice = next;
        RefreshAppearance();
    }

    void RefreshAppearance() => ApplyAppearance(WindowsDark(), SystemParameters.HighContrast);

    internal void ApplyAppearance(bool systemDark, bool contrast)
    {
        var dark = choice.IsDark(systemDark, contrast);
        var custom = contrast ? null : choice.Theme;
#pragma warning disable WPF0001 // Use the same native Fluent theme support as App.xaml.
        var mode = contrast || (choice.Theme == null && choice.Dark == null)
            ? ThemeMode.System : dark ? ThemeMode.Dark : ThemeMode.Light;
        if (Application.Current.ThemeMode != mode) Application.Current.ThemeMode = mode;
#pragma warning restore WPF0001
        if (palette != null) Resources.MergedDictionaries.Remove(palette);
        palette = custom?.Brushes();
        if (palette != null) Resources.MergedDictionaries.Add(palette);
        ColorTheme.StyleWindow(this, custom);
        SunIcon.Visibility = dark ? Visibility.Collapsed : Visibility.Visible;
        MoonIcon.Visibility = dark ? Visibility.Visible : Visibility.Collapsed;
        var action = contrast ? "Use system default" : dark ? "Switch to light mode" : "Switch to dark mode";
        SwitchAppearance.ToolTip = action;
        AutomationProperties.SetName(SwitchAppearance, action);
        AppearanceNotice.Text = store.Appearance.Warning;
        AppearanceNotice.Visibility = store.Appearance.Warning == null ? Visibility.Collapsed : Visibility.Visible;
        picker?.Update(choice, contrast, FontSize / 14, store.Appearance.Warning);
    }
}
