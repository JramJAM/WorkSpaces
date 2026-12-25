// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using Microsoft.Win32;

namespace Jam;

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
        if (licenseWindow != null) ColorTheme.StyleWindow(licenseWindow, custom);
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
