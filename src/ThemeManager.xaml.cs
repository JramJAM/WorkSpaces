// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Jam;

public partial class ThemeManager : Window
{
    readonly ThemeLibrary library;
    readonly Action changed;
    ColorTheme? active;
    bool busy;

    internal ThemeManager(ThemePicker owner, ThemeLibrary library, ColorTheme? active, Action changed)
    {
        InitializeComponent();
        Owner = owner;
        Resources.MergedDictionaries.Add(owner.Resources);
        this.library = library;
        this.active = active;
        this.changed = changed;
        SourceInitialized += (_, _) => Update(SystemParameters.HighContrast, owner.Page.LayoutTransform.Value.M11);
        Closing += (_, e) => e.Cancel = busy;
        Import.Click += async (_, _) =>
        {
            var dialog = new OpenFileDialog
            {
                Title = "Add themes or collections", Filter = "JSON files (*.json)|*.json", Multiselect = true
            };
            if (dialog.ShowDialog(this) == true) await AddFiles(dialog.FileNames);
        };
        Remove.Click += (_, _) => RemoveChecked(question =>
            MessageBox.Show(this, question, "Remove themes", MessageBoxButton.YesNo, MessageBoxImage.Question,
                MessageBoxResult.No) == MessageBoxResult.Yes);
        ShowThemes();
        Import.IsEnabled = library.Warning == null;
        Status.Text = library.Warning;
    }

    internal void Update(bool contrast, double scale)
    {
        Page.LayoutTransform = new System.Windows.Media.ScaleTransform(scale, scale);
        MaxWidth = SystemParameters.WorkArea.Width;
        MaxHeight = SystemParameters.WorkArea.Height;
        MinWidth = Math.Min(MaxWidth, 400 * scale);
        MinHeight = Math.Min(MaxHeight, 410 * scale);
        ColorTheme.StyleWindow(this, contrast ? null : active);
    }

    void ShowThemes()
    {
        Rows.Children.Clear();
        Empty.Visibility = library.Themes.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Remove.IsEnabled = false;
        foreach (var theme in library.Themes)
        {
            var label = $"{theme.Name}  ·  {(theme.Dark ? "Dark" : "Light")}" +
                (theme == active ? "  ·  Current" : "");
            var text = new StackPanel { Margin = new(6, 0, 0, 0) };
            text.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            var id = new TextBlock { Text = theme.Id, FontSize = 13, TextWrapping = TextWrapping.Wrap };
            id.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            text.Children.Add(id);
            var row = new CheckBox
            {
                Content = text, Tag = theme, Margin = new Thickness(4, 7, 4, 7), TabIndex = 1,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            AutomationProperties.SetName(row, label + ", " + theme.Id);
            row.Click += (_, _) => Remove.IsEnabled = Checked().Length > 0;
            Rows.Children.Add(row);
        }
    }

    ColorTheme[] Checked() => Rows.Children.OfType<CheckBox>().Where(c => c.IsChecked == true)
        .Select(c => (ColorTheme)c.Tag).ToArray();

    internal async Task AddFiles(string[] files)
    {
        if (busy) return;
        busy = true;
        Page.IsEnabled = false;
        Status.Text = "Reading themes…";
        try
        {
            var (themes, skipped) = await Task.Run(() => library.PrepareImport(files));
            int count = themes.Length - library.Themes.Length;
            if (count > 0) Apply(themes);
            Status.Text = (count == 1 ? "Added 1 theme." : $"Added {count} themes.") +
                (skipped > 0 ? $" Skipped {skipped} matching IDs. Remove installed copies to replace them." : "");
        }
        catch (InvalidDataException ex) { Status.Text = ex.Message; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Status.Text = "Couldn't add themes. Check file access and try again.";
        }
        finally { busy = false; Page.IsEnabled = true; }
    }

    internal void RemoveChecked(Func<string, bool> confirm)
    {
        var selected = Checked();
        if (busy || selected.Length == 0) return;
        var question = selected.Length == 1 ? $"Remove “{selected[0].Name}” from WorkSpaces?" :
            $"Remove {selected.Length} checked themes from WorkSpaces?";
        if (active != null && selected.Contains(active)) question += "\nWorkSpaces will switch to System Default.";
        if (!confirm(question)) return;
        try
        {
            Apply(library.Themes.Except(selected).ToArray());
            Status.Text = selected.Length == 1 ? "Removed 1 theme." : $"Removed {selected.Length} themes.";
        }
        catch (InvalidDataException ex) { Status.Text = ex.Message; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Status.Text = "Couldn't remove themes. Check folder permissions and try again.";
        }
    }

    void Apply(ColorTheme[] next)
    {
        library.Save(next);
        if (active != null && !next.Contains(active)) active = null;
        changed();
        ShowThemes();
    }
}
