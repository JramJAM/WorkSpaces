// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Jam;

public partial class MainWindow
{
    async void Edit(Layout? previous, bool captureAll = false, int windowIndex = -1, int preset = -1, bool rename = false)
    {
        if (active != null) return;
        var displays = Connected();
        if (!MonitorProfiles.Identifiable(displays))
        {
            Tell("Can't identify the displays. Check your connections and try again.");
            return;
        }
        if (!Discard()) return;
        var profile = previous == null ? null : MonitorProfiles.Select(previous, displays);
        Page(previous == null ? "New workspace" : "Visual Editor",
            profile != null && !MonitorProfiles.Exact(profile, displays)
                ? "Save to remember this display setup separately. Other layouts will be kept."
                : "",
            editing: true);
        back = () => { if (active == null && Discard()) Home(previous); };
        var editor = new VisualEditor(displays, previous);
        editor.EditorRoot.Children.Remove(editor.WorkspaceControls);
        EditorHeadingContent.Children.Add(editor.WorkspaceControls);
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

        editor.SaveDraft = SaveDraft;
        var save = ToolButton("\uE74E", "Save", "Save workspace (Ctrl+S)", SaveDraft);
        save.SetResourceReference(StyleProperty, "AccentButtonStyle");
        save.Padding = new(10, 3, 10, 3);
        save.IsDefault = true;
        var cancelButton = Command("Cancel", () => back?.Invoke());
        cancelButton.SetResourceReference(StyleProperty, "FlatButton");
        cancelButton.ToolTip = "Cancel editing (Esc)";
        EditorActions.Children.Add(cancelButton);
        EditorActions.Children.Add(save);
        if (previous != null)
        {
            var delete = ToolButton("\uE74D", "Delete", "Delete all display arrangements for this workspace", () =>
            {
                if (confirm($"Delete “{previous.Name}” and all its display arrangements from this PC? Your apps will stay open."))
                    Save(layouts.Where(l => l != previous).ToArray());
            });
            delete.SetResourceReference(ForegroundProperty, "SystemFillColorCriticalBrush");
            editor.EditorFooter.Children.Insert(0, delete);
        }

        void EnableEditing(bool enabled) =>
            Commands.IsEnabled = Actions.IsEnabled = EditorActions.IsEnabled = EditorBack.IsEnabled = editor.WorkspacePicker.IsEnabled =
            editor.LayoutArea.IsEnabled = editor.EditorFooter.IsEnabled = Footer.IsEnabled = enabled;

        async Task Refresh(Live[] selected, bool capture = true)
        {
            if (active != null || !SameSetup()) return;
            using var cancel = active = new();
            EnableEditing(false);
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
                EnableEditing(true);
            }
        }

        var refresh = ToolButton("\uE72C", "Refresh",
            "Find open windows and replace matching positions and states with their current values.",
            async () => await Refresh(editor.Result));
        refresh.ClearValue(StyleProperty);
        Actions.Children.Add(refresh);
        BuildMenus(refresh);
        await Refresh(profile?.Windows ?? [], false);
        if (closed || EditorHost.Content != editor) return;
        if (windowIndex >= 0 && windowIndex < editor.Result.Length) editor.SelectWindow(windowIndex);
        bool arrange = preset >= 0 && preset < VisualEditor.Presets.Length;
        editor.QuickLayout.SelectedIndex = arrange ? preset : editor.InitialPreset();
        if (arrange) editor.Arrange(preset);
        if (previous == null || editor.WorkspaceName.IsKeyboardFocusWithin) return;
        if (rename) editor.Rename.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        else if (windowIndex >= 0) editor.Board.Focus();
        else editor.WorkspacePicker.Focus();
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
