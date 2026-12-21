using System.Windows;
using System.Windows.Controls;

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
        var profile = previous == null ? null : MonitorProfiles.Select(previous, displays);
        Page(previous == null ? "New workspace" : "Edit workspace",
            profile != null && !MonitorProfiles.Exact(profile, displays)
                ? "Save to remember this display setup separately. Other layouts will be kept."
                : "Choose windows, then drag to move or use the lower-right corner to resize. Apps stay in place until you apply.");
        back = () => { if (Discard()) Home(); };
        var editor = new VisualEditor(displays);
        Scroll.Visibility = Visibility.Collapsed;
        EditorHost.Content = editor;
        EditorHost.Visibility = Visibility.Visible;
        var name = editor.WorkspaceName;
        name.Text = previous?.Name ?? "";
        editor.FocusMode.IsChecked = previous?.FocusMode ?? false;
        // Show the saved draft immediately, even if the live scan fails or is canceled.
        if (profile != null) editor.SetWindows(profile.Windows, [], false);
        editor.Changed += () => dirty = true;
        name.TextChanged += (_, _) => dirty = true;
        editor.FocusMode.Checked += (_, _) => dirty = true;
        editor.FocusMode.Unchecked += (_, _) => dirty = true;

        bool SameSetup()
        {
            if (MonitorProfiles.SameSetup(displays, Connected())) return true;
            Tell("The connected displays changed. Reconnect the original setup or reopen the editor.");
            return false;
        }

        void SaveDraft()
        {
            if (!SameSetup()) return;
            string title = name.Text.Trim();
            if (string.IsNullOrEmpty(title) || title.Any(char.IsControl))
            {
                Tell("Enter a workspace name.");
                name.Focus();
                return;
            }
            if (layouts.Any(l => l != previous && l.Name.Equals(title, StringComparison.OrdinalIgnoreCase)))
            {
                Tell("This name is taken. Choose another name.");
                return;
            }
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
            Actions.IsEnabled = editor.LayoutArea.IsEnabled = Footer.IsEnabled = false;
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
                Actions.IsEnabled = editor.LayoutArea.IsEnabled = Footer.IsEnabled = true;
            }
        }

        var refresh = Command("Refresh", async () => await Refresh(editor.Result));
        refresh.ToolTip = "Find open windows and replace matching positions and states with their current values.";
        Actions.Children.Add(refresh);
        editor.Loaded += (_, _) => name.Focus();
        await Refresh(profile?.Windows ?? [], false);
    }
}
