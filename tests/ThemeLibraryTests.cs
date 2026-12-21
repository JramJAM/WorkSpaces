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
    static void ThemeFiles(string folder)
    {
        Directory.CreateDirectory(folder);
        var sample = SampleThemes();
        var first = Path.Combine(folder, "one.json");
        var second = Path.Combine(folder, "two.json");
        var invalid = Path.Combine(folder, "invalid.json");
        var saved = Path.Combine(folder, "themes.json");
        File.WriteAllText(first, sample[0].Source.GetRawText(), Encoding.UTF8);
        File.WriteAllText(second, sample[1].Source.GetRawText());
        var library = new ThemeLibrary(folder);
        library.Save(library.PrepareImport([first, second]).Themes);
        var original = File.ReadAllBytes(saved);
        Check(new ThemeLibrary(folder).Themes.Select(t => t.Id).SequenceEqual(["light", "dark"]),
            "multiple single files including a UTF-8 BOM persist");
        foreach (var json in new[] { "{", "null", sample[0].Source.GetRawText().Replace("inputText", "missing"),
            sample[0].Source.GetRawText().Replace("#FFFFFF", "bad"),
            JsonSerializer.Serialize(new { themes = new[] { sample[0].Source, sample[0].Source } }) })
        {
            File.WriteAllText(invalid, json);
            try { library.PrepareImport([first, invalid]); throw new Exception("Invalid theme accepted"); }
            catch (InvalidDataException) { }
        }
        Check(original.SequenceEqual(File.ReadAllBytes(saved)), "invalid imports leave the library intact");
        using (File.Open(saved, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            try { library.Save([]); throw new Exception("Locked file overwritten"); }
            catch (IOException) { }
        }
        Check(library.Themes.Length == 2 && original.SequenceEqual(File.ReadAllBytes(saved)) &&
            !Directory.EnumerateFiles(folder, "*.tmp").Any(), "failed removal preserves themes and cleans up");
        File.WriteAllText(saved, "{");
        var damaged = new ThemeLibrary(folder);
        foreach (var target in new[] { library, damaged })
        {
            try { target.Save([]); throw new Exception("Overwrote changed file"); }
            catch (InvalidDataException) { }
        }
        Check(damaged.Warning != null && File.ReadAllText(saved) == "{", "damaged or changed library preserved");
    }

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
