// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Jam;

public partial class MainWindow
{
    async void Edit(Layout? previous, bool captureAll = false)
    {
        if (active != null) return;
        var displays = Connected();
        if (!MonitorProfiles.Identifiable(displays))
        {
            Tell("Can't identify the displays. Check your connections and try again.");
            return;
        }
        if (!Discard()) return;
        if (previous != null) lastEdited = previous;
        var profile = previous == null ? null : MonitorProfiles.Select(previous, displays);
        Page(previous == null ? "New workspace" : "Visual Editor",
            profile != null && !MonitorProfiles.Exact(profile, displays)
                ? "Save to remember this display setup separately. Other layouts will be kept."
                : "Choose windows, then drag to move or use the lower-right corner to resize. Apps stay in place until you apply.",
            editing: true);
        back = () => { if (Discard()) Home(); };
        var editor = new VisualEditor(displays, previous);
        Scroll.Visibility = Visibility.Collapsed;
        EditorHost.Content = editor;
        EditorHost.Visibility = Visibility.Visible;
        if (previous != null)
        {
            ConfigurePicker(editor, previous);
            // Show the saved draft even if the live scan fails or is canceled.
            editor.SetWindows(profile!.Windows, [], false);
        }
        else editor.Loaded += (_, _) => editor.WorkspaceName.Focus();

        bool SameSetup()
        {
            if (MonitorProfiles.SameSetup(displays, Connected())) return true;
            Tell("The connected displays changed. Reconnect the original setup or reopen the editor.");
            return false;
        }

        void SaveDraft()
        {
            if (!SameSetup() || !ValidName(editor.WorkspaceName, previous)) return;
            string title = editor.WorkspaceName.Text.Trim();
            var windows = editor.Result;
            if (windows.Length is < 1 or > 64) { Tell("Select between 1 and 64 windows."); return; }
            var updated = previous == null
                ? MonitorProfiles.Create(title, windows, editor.FocusMode.IsChecked == true, displays)
                : MonitorProfiles.Save(previous, windows, displays) with { Name = title, FocusMode = editor.FocusMode.IsChecked == true };
            Save(previous == null ? [updated, ..layouts] : layouts.Select(l => l == previous ? updated : l).ToArray(), updated);
        }

        var save = Command("Save", SaveDraft, true);
        save.IsDefault = true;
        Footer.LastChildFill = false;
        Right(Footer, save);
        Right(Footer, Command("Cancel", () => back?.Invoke()));
        if (previous != null)
        {
            var delete = Command("Delete", () =>
            {
                if (confirm($"Delete “{previous.Name}” and all its display arrangements from this PC? Your apps will stay open."))
                    Save(layouts.Where(l => l != previous).ToArray());
            });
            delete.Margin = new(0, 1, 12, 1);
            Footer.Children.Add(delete);
        }

        async Task Refresh(Live[] selected, bool capture = true)
        {
            if (active != null || !SameSetup()) return;
            using var cancel = active = new();
            Actions.IsEnabled = editor.WorkspacePicker.IsEnabled = editor.LayoutArea.IsEnabled = Footer.IsEnabled = false;
            Tell("Finding open windows…");
            try
            {
                var open = (await Task.Run(desktop.Scan, cancel.Token))
                    .OrderBy(w => w.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
                if (closed || !SameSetup()) return;
                if (cancel.IsCancellationRequested) { Tell("Scan canceled. Select Refresh to try again."); return; }
                if (captureAll && !capture && open.Length <= 64) selected = open;
                int matched = editor.SetWindows(selected, open, capture);
                Tell(open.Length + selected.Length == 0 ? "Open an app, then select Refresh." :
                    captureAll && !capture && open.Length > 64 ? "Choose up to 64 windows to capture." :
                    matched < selected.Length ? "Some windows couldn't be matched. Uncheck saved positions to replace them." :
                    "");
            }
            catch (OperationCanceledException) { Tell("Scan canceled. Select Refresh to try again."); }
            catch (Exception) { Tell("Couldn't list windows. Try Refresh again."); }
            finally
            {
                active = null;
                Actions.IsEnabled = editor.WorkspacePicker.IsEnabled = editor.LayoutArea.IsEnabled = Footer.IsEnabled = true;
            }
        }

        var refresh = Command("Refresh", async () => await Refresh(editor.Result));
        refresh.ToolTip = "Find open windows and replace matching positions and states with their current values.";
        Actions.Children.Add(refresh);
        await Refresh(profile?.Windows ?? [], false);
        if (!closed && previous != null && !editor.IsKeyboardFocusWithin) editor.WorkspacePicker.Focus();
    }

    bool ValidName(TextBox name, Layout? previous)
    {
        string title = name.Text.Trim();
        if (string.IsNullOrEmpty(title) || title.Any(char.IsControl))
            Tell("Enter a workspace name.");
        else if (layouts.Any(l => l != previous && l.Name.Equals(title, StringComparison.OrdinalIgnoreCase)))
            Tell("This name is taken. Choose another name.");
        else return true;
        name.Focus();
        return false;
    }

    void ConfigurePicker(VisualEditor editor, Layout previous)
    {
        var picker = editor.WorkspacePicker;
        var name = editor.WorkspaceName;
        int index = Array.IndexOf(layouts, previous);
        string draftName = previous.Name;

        void ShowPicker()
        {
            editor.WorkspaceLabel.Text = "Workspace";
            name.Visibility = editor.RenameActions.Visibility = Visibility.Collapsed;
            picker.Visibility = editor.Rename.Visibility = Visibility.Visible;
            // Show the draft name without mutating the library before Save.
            var options = layouts.ToArray();
            options[index] = previous with { Name = draftName };
            picker.ItemsSource = options;
            picker.SelectedIndex = index;
        }

        ShowPicker();
        picker.SelectionChanged += (_, _) =>
        {
            int next = picker.SelectedIndex;
            if (next < 0 || next == index || EditorHost.Content != editor) return;
            picker.IsDropDownOpen = false;
            Edit(layouts[next]);
            // Declining discard or losing a display must leave the old draft selected.
            if (EditorHost.Content == editor) picker.SelectedIndex = index;
        };
        editor.Rename.Click += (_, _) =>
        {
            editor.WorkspaceLabel.Text = "Workspace name";
            picker.Visibility = editor.Rename.Visibility = Visibility.Collapsed;
            name.Visibility = editor.RenameActions.Visibility = Visibility.Visible;
            name.Focus();
            name.SelectAll();
        };
        void Finish(bool accept)
        {
            if (accept)
            {
                if (!ValidName(name, previous)) return;
                draftName = name.Text.Trim();
            }
            name.Text = draftName;
            ShowPicker();
            picker.Focus();
            Tell(draftName == previous.Name ? "" : "Select Save to keep the new name.");
        }
        editor.RenameDone.Click += (_, _) => Finish(true);
        editor.RenameCancel.Click += (_, _) => Finish(false);
        name.PreviewKeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Enter or Key.Escape)) return;
            e.Handled = true;
            Finish(e.Key == Key.Enter);
        };
    }
}
