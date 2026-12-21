// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.IO;
using System.Windows;
using System.Windows.Controls;
using Jam;

static partial class Program
{
    static void Reopen(Store store, Desktop desktop)
    {
        var theme = store.Appearance.Themes.First(t => t.Dark);
        store.Appearance.Save(new(Theme: theme));
        var ui = new MainWindow(store, desktop) { ShowActivated = false };
        ui.Show();
        ui.UpdateLayout();
        Check(ui.MoonIcon.IsVisible && ui.Background == theme.Roles["appBackground"] &&
              All<Button>(ui).Any(b => b.Background == theme.Roles["primaryAction"]),
              "reopened window uses saved background, buttons and moon");
        ui.SwitchAppearance.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        ui.UpdateLayout();
        Check(ui.SunIcon.IsVisible && store.Appearance.Load().Theme == null, "toggle leaves custom theme");
        ui.Close();
    }
}
