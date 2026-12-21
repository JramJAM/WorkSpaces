// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Jam;

static partial class Program
{
    static async Task ManageThemes(ThemePicker picker, string folder, Func<string, Window?, Task> capture)
    {
        Check(picker.Manage.IsVisible && picker.Manage.TranslatePoint(new Point(picker.Manage.ActualWidth, 0), picker).X
            <= picker.Done.TranslatePoint(new Point(), picker).X, "Add/remove themes precedes Done");
        var file = Path.Combine(folder, "collection.json");
        var source = JsonSerializer.Serialize(new { schemaVersion = 2, themes = SampleThemes().Select(t => t.Source) });
        File.WriteAllText(file, source);
        void Manage(Func<ThemeManager, Task> action)
        {
            Exception? failure = null;
            _ = picker.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(async () =>
            {
                var manager = picker.OwnedWindows.OfType<ThemeManager>().Single();
                try { await action(manager); }
                catch (Exception ex) { failure = ex; }
                finally { manager.Close(); }
            }));
            picker.Manage.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (failure != null) throw failure;
        }
        Manage(async manager =>
        {
            await capture("manager-empty", manager);
            await manager.AddFiles([file]);
            Check(manager.Rows.Children.Count == 2 && picker.Choices.Children.Count == 3, "collection added to open picker");
            await capture("manager", manager);
            await manager.AddFiles([file]);
            Check(manager.Status.Text.Contains("Skipped 2") && manager.Rows.Children.Count == 2,
                "repeated import skips installed IDs");
        });
        await capture("imported", picker);
        ((RadioButton)picker.Choices.Children[2]).RaiseEvent(new RoutedEventArgs(RadioButton.ClickEvent));
        Check(new AppearanceStore(folder).Load().Theme?.Id == "dark", "imported choice persists on reopen");
        Manage(async manager =>
        {
            void SelectFirst()
            {
                var row = (CheckBox)manager.Rows.Children[0];
                row.IsChecked = true;
                row.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                Check(manager.Remove.IsEnabled, "checked theme enables removal");
            }
            SelectFirst();
            await capture("manager-selected", manager);
            manager.Update(true, 1.5);
            manager.UpdateLayout();
            Check(manager.Import.IsVisible && manager.Remove.IsVisible && manager.Back.IsVisible,
                "scaled manager keeps its actions visible in contrast mode");
            manager.Update(false, 1);
            manager.RemoveChecked(_ => false);
            Check(manager.Rows.Children.Count == 2, "declined removal keeps themes");
            manager.RemoveChecked(_ => true);
            Check(new AppearanceStore(folder).Load().Theme?.Id == "dark", "unrelated removal preserves active theme");
            SelectFirst();
            manager.RemoveChecked(question => question.Contains("System Default"));
            var reopened = new AppearanceStore(folder);
            Check(reopened.Themes.Length == 0 && reopened.Load() == new Appearance() && reopened.Warning == null &&
                picker.Choices.Children.Count == 1 && File.ReadAllText(file) == source,
                "active removal restores Windows, saves empty library and preserves source");
        });
    }
}
