// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using static Jam.Gtk;

namespace Jam;

internal sealed partial class MainWindow
{
    [DllImport(LIB)] static extern nint gtk_file_chooser_dialog_new(string title, nint parent, int action,
        string cancel, int no, string add, int yes, nint end);
    [DllImport(LIB)] static extern void gtk_file_chooser_set_select_multiple(nint chooser, bool multiple);
    [DllImport(LIB)] static extern nint gtk_file_chooser_get_filenames(nint chooser);
    [DllImport(LIB)] static extern nint gtk_file_filter_new();
    [DllImport(LIB)] static extern void gtk_file_filter_set_name(nint filter, string name);
    [DllImport(LIB)] static extern void gtk_file_filter_add_pattern(nint filter, string pattern);
    [DllImport(LIB)] static extern void gtk_file_chooser_add_filter(nint chooser, nint filter);
    [DllImport(Glib)] static extern void g_slist_free(nint list);
    [DllImport(LIB)] static extern nint gtk_css_provider_new();
    [DllImport(LIB)] static extern bool gtk_css_provider_load_from_data(nint css, string data, nint size, nint error);
    [DllImport(LIB)] static extern void gtk_style_context_add_provider(nint context, nint provider, uint priority);
    [DllImport(LIB)] static extern nint gtk_label_get_text(nint label);

    Action? returnToEditor;
    internal nint ThemesDone { get; private set; }

    void EditorThemes()
    {
        // Keep the draft, its undo baseline and the actual controls alive while
        // the user browses, imports and applies themes. Never rescan on return.
        var editorPage = page;
        var previous = back;
        var message = Marshal.PtrToStringUTF8(gtk_label_get_text(status));
        gtk_widget_hide(editorPage);
        page = Gtk.Box(true, 14);
        Style(page, "page");
        Pack(pages, page, true);
        returnToEditor = () =>
        {
            gtk_widget_destroy(page);
            page = editorPage;
            back = previous;
            returnToEditor = null;
            Show(page);
            Focus(EditorControls.Palette);
            Tell(store.Appearance.Warning ?? message ?? "");
        };
        Themes();
    }

    internal void Themes() => ShowThemes(false);

    void ShowThemes(bool manage)
    {
        var library = store.Appearance.Library;
        Action done = returnToEditor ?? Home;
        var actions = Header(manage ? "Add or remove themes" : "Appearance", manage ? Themes : done,
            keepEditor: returnToEditor != null);
        var list = Gtk.Box(true, 14);
        Margin(list, 4);
        Pack(page, Scroll(list), true);
        var selected = new HashSet<ColorTheme>();
        if (manage)
        {
            Pack(actions, Button("Add from JSON…", Import));
            Pack(actions, Button("Remove selected", () =>
            {
                if (selected.Count == 0) { Tell("Check the themes to remove first."); return; }
                if (!Message(Window, $"Remove {Count(selected.Count, "theme")} from JAM WorkSpaces?", true)) return;
                try
                {
                    library.Save(library.Themes.Except(selected).ToArray());
                    if (Appearance.Choice.Theme is { } current && selected.Contains(current))
                        Appearance.Choose(new());
                    ShowThemes(true);
                }
                catch (Exception e) { ImportError(e); }
            }, "destructive-action"));
            Pack(actions, Button("Back to themes", Themes));
        }
        else
        {
            var control = Button("Add/remove themes", () => ShowThemes(true));
            Enable(control, library.Warning == null);
            Pack(actions, control);
            ThemesDone = Button("Done", done, "suggested-action");
            Pack(actions, ThemesDone);
            void Select(Appearance next)
            {
                Appearance.Choose(next);
                Themes();
            }
            Pack(list, Label("Color mode", "heading"));
            var modes = Gtk.Box(false, 12);
            gtk_box_set_homogeneous(modes, true);
            foreach (var (text, choice) in new (string, Appearance)[]
                { ("System Default", new()), ("Light", new(false)), ("Dark", new(true)) })
            {
                bool selectedMode = Appearance.Choice == choice;
                var button = Button("", () => Select(choice), selectedMode ? "suggested-action" : null);
                Clear(button);
                Style(button, "mode");
                var content = Gtk.Box(true, 10);
                var art = Gtk.Box(false, 0);
                Style(art, "mode-art");
                foreach (bool dark in new[] { choice.Dark ?? false, choice.Dark ?? true })
                {
                    var swatch = Gtk.Box(true, 0);
                    Style(swatch, dark ? "dark-sample" : "light-sample");
                    Pack(art, swatch, true);
                }
                Size(art, -1, 78);
                Pack(content, art);
                var caption = text + (selectedMode ? "  ✓" : "");
                var label = Label(caption, "section");
                gtk_widget_set_halign(label, 3);
                Pack(content, label);
                Add(button, content);
                Name(button, selectedMode ? $"{text}, selected" : text);
                Pack(modes, button, true);
            }
            Pack(list, modes);
            Pack(list, Label("Color themes", "heading"));
        }
        if (library.Themes.Length == 0)
            Pack(list, Label("Add a JSON theme or collection to use your own colors. Desktop contrast takes priority.", "card"));

        nint focus = 0;
        foreach (var theme in library.Themes)
        {
            var row = Gtk.Box(false, 12);
            Style(row, "card");
            var info = Gtk.Box(true, 4);
            Pack(info, Label(theme.Name, "heading"));
            Pack(info, Label(theme.Description, "dim-label"));
            var colors = Gtk.Box(false, 4);
            foreach (var hex in theme.Swatches.Take(5))
            {
                var chip = Label("");
                Size(chip, 36, 22);
                Tip(chip, hex);
                var css = gtk_css_provider_new();
                gtk_css_provider_load_from_data(css, $"label {{background-color: {hex}; border-radius: 4px;}}", -1, 0);
                gtk_style_context_add_provider(gtk_widget_get_style_context(chip), css, 700);
                g_object_unref(css);
                Pack(colors, chip);
            }
            Pack(info, colors);
            Pack(row, info, true);
            bool active = Appearance.Choice.Theme == theme;
            var button = manage ? Check("Remove", false, check =>
                { if (check) selected.Add(theme); else selected.Remove(theme); })
                : Button(active ? "Selected" : "Use theme", () =>
                {
                    Appearance.Choose(new(Theme: theme));
                    Themes();
                }, active ? "suggested-action" : null);
            if (active) focus = button;
            Name(button, (manage ? "Remove " : "Use ") + theme.Name);
            Pack(row, button);
            Pack(list, row);
        }
        Show(page);
        if (focus != 0) Focus(focus);
        Tell(library.Warning ?? store.Appearance.Warning ?? "");
    }

    [DllImport(LIB)] static extern void gtk_box_set_homogeneous(nint box, bool homogeneous);
    [DllImport(LIB)] static extern void gtk_widget_set_halign(nint widget, int alignment);

    void Import()
    {
        var dialog = gtk_file_chooser_dialog_new("Add themes", Window, 0, "Cancel", -6, "Add", -3, 0);
        gtk_file_chooser_set_select_multiple(dialog, true);
        var filter = gtk_file_filter_new();
        gtk_file_filter_set_name(filter, "JSON themes");
        gtk_file_filter_add_pattern(filter, "*.[jJ][sS][oO][nN]");
        gtk_file_chooser_add_filter(dialog, filter);
        var paths = new List<string>();
        if (gtk_dialog_run(dialog) == -3)
        {
            var files = gtk_file_chooser_get_filenames(dialog);
            for (var node = files; node != 0; node = Marshal.ReadIntPtr(node, IntPtr.Size))
            {
                var file = Marshal.ReadIntPtr(node);
                paths.Add(Marshal.PtrToStringUTF8(file)!);
                g_free(file);
            }
            g_slist_free(files);
        }
        gtk_widget_destroy(dialog);
        if (paths.Count > 0) _ = ImportFiles(paths.ToArray());
    }

    void ImportError(Exception e) => Tell(e is InvalidDataException ? e.Message :
        "Can't update themes. Check the files and folder permissions.");

    internal Task ImportFiles(string[] paths) => Work("Reading themes…", async token =>
    {
        try
        {
            var library = store.Appearance.Library;
            int before = library.Themes.Length;
            var batch = await Task.Run(() => library.PrepareImport(paths), token);
            token.ThrowIfCancellationRequested();
            if (batch.Themes.Length != before) library.Save(batch.Themes);
            ShowThemes(true);
            Tell($"Added {Count(batch.Themes.Length - before, "theme")}. Skipped {batch.Skipped} duplicates.");
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception e) { ImportError(e); }
    });
}
