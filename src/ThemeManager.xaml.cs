// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using Microsoft.Win32;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Jam;

public partial class ThemeManager : Window
{
    private readonly PaletteLibrary library;
    private AppPalette? pending;
    private bool reading;

    internal ThemeManager(PaletteLibrary library)
    {
        this.library = library;
        InitializeComponent();
        MaxWidth = SystemParameters.WorkArea.Width;
        MaxHeight = SystemParameters.WorkArea.Height;
        Closing += (_, e) => e.Cancel = reading;
        Loaded += (_, _) => Add.Focus();
        Populate(library.Warning);
    }

    private void Populate(string? message)
    {
        Rows.Children.Clear();
        foreach (var palette in library.Themes)
        {
            var row = (FrameworkElement)((DataTemplate)Rows.FindResource("ThemeRow")).LoadContent();
            row.DataContext = new { palette.Name, Id = $"{palette.Mode} · {palette.Id}",
                ExportLabel = $"Export {palette.Name}, {palette.Mode} ({palette.Id})",
                Action = $"Remove {palette.Name}, {palette.Mode} ({palette.Id})" };
            var export = (Button)row.FindName("Export");
            var menu = new ContextMenu();
            void Command(string label, Action execute)
            {
                var item = new MenuItem { Header = label };
                item.Click += (_, _) => execute();
                menu.Items.Add(item);
            }
            bool linked = library.HasPair(palette.Id);
            if (linked)
            {
                Command("Export light and dark together…", () => Save(palette, pair: true));
                Command("Export light and dark separately…", () => Split(palette));
            }
            Command(linked ? $"Export {palette.Mode.ToLowerInvariant()} only…" : "Export theme…", () => Save(palette));
            row.ContextMenu = menu;
            export.Click += (_, _) =>
            {
                if (!linked) { Save(palette); return; }
                menu.PlacementTarget = export;
                menu.Placement = PlacementMode.Bottom;
                menu.IsOpen = true;
            };
            var request = (Button)row.FindName("Request");
            request.Click += (_, _) =>
            {
                pending = palette;
                Prompt.Text = $"Remove “{palette.Name}” ({palette.Mode}) from {library.OwnerName(palette.Id)}?" +
                    (palette == library.Selected ? " This will restore System Default." : "");
                Prompt.ToolTip = Prompt.Text;
                Confirm.Visibility = Visibility.Visible;
                Status.Text = "";
                Rows.IsEnabled = Add.IsEnabled = ExportAll.IsEnabled = false;
                Cancel.Focus();
            };
            Rows.Children.Add(row);
        }
        Reset(message);
    }

    private void Reset(string? message)
    {
        pending = null;
        Confirm.Visibility = Visibility.Collapsed;
        Rows.IsEnabled = Add.IsEnabled = Dismiss.IsEnabled = true;
        ExportAll.IsEnabled = Rows.Children.Count > 0;
        Status.Text = message ?? (Rows.Children.Count == 0 ? "No themes added yet." : "");
        Status.ToolTip = Status.Text;
        if (IsLoaded) Add.Focus();
    }

    private async void Choose(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Add themes", Multiselect = true, Filter = "JSON files (*.json)|*.json" };
        if (dialog.ShowDialog(this) == true) await Import(dialog.FileNames);
    }

    internal async Task Import(params string[] paths)
    {
        if (reading || pending != null) return;
        reading = true;
        Add.IsEnabled = Rows.IsEnabled = Dismiss.IsEnabled = ExportAll.IsEnabled = false;
        Status.Text = "Reading themes…";
        try { Populate(await library.ImportAsync(paths)); }
        finally { reading = false; }
    }

    private void ExportCollection(object sender, RoutedEventArgs e) => Save(null);

    private void Save(AppPalette? palette, bool pair = false)
    {
        string name = palette == null ? "My themes" : !pair && library.HasPair(palette.Id)
            ? $"{palette.Name} {palette.Mode}" : palette.Name;
        var dialog = new SaveFileDialog
        {
            Title = palette == null ? "Export whole collection" : pair ? "Export light and dark together" : "Export theme",
            Filter = "JSON files (*.json)|*.json", DefaultExt = ".json", OverwritePrompt = false,
            FileName = ThemeExports.DefaultFileName(name)
        };
        if (dialog.ShowDialog(this) != true) return;
        Write(() =>
        {
            if (palette == null) library.ExportAll(dialog.FileName);
            else library.Export(palette.Id, dialog.FileName, pair);
        }, "Exported " + Path.GetFileName(dialog.FileName) + ".");
    }

    private void Split(AppPalette palette)
    {
        var dialog = new OpenFolderDialog { Title = "Export light and dark separately" };
        if (dialog.ShowDialog(this) == true)
            Write(() => library.ExportSeparate(palette.Id, dialog.FolderName), "Exported light and dark to separate files.");
    }

    private void Write(Action export, string success)
    {
        try { export(); Status.Text = success; }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or
                                     ArgumentException or NotSupportedException or JsonException)
        {
            Status.Text = $"Could not export. {ex.Message}";
        }
        Status.ToolTip = Status.Text;
    }

    private void RemoveTheme(object sender, RoutedEventArgs e)
    {
        if (pending != null) Populate(library.Remove(pending.Id));
    }

    private void CancelRemoval(object sender, RoutedEventArgs e) => Reset(null);
    private void DismissManager(object sender, RoutedEventArgs e) => Close();

    private void Escape(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        e.Handled = true;
        if (pending != null) Reset(null);
        else Close();
    }
}
