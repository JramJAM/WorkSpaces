// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Jam;

static partial class Program
{
    static void ManageThemes(string folder, Desktop desktop, Func<string, Window?, Task> capture)
    {
        Directory.CreateDirectory(folder);
        var asset = Path.Combine(folder, "JAM Themes.json");
        File.Copy(PaletteLibrary.DefaultPath, asset);
        var store = new Store(folder, asset);
        var library = store.Appearance;
        var file = Path.Combine(folder, "collection.json");
        var sky = library.Themes.Single(t => t.Name == "Sky" && t.Dark);
        library.Export(sky.Id, file, pair: true);
        var source = File.ReadAllBytes(file);
        library.Select(sky.Id);

        var ui = new MainWindow(store, desktop) { ShowActivated = false };
        ui.Show();
        try
        {
            PaletteDialog<ThemePicker>(ui, ui.OpenThemes, picker =>
            {
                Check(picker.Manage.IsVisible && picker.Manage.TranslatePoint(new Point(picker.Manage.ActualWidth, 0), picker).X
                    <= picker.Done.TranslatePoint(new Point(), picker).X, "Add/remove themes precedes Done");
                PaletteDialog<ThemeManager>(picker, picker.Manage, async manager =>
                {
                    await capture("manager", manager);
                    var row = (FrameworkElement)manager.Rows.Children[0];
                    Check(manager.Rows.Children.Count == library.Themes.Count && manager.ExportAll.IsEnabled &&
                        ((Button)row.FindName("Export")).Focusable && row.ContextMenu.Items.Count == 3,
                        "manager offers single, paired, separate and collection exports");
                    await manager.Import(file);
                    Check(manager.Status.Text.Contains("Skipped 2") && manager.Rows.Children.Count == library.Themes.Count &&
                          !Fading(ui) && !Fading(manager), "repeated import skips installed IDs without fading");
                });
                return Task.CompletedTask;
            });

            File.Delete(asset); // Reopen the picker in the same window after a catalog change.
            PaletteDialog<ThemePicker>(ui, ui.OpenThemes, async picker =>
            {
                Check(picker.Cards.Count == 1 && picker.Cards[0].Option.IsChecked == true, "reopening the picker detects a removed catalog and resets the missing selection");
                await capture("themes-empty", picker);
                PaletteDialog<ThemeManager>(picker, picker.Manage, async manager =>
                {
                    Check(!manager.ExportAll.IsEnabled && manager.Add.IsEnabled, "empty library can import");
                    await manager.Import(file);
                    Check(manager.Rows.Children.Count == 2 && manager.Status.Text.Contains("Added 2") &&
                          !Fading(ui) && !Fading(picker) && !Fading(manager), "linked collection imports without fading");
                });
                Check(picker.Cards.Count == 2 && picker.Cards[1].Toggle.IsVisible, "added pair appears as one card");
                var card = picker.Cards[1];
                if (!card.Preview!.Current.Dark) card.Toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                PressPaletteKey(picker.Cards[0].Option, Key.Down);
                Check(new Store(folder, asset).Appearance.Selected?.Id == sky.Id, "imported choice persists on reopen");
                PaletteDialog<ThemeManager>(picker, picker.Manage, manager =>
                {
                    var remove = (Button)((FrameworkElement)manager.Rows.Children[0]).FindName("Request");
                    remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Check(manager.Confirm.IsVisible && !manager.ExportAll.IsEnabled, "removal requires confirmation");
                    PressPaletteKey(manager, Key.Escape);
                    Check(manager.Rows.Children.Count == 2 && !manager.Confirm.IsVisible, "cancel leaves both variants");
                    remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    manager.Remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Check(new Store(folder, asset).Appearance.Selected?.Id == sky.Id && manager.Rows.Children.Count == 1 &&
                          ((FrameworkElement)manager.Rows.Children[0]).ContextMenu.Items.Count == 1,
                          "removing the other variant preserves selection and leaves a single export choice");
                    return Task.CompletedTask;
                });
                await picker.Dispatcher.InvokeAsync(picker.UpdateLayout, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                Check(picker.Cards[1].Preview!.Alternate == null && !picker.Cards[1].Toggle.IsVisible &&
                    picker.Cards[1].Option.IsChecked == true,
                    "unpaired theme has no preview switch");
                PaletteDialog<ThemeManager>(picker, picker.Manage, manager =>
                {
                    var remove = (Button)((FrameworkElement)manager.Rows.Children[0]).FindName("Request");
                    remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Check(manager.Prompt.Text.Contains("User Themes.json") && manager.Prompt.Text.Contains("System Default"), "active removal explains the reset");
                    manager.Remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    return Task.CompletedTask;
                });
                var reopened = new Store(folder, asset).Appearance;
                Check(reopened.Themes.Count == 0 && reopened.Mode == AppAppearance.System && reopened.Selected == null &&
                    picker.Cards.Count == 1 && File.ReadAllBytes(file).SequenceEqual(source),
                    "active removal restores Windows, saves empty library and preserves source");
            });
        }
        finally { ui.Close(); }
    }
}
