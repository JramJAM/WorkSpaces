// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using System.Text.Json;
using static Jam.Gtk;

namespace Jam;

internal sealed partial class MainWindow
{
    [DllImport(LIB)] static extern nint gtk_file_chooser_dialog_new(string title, nint parent, int action,
        string cancel, int no, string add, int yes, nint end);
    [DllImport(LIB)] static extern void gtk_file_chooser_set_select_multiple(nint chooser, bool multiple);
    [DllImport(LIB)] static extern nint gtk_file_chooser_get_filenames(nint chooser);
    [DllImport(Glib)] static extern void g_slist_free(nint list);
    [DllImport(LIB)] static extern void gtk_file_chooser_set_current_name(nint chooser, string name);
    [DllImport(LIB)] static extern void gtk_file_chooser_set_do_overwrite_confirmation(nint chooser, bool confirm);
    [DllImport(LIB)] static extern nint gtk_file_filter_new();
    [DllImport(LIB)] static extern void gtk_file_filter_set_name(nint filter, string name);
    [DllImport(LIB)] static extern void gtk_file_filter_add_pattern(nint filter, string pattern);
    [DllImport(LIB)] static extern void gtk_file_chooser_add_filter(nint chooser, nint filter);
    [DllImport(LIB)] static extern nint gtk_menu_button_new();
    [DllImport(LIB)] static extern void gtk_menu_button_set_popup(nint button, nint popup);
    [DllImport(LIB)] static extern void gtk_menu_popup_at_pointer(nint menu, nint ev);
    [DllImport(LIB)] static extern void gtk_button_set_label(nint button, string text);
    [DllImport(LIB)] static extern void gtk_dialog_set_default_response(nint dialog, int response);
    [DllImport(LIB)] static extern nint gtk_dialog_add_button(nint dialog, string label, int response);
    [DllImport(LIB)] static extern void gtk_label_set_lines(nint label, int lines);

    internal sealed class PaletteManager
    {
        readonly MainWindow owner;
        readonly PaletteLibrary library;
        readonly nint rows = Gtk.Box(true), layout = Gtk.Box(true, 12);
        internal readonly nint Window, AddButton, ExportAll, Status = Label("");
        internal readonly List<nint> RemoveButtons = [];
        internal nint Confirmation { get; private set; }
        bool busy, closed;

        internal PaletteManager(MainWindow owner, nint parent)
        {
            this.owner = owner;
            library = owner.Appearance.Library;
            Window = owner.ThemeDialog(parent, "Add/remove themes", layout);
            gtk_window_set_default_size(Window, 545, 520);
            Connect(Window, "delete-event", new Event((_, _, _) => busy ? 1 : 0));
            On(Window, "destroy", () => closed = true);
            Pack(layout, Label("Your themes", "palette-title"));
            Pack(layout, Label("Add a JSON theme or collection. WorkSpaces skips existing IDs and leaves the original file unchanged."));
            var commands = Gtk.Box(false);
            AddButton = Button("Add themes…", async () =>
            {
                if (Choose("Add themes", 0) is { Length: > 0 } paths) await Import(paths);
            }, "suggested-action");
            ExportAll = Button("Export all…", () => Export(null));
            Pack(commands, AddButton);
            Pack(commands, ExportAll);
            Pack(layout, commands);
            gtk_widget_set_valign(rows, 1);
            gtk_widget_set_margin_end(rows, 8);
            var list = Scroll(rows);
            gtk_scrolled_window_set_policy(list, 2, 1);
            Size(list, -1, 70);
            Name(list, "Imported themes");
            Pack(layout, list, true);
            gtk_label_set_lines(Status, 3);
            gtk_label_set_ellipsize(Status, 3);
            Pack(layout, Status);
            var close = Button("Close", () => gtk_widget_destroy(Window));
            gtk_widget_set_halign(close, 2);
            Size(close, 88, -1);
            Pack(layout, close);
            Connect(Window, "key-press-event", new Event((_, ev, _) =>
            {
                if (!gdk_event_get_keyval(ev, out var key) || key != 0xff1b) return 0;
                if (!busy) gtk_widget_destroy(Window);
                return 1;
            }));
            Populate();
            Feedback(Status, library.Warning ?? "");
            Show(Window);
            Focus(AddButton);
        }

        void Populate()
        {
            Clear(rows);
            RemoveButtons.Clear();
            Enable(ExportAll, library.Themes.Count > 0);
            if (library.Themes.Count == 0) Pack(rows, Label("No themes added yet.", "dim-label"));
            foreach (var theme in library.Themes)
            {
                var row = Gtk.Box(false);
                Style(row, "palette-item");
                var title = Gtk.Box(true, 3);
                Pack(title, Line(theme.Name.ReplaceLineEndings(" "), "heading"));
                Pack(title, Line($"{theme.Mode} · {theme.Id.ReplaceLineEndings(" ")}", "dim-label"));
                Tip(title, $"{theme.Name}, {theme.Mode}\n{theme.Id}");
                Pack(row, title, true);
                nint export;
                if (library.HasPair(theme.Id))
                {
                    var menu = gtk_menu_new();
                    void Command(string text, Action click)
                    {
                        var item = gtk_menu_item_new_with_label(text);
                        gtk_menu_shell_append(menu, item);
                        On(item, "activate", click);
                    }
                    Command("Export light and dark together…", () => Export(theme, pair: true));
                    Command("Export light and dark separately…", () => Export(theme, separate: true));
                    Command($"Export {theme.Mode.ToLowerInvariant()} only…", () => Export(theme));
                    Show(menu);
                    export = gtk_menu_button_new();
                    gtk_button_set_label(export, "Export…");
                    gtk_widget_set_valign(export, 3);
                    gtk_menu_button_set_popup(export, menu);
                    gtk_widget_add_events(row, 1 << 8);
                    Connect(row, "button-press-event", new Event((_, ev, _) =>
                    {
                        if (!gdk_event_get_button(ev, out var button) || button != 3) return 0;
                        gtk_menu_popup_at_pointer(menu, ev);
                        return 1;
                    }));
                }
                else export = Button("Export theme…", () => Export(theme));
                Name(export, $"Export {theme.Name}, {theme.Mode} ({theme.Id})");
                Pack(row, export);
                var remove = Button("Remove…", () => Confirm(theme));
                Name(remove, $"Remove {theme.Name}, {theme.Mode} ({theme.Id})");
                Pack(row, remove);
                RemoveButtons.Add(remove);
                Pack(rows, row);
            }
            Show(rows);
        }

        string[] Choose(string title, int action, string? name = null)
        {
            var dialog = gtk_file_chooser_dialog_new(title, Window, action, "Cancel", -6,
                action == 0 ? "Add" : "Export", -3, 0);
            try
            {
                if (action == 0) gtk_file_chooser_set_select_multiple(dialog, true);
                if (action != 2)
                {
                    var filter = gtk_file_filter_new();
                    gtk_file_filter_set_name(filter, "JSON themes");
                    gtk_file_filter_add_pattern(filter, "*.[jJ][sS][oO][nN]");
                    gtk_file_chooser_add_filter(dialog, filter);
                }
                if (name != null)
                {
                    gtk_file_chooser_set_current_name(dialog, ThemeExports.DefaultFileName(name));
                    gtk_file_chooser_set_do_overwrite_confirmation(dialog, true);
                }
                if (owner.RunDialog(Window, dialog) != -3) return [];
                var paths = new List<string>();
                var list = gtk_file_chooser_get_filenames(dialog);
                try
                {
                    for (var node = list; node != 0; node = Marshal.ReadIntPtr(node, IntPtr.Size))
                    {
                        var path = Marshal.ReadIntPtr(node);
                        try { if (Marshal.PtrToStringUTF8(path) is string file) paths.Add(file); }
                        finally { g_free(path); }
                    }
                }
                finally { g_slist_free(list); }
                return paths.ToArray();
            }
            finally { gtk_widget_destroy(dialog); }
        }

        internal async Task Import(params string[] paths)
        {
            if (busy) return;
            busy = true;
            Enable(layout, false);
            Feedback(Status, "Adding themes…");
            var before = library.Themes;
            try
            {
                var result = await library.ImportAsync(paths);
                if (closed) return;
                Feedback(Status, result);
                if (before != library.Themes) Populate();
            }
            finally
            {
                busy = false;
                if (!closed) { Enable(layout, true); Focus(AddButton); }
            }
        }

        void Export(AppPalette? theme, bool pair = false, bool separate = false)
        {
            string title = theme == null ? "Export whole collection" : separate ? "Export light and dark separately" :
                pair ? "Export light and dark together" : "Export theme";
            string name = theme == null ? "My themes" : !pair && library.HasPair(theme.Id) ?
                $"{theme.Name} {theme.Mode}" : theme.Name;
            string? path = (separate ? Choose(title, 2) : Choose(title, 1, name)).FirstOrDefault();
            if (path == null) return;
            try
            {
                if (theme == null) library.ExportAll(path);
                else if (separate) library.ExportSeparate(theme.Id, path);
                else library.Export(theme.Id, path, pair);
                Feedback(Status, separate ? "Exported light and dark to separate files." :
                    $"Exported {Path.GetFileName(path)}.");
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or
                ArgumentException or NotSupportedException or JsonException)
            {
                Feedback(Status, $"Could not export. {ex.Message}");
            }
        }

        void Confirm(AppPalette theme)
        {
            var dialog = Confirmation = gtk_dialog_new_with_buttons("Remove theme", Window, 3, "Cancel", -6, 0);
            gtk_dialog_add_button(dialog, "Remove", -3);
            gtk_dialog_set_default_response(dialog, -6);
            gtk_window_set_default_size(dialog, 420, -1);
            var text = Label($"Remove {theme.Name} ({theme.Mode})?\n{theme.Id}\nThe original file stays unchanged." +
                (library.Selected == theme ? " WorkSpaces will use System Default." : ""));
            Margin(text, 16);
            Pack(gtk_dialog_get_content_area(dialog), text);
            Show(dialog);
            var result = owner.RunDialog(Window, dialog);
            Confirmation = 0;
            if (closed) return;
            gtk_widget_destroy(dialog);
            if (result != -3) return;
            Feedback(Status, library.Remove(theme.Id));
            Populate();
            Focus(AddButton);
        }
    }
}
