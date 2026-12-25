// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using Jam;
using static Jam.Gtk;

static partial class Program
{
    [DllImport(LIB)] static extern void gtk_entry_set_text(nint entry, string value);
    [DllImport(LIB)] static extern int gtk_widget_get_allocated_width(nint widget);
    [DllImport(LIB)] static extern int gtk_widget_get_allocated_height(nint widget);
    [DllImport(LIB)] static extern bool gtk_widget_get_can_focus(nint widget);
    [DllImport(LIB)] static extern bool gtk_widget_get_sensitive(nint widget);
    [DllImport(LIB)] static extern bool gtk_widget_is_focus(nint widget);
    [DllImport(LIB)] static extern void gtk_widget_draw(nint widget, nint cr);
    [DllImport(LIB)] static extern void gtk_button_clicked(nint button);
    [DllImport(LIB)] static extern void gtk_window_resize(nint window, int width, int height);
    [DllImport(LIB)] static extern bool gtk_widget_translate_coordinates(nint from, nint to, int x, int y, out int left, out int top);
    [DllImport(LIB)] static extern void gtk_combo_box_popup(nint combo);
    [DllImport(LIB)] static extern void gtk_combo_box_popdown(nint combo);
    [DllImport(LIB)] static extern nint gtk_combo_box_get_popup_accessible(nint combo);
    [DllImport(LIB)] static extern nint gtk_accessible_get_widget(nint accessible);
    [DllImport(LIB)] static extern nint gtk_widget_get_toplevel(nint widget);
    [DllImport("libcairo.so.2")] static extern nint cairo_image_surface_create(int format, int width, int height);
    [DllImport("libcairo.so.2")] static extern nint cairo_create(nint surface);
    [DllImport("libcairo.so.2")] static extern int cairo_surface_write_to_png(nint surface, string path);
    [DllImport("libcairo.so.2")] static extern void cairo_destroy(nint context);
    [DllImport("libcairo.so.2")] static extern void cairo_surface_destroy(nint surface);

    // Render only our synthetic widget tree, never the desktop or another window.
    static async Task Render(MainWindow ui, string name, nint popup = 0)
    {
        await Task.Delay(260);
        var window = popup == 0 ? ui.Window : popup;
        Check(gtk_widget_get_mapped(window), name + " mapped");
        if (Environment.GetEnvironmentVariable("JAM_WS_TEST_OUTPUT") is not { } folder) return;
        var path = Path.Combine(folder, name + ".png");
        if (File.Exists(path)) throw new IOException("Choose an empty output directory.");
        nint surface = cairo_image_surface_create(0, gtk_widget_get_allocated_width(window),
            gtk_widget_get_allocated_height(window));
        nint context = cairo_create(surface);
        try
        {
            gtk_widget_draw(window, context);
            Check(cairo_surface_write_to_png(surface, path) == 0, name + " rendered");
        }
        finally { cairo_destroy(context); cairo_surface_destroy(surface); }
    }

    static void CheckEditorHeader(MainWindow ui)
    {
        var (palette, mode, refresh) = ui.EditorControls;
        (int Left, int Right, int Center) Bounds(nint button)
        {
            Check(gtk_widget_get_mapped(button) && gtk_widget_get_can_focus(button), "GTK editor command is focusable");
            Check(gtk_widget_translate_coordinates(button, ui.Window, 0, 0, out int x, out int y),
                "GTK editor command is part of this window");
            return (x, x + gtk_widget_get_allocated_width(button), y + gtk_widget_get_allocated_height(button) / 2);
        }
        var a = Bounds(palette);
        var b = Bounds(mode);
        var c = Bounds(refresh);
        Check(a.Left >= 0 && a.Right < b.Left && b.Right < c.Left && c.Right <= gtk_widget_get_allocated_width(ui.Window) &&
            Math.Abs(a.Center - c.Center) <= 1 && Math.Abs(b.Center - c.Center) <= 1,
            "GTK palette and color mode sit together immediately before Refresh");
    }

    static void EditorAppearance(MainWindow ui)
    {
        var editor = ui.Editor!;
        var draft = editor.Result;
        var title = Read(ui.NameEntry);
        var focus = Active(ui.FocusCheck);
        var (palette, mode, _) = ui.EditorControls;
        var previous = ui.Appearance.Choice;
        if (ui.Appearance.Contrast)
            Check(!gtk_widget_get_sensitive(mode), "GTK editor honors desktop contrast");
        else
        {
            gtk_button_clicked(mode);
            Check(ui.Appearance.Choice != previous, "GTK editor switches color mode");
        }
        gtk_button_clicked(palette);
        Check(!gtk_widget_get_mapped(editor.Widget) && gtk_widget_get_mapped(ui.ThemesDone) &&
            ui.HasUnsavedChanges, "GTK appearance keeps the draft protected from accidental close");
        ui.Appearance.Choose(previous);
        ui.Themes();
        gtk_button_clicked(ui.ThemesDone);
        Check(ui.Editor == editor && gtk_widget_get_mapped(editor.Widget) && gtk_widget_is_focus(palette) &&
            ui.HasUnsavedChanges && draft.SequenceEqual(editor.Result) && title == Read(ui.NameEntry) &&
            focus == Active(ui.FocusCheck), "GTK appearance restores editor focus, unsaved fields and geometry");
    }

    static async Task GalleryTests(string folder)
    {
        var store = new Store(folder);
        var samples = GallerySamples();
        store.Save(samples);
        var fake = new Fake { Open = [] };
        var ui = new MainWindow(store, fake, true);
        (int X, int Y) Position(int i)
        {
            if (!gtk_widget_translate_coordinates(ui.Cards[i].Card, ui.Window, 0, 0, out int x, out int y))
                throw new Exception("Gallery card not mapped");
            return (x, y);
        }
        async Task Click(nint button)
        {
            gtk_button_clicked(button);
            for (int i = 0; i < 100 && ui.Busy; i++) await Task.Delay(30);
            Check(!ui.Busy, "GTK card action completed");
        }
        try
        {
            await Render(ui, "gallery");
            Check(ui.Cards.Count == 4 && Position(0).X < Position(1).X && Position(0).Y == Position(1).Y &&
                Position(2).Y > Position(0).Y, "GTK gallery lays out multiple workspaces side by side");
            await Click(ui.Cards[1].Preview);
            Check(ui.Editor!.Result.SequenceEqual(samples[1].Windows) && !ui.Editor.HasChanges &&
                fake.Moves == 0 && fake.Launches == 0, "GTK preview opens the correct saved draft with all apps closed");
            ui.Home();
            fake.Open = [D, C, E];
            await Click(ui.Cards[0].Edit);
            Check(ui.Editor!.Result.SequenceEqual(MonitorProfiles.Select(samples[0], fake.Monitors).Windows) &&
                !ui.Editor.HasChanges, "GTK Edit uses the matching profile");
            await Render(ui, "gallery-editor");
            CheckEditorHeader(ui);
            int width = gtk_widget_get_allocated_width(ui.Window), height = gtk_widget_get_allocated_height(ui.Window);
            gtk_window_resize(ui.Window, 580, 560);
            await Render(ui, "editor-narrow");
            CheckEditorHeader(ui);
            gtk_window_resize(ui.Window, width, height);
            await Task.Delay(260);
            gtk_entry_set_text(ui.NameEntry, "Draft");
            EditorAppearance(ui);
            Check(!ui.Editor.HasChanges && store.Load()[0].Name == samples[0].Name,
                "GTK appearance keeps a name-only draft separate from the saved layout");
            ui.Home();
            fake.Open = [A, B, C];
            await Click(ui.Cards[1].Apply);
            Check(fake.Moves == 3 && ui.HomeVisible, "GTK Apply acts on its card directly");
            await Click(ui.Cards[1].Apply);
            Check(fake.Moves == 6 && ui.HomeVisible, "GTK Undo restores that card");
            gtk_window_resize(ui.Window, 580, 560);
            await Render(ui, "gallery-narrow");
            Check(Position(0).X == Position(1).X && Position(0).Y < Position(1).Y &&
                gtk_widget_get_allocated_width(ui.Cards[0].Card) < gtk_widget_get_allocated_width(ui.Window),
                "narrow GTK gallery reflows into one column");
        }
        finally { gtk_widget_destroy(ui.Window); }
    }

    static void Gui(bool dialogsOnly = false)
    {
        if (!gtk_init_check(0, 0)) throw new Exception("No GTK display");
        SynchronizationContext.SetSynchronizationContext(new GtkContext());
        var root = Directory.CreateTempSubdirectory("jam-ws-gtk-");
        try
        {
            var store = new Store(root.FullName);
            var fake = new Fake { Open = [A, B, D] };
            var ui = new MainWindow(store, fake, true);
            On(ui.Window, "destroy", gtk_main_quit);
            Exception? error = null;
            async void Exercise()
            {
                try
                {
                    await Render(ui, "empty");
                    await DialogTests(ui);
                    if (dialogsOnly) return;
                    await GalleryTests(Path.Combine(root.FullName, "gallery"));
                    if (Environment.GetEnvironmentVariable("JAM_WS_TEST_TRAY") == "1")
                    {
                        X11Tests.RequirePrivateDisplay();
                        ui.StartTray();
                        for (int i = 0; i < 40 && !ui.TrayAvailable; i++) await Task.Delay(50);
                        Check(ui.TrayAvailable, "XEmbed notification icon");
                        ui.Hide();
                        Check(!gtk_widget_get_mapped(ui.Window), "hidden to tray");
                        ui.Present();
                        await Render(ui, "restored");
                    }
                    await ui.Edit(null, true);
                    var editor = ui.Editor!;
                    Check(editor.Result.SequenceEqual(fake.Open.OrderBy(w => w.Name)), "capture all for review");
                    var draft = editor.Result;
                    await Task.Delay(250);
                    gtk_combo_box_popup(editor.QuickLayout);
                    try
                    {
                        var accessible = gtk_combo_box_get_popup_accessible(editor.QuickLayout);
                        var popup = accessible == 0 ? 0 : gtk_accessible_get_widget(accessible);
                        Check(popup != 0 && gtk_widget_get_toplevel(popup) != ui.Window, "GTK preset menu opens separately");
                        await Render(ui, "quick-layouts", gtk_widget_get_toplevel(popup));
                    }
                    finally { gtk_combo_box_popdown(editor.QuickLayout); }
                    foreach (int i in new[] { 1, 3, 0, 2 }) gtk_combo_box_set_active(editor.QuickLayout, i);
                    Check(!editor.HasChanges && editor.Result.SequenceEqual(draft) && fake.Moves == 0 &&
                        store.Load().Length == 0, "browsing and selecting GTK presets keeps the draft and desktop unchanged");
                    editor.Arrange(2);
                    Check(!editor.HasChanges, "preset with too few windows on the display changes nothing");
                    editor.Arrange(1);
                    Check(editor.HasChanges && editor.Result[0].Bounds == new Box(-1600, 0, 1600, 480) &&
                        editor.Result[1] == D && editor.Result[2].Bounds == new Box(-1600, 480, 1600, 480) &&
                        fake.Moves == 0 && store.Load().Length == 0, "GTK layout preset edits only the draft on one display");
                    editor.SetWindows(fake.Open.OrderBy(w => w.Name).ToArray(), fake.Open, false);
                    gtk_entry_set_text(ui.NameEntry, "Planning");
                    Active(ui.FocusCheck, true);
                    Check(editor.Nudge(-10, 0) && editor.HasChanges, "editor move");
                    editor.ResetWindow();
                    Check(!editor.HasChanges && editor.Nudge(-10, 0, true), "editor reset and resize");
                    await Render(ui, "editor");
                    CheckEditorHeader(ui);
                    EditorAppearance(ui);
                    await Task.Delay(260);
                    editor.BeginDrag(new(100, 100), true);
                    editor.DragToPoint(new(99, 99), false);
                    await Render(ui, "editor-guides");
                    Check(editor.Result[0] == B, "GTK resize snaps to the display and draws guides");
                    editor.DragToPoint(new(99, 99), true);
                    Check(editor.Result[0].Bounds.W < B.Bounds.W - 10 && editor.CancelGesture() &&
                        editor.Result[0].Bounds.W == B.Bounds.W - 10, "GTK Ctrl bypass and cancel restore the pre-drag draft");
                    ui.SaveDraft!();
                    var layout = store.Load().Single();
                    Check(layout.FocusMode && layout.Name == "Planning" && fake.Moves == 0 &&
                        layout.Windows[0].Bounds.W == B.Bounds.W - 10, "save and reopen without moving windows");
                    await Render(ui, "list");
                    await ui.Edit(ui.Layouts[0]);
                    fake.ScanFails = true;
                    await ui.RefreshDraft!();
                    Check(ui.Editor!.Result.SequenceEqual(layout.Windows), "failed scan keeps draft");
                    fake.ScanFails = false;
                    await ui.RefreshDraft!();
                    gtk_entry_set_text(ui.NameEntry, "Studio");
                    ui.SaveDraft!();
                    Check(store.Load().Single().Name == "Studio", "refresh and rename");
                    fake.Open = [A with { Minimized = true }, B, D, C];
                    await ui.QuickUpdate(ui.Layouts[0]);
                    Check(store.Load().Single().Windows.Single(w => w.Name == A.Name).Minimized, "quick update saves changed state");
                    await ui.Run(ui.Layouts[0]);
                    Check(fake.Moves == 3 && fake.Focused.SequenceEqual([C]), "apply and focus");
                    await ui.Run(ui.Layouts[0]);
                    Check(fake.Moves == 7 && fake.Launches == 0, "undo includes focus window");
                    var menu = ui.TrayMenu();
                    gtk_widget_destroy(menu);
                    var file = Path.Combine(root.FullName, "sample.json");
                    File.WriteAllText(file, SampleThemes()[1].Source.GetRawText());
                    ui.Themes();
                    await ui.ImportFiles([file]);
                    var theme = store.Appearance.Themes.Single();
                    ui.Appearance.Choose(new(Theme: theme));
                    ui.Themes();
                    await Render(ui, "themes");
                    ui.Appearance.Choose(new(false));
                    ui.Home();
                    await Render(ui, "light");
                    ui.Appearance.Choose(new(true));
                    await Render(ui, "dark");
                    ui.Appearance.Choose(new());
                    Check(store.Appearance.Load() == new Appearance(), "system default restored");
                    Check(!ui.Busy, "GTK commands finished");
                }
                catch (Exception e) { error = e; }
                finally { gtk_widget_destroy(ui.Window); }
            }
            Exercise();
            gtk_main();
            if (error != null) throw error;
            Check(ui.Closed, "GTK shutdown");
        }
        finally { root.Delete(true); }
    }
}
