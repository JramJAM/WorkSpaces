// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using Microsoft.Win32;

namespace Jam;

public partial class MainWindow
{
    internal PaletteLibrary Palettes => store.Appearance;
    internal AppPalette? AppliedPalette => colors?.Theme;
    internal bool IsDark { get; private set; }
    internal event Action? EffectiveModeChanged;
    PaletteResources? colors;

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
        SwitchAppearance.Click += (_, _) => ChangeAppearance(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
        SwitchAppearance.PreviewMouseRightButtonDown += (_, e) =>
        {
            e.Handled = true;
            ChangeAppearance(reset: true);
        };
        OpenThemes.Click += OpenPalettes;
        Palettes.AppearanceChanging += AppearanceFade.Start;
        Palettes.Changed += RefreshAppearance;
        SystemParameters.StaticPropertyChanged += SystemAppearanceChanged;
        Closed += (_, _) =>
        {
            SystemParameters.StaticPropertyChanged -= SystemAppearanceChanged;
            Palettes.AppearanceChanging -= AppearanceFade.Start;
            Palettes.Changed -= RefreshAppearance;
            if (colors != null) Application.Current.Resources.MergedDictionaries.Remove(colors);
        };
        SourceInitialized += (_, _) => RefreshAppearance();
    }

    internal void ChangeAppearance(bool reset) => Palettes.ToggleAppearance(IsDark, reset);

    void SystemAppearanceChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is not (nameof(SystemParameters.HighContrast) or nameof(SystemParameters.ClientAreaAnimation))) return;
        Dispatcher.InvokeAsync(() =>
        {
            if (closed) return;
            AppearanceFade.Stop();
            RefreshAppearance();
        });
    }

    void RefreshAppearance() => ApplyAppearance(WindowsDark(), SystemParameters.HighContrast);

    internal void ApplyAppearance(bool systemDark, bool contrast)
    {
        var custom = contrast ? null : Palettes.Selected;
        bool system = contrast || (custom == null && Palettes.Mode == AppAppearance.System);
        bool dark = system ? systemDark : custom?.Dark ?? Palettes.Mode == AppAppearance.Dark;
#pragma warning disable WPF0001 // Use the same native Fluent theme support as App.xaml.
        var mode = system ? ThemeMode.System : dark ? ThemeMode.Dark : ThemeMode.Light;
        if (Application.Current.ThemeMode != mode) Application.Current.ThemeMode = mode;
#pragma warning restore WPF0001
        if (colors?.Theme != custom)
        {
            var next = custom == null ? null : new PaletteResources(custom);
            var resources = Application.Current.Resources.MergedDictionaries;
            if (next != null) resources.Add(next);
            if (colors != null) resources.Remove(colors);
            colors = next;
            if (next == null) ClearValue(BackgroundProperty);
            else SetResourceReference(BackgroundProperty, "ApplicationBackgroundBrush");
            SearchHint.SetResourceReference(ForegroundProperty, next == null
                ? "TextFillColorSecondaryBrush" : "TextControlPlaceholderForeground");
            foreach (Window window in Application.Current.Windows) PaletteResources.ApplyCaption(window, next);
        }

        SunIcon.Visibility = dark ? Visibility.Collapsed : Visibility.Visible;
        MoonIcon.Visibility = dark ? Visibility.Visible : Visibility.Collapsed;
        string source = contrast ? "Windows contrast theme" : custom?.Name ?? (system ? "System Default" : "Manual");
        string label = $"App appearance: {(dark ? "Dark" : "Light")} ({source})";
        string help = Palettes.ToggleHelp(dark);
        if (contrast) help += " Windows contrast takes precedence.";
        SwitchAppearance.ToolTip = $"{label}\n{help}";
        AutomationProperties.SetName(SwitchAppearance, label);
        AutomationProperties.SetHelpText(SwitchAppearance, help);
        AppearanceNotice.Text = Palettes.Warning;
        AppearanceNotice.Visibility = Palettes.Warning == null ? Visibility.Collapsed : Visibility.Visible;
        if (IsDark == dark) return;
        IsDark = dark;
        EffectiveModeChanged?.Invoke();
    }
}
