// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using Jam;
using static Jam.Gtk;

static partial class Program
{
    // GTK draws its own title bar and shadows on Wayland. Test the usable
    // content area in the same coordinates that gtk_window_resize requests.
    [DllImport(LIB)] static extern nint gtk_bin_get_child(nint widget);
    static nint Content(MainWindow ui) => gtk_bin_get_child(ui.Window);
    [DllImport(LIB)] static extern void gtk_entry_set_text(nint entry, string value);
    [DllImport(LIB)] static extern int gtk_widget_get_allocated_width(nint widget);
    [DllImport(LIB)] static extern int gtk_widget_get_allocated_height(nint widget);
    [DllImport(LIB)] static extern bool gtk_widget_get_can_focus(nint widget);
    [DllImport(LIB)] static extern bool gtk_widget_get_sensitive(nint widget);
    [DllImport(LIB)] static extern bool gtk_widget_is_focus(nint widget);
    [DllImport(LIB)] static extern void gtk_widget_draw(nint widget, nint cr);
    [DllImport(LIB)] static extern void gtk_container_check_resize(nint container);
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
        for (int i = 0; i < 60 && ui.Appearance.IsFading; i++) await Task.Delay(25);
        var window = popup == 0 ? ui.Window : popup;
        Check(gtk_widget_get_mapped(window), name + " mapped");
        if (Environment.GetEnvironmentVariable("JAM_WS_TEST_OUTPUT") is not { } folder) return;
        var path = Path.Combine(folder, name + ".png");
        if (File.Exists(path)) throw new IOException("Choose an empty output directory.");
        // The responsive header may have requested one last allocation on the idle queue.
        gtk_container_check_resize(window);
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
            Check(gtk_widget_translate_coordinates(button, Content(ui), 0, 0, out int x, out int y),
                "GTK editor command is part of this window");
            return (x, x + gtk_widget_get_allocated_width(button), y + gtk_widget_get_allocated_height(button) / 2);
        }
        var a = Bounds(refresh);
        var b = Bounds(mode);
        var c = Bounds(palette);
        int width = gtk_widget_get_allocated_width(Content(ui));
        Check(a.Left >= 0 && a.Right <= width && b.Left >= 0 && b.Right < c.Left && c.Right <= width &&
            a.Center > b.Center && Math.Abs(b.Center - c.Center) <= 1,
            "GTK editor places mode and palette on the menu bar above the workspace commands");
    }

    static void EditorAppearance(MainWindow ui)
    {
        var editor = ui.Editor!;
        var draft = editor.Result;
        var title = Read(ui.NameEntry);
        var focus = Active(ui.FocusCheck);
        var (palette, mode, _) = ui.EditorControls;
        var library = ui.Appearance.Library;
        var previous = library.Mode;
        gtk_button_clicked(mode);
        Check(library.Mode != previous, "GTK editor switches color mode");
        gtk_button_clicked(palette);
        Check(gtk_widget_get_mapped(editor.Widget) && gtk_widget_get_mapped(ui.ThemesDone) &&
            ui.HasUnsavedChanges, "GTK appearance keeps the draft protected from accidental close");
        gtk_button_clicked(ui.Picker!.Cards[1].Variant);
        gtk_button_clicked(ui.Picker.Cards[1].Button);
        Check(library.Selected != null, "GTK editor applies a paired preview");
        library.Switch(previous);
        gtk_button_clicked(ui.ThemesDone);
        Check(ui.Editor == editor && gtk_widget_get_mapped(editor.Widget) && gtk_widget_is_focus(palette) &&
            ui.HasUnsavedChanges && draft.SequenceEqual(editor.Result) && title == Read(ui.NameEntry) &&
            focus == Active(ui.FocusCheck), "GTK appearance restores editor focus, unsaved fields and geometry");
    }

    static async Task GalleryTests(string folder)
    {
        var store = new Store(folder);
        var source = GallerySamples();
        Layout[] samples = [.. source, source[2] with { Name = "Planning" }, source[1] with { Name = "Photo review" },
            source[0] with { Name = "Meetings" }, source[1] with { Name = "Audio editing" },
            source[3] with { Name = "Bookkeeping", Monitors = ["Offline"] }];
        store.Save(samples);
        var fake = new Fake { Open = [] };
        var ui = new MainWindow(store, fake, true);
        (int X, int Y) Position(int i)
        {
            if (!gtk_widget_translate_coordinates(ui.Cards[i].Card, Content(ui), 0, 0, out int x, out int y))
                throw new Exception("Gallery card not mapped");
            return (x, y);
        }
        async Task Complete()
        {
            for (int i = 0; i < 100 && ui.Busy; i++) await Task.Delay(30);
            Check(!ui.Busy, "GTK card action completed");
        }
        async Task Click(nint button)
        {
            gtk_button_clicked(button);
            await Complete();
        }
        try
        {
            await Render(ui, "workbench");
            Check(ui.Browser.List && ui.Browser.Details && ui.Split != 0 && ui.Cards.Count == samples.Length &&
                gtk_widget_get_mapped(ui.DetailsPreview) && gtk_widget_get_allocated_height(ui.DetailsPreview) >= 240 &&
                gtk_widget_get_mapped(ui.Cards[0].Apply) && !gtk_widget_get_mapped(ui.Cards[1].Apply) &&
                gtk_paned_get_position(ui.Split) < gtk_widget_get_allocated_width(Content(ui)) / 3,
                "GTK opens with a compact navigator, expanded preview and selected workspace actions");
            await Click(ui.SelectButtons[1]);
            Check(ui.Browser.Selected == ui.Layouts[1] && gtk_widget_get_mapped(ui.Cards[1].Apply) &&
                !gtk_widget_get_mapped(ui.Cards[0].Apply) && fake.Moves == 0 && fake.Launches == 0,
                "GTK switching workspace switches commands without moving windows");
            await Click(ui.SelectButtons[0]);
            store.Appearance.Select(store.Appearance.Themes.Single(t => t.Name == "Sky" && t.Dark).Id);
            await Render(ui, "workbench-dark");
            store.Appearance.Switch(AppAppearance.System);
            await Click(ui.GalleryButton);
            await Render(ui, "gallery");
            store.Appearance.Select(store.Appearance.Themes.Single(t => t.Name == "Sky" && t.Dark).Id);
            await Render(ui, "gallery-dark");
            store.Appearance.Switch(AppAppearance.System);
            Check(ui.Cards.Count == 9 && Position(0).X < Position(1).X && Position(0).Y == Position(2).Y &&
                Position(3).Y > Position(0).Y, "GTK gallery lays out three workspaces side by side");
            Check(ui.HomeKey(0xff54, 0) && ui.Browser.Selected == ui.Layouts[3] &&
                ui.HomeKey(0xff50, 0) && ui.Browser.Selected == ui.Layouts[0], "GTK gallery keyboard navigation");
            Check(ui.HomeKey(0xffc1, 0), "F4 opens details");
            await Render(ui, "workspace-details");
            Check(ui.Split != 0 && ui.PlacementButtons.Count == 3 && ui.PresetButtons.Count == 4 &&
                gtk_widget_get_sensitive(ui.PresetButtons[2]) && !gtk_widget_get_sensitive(ui.PresetButtons[3]),
                "GTK details show selected profile and enable only applicable presets");
            int position = gtk_paned_get_position(ui.Split);
            gtk_paned_set_position(ui.Split, position - 30);
            await Task.Delay(100);
            Check(gtk_paned_get_position(ui.Split) == position - 30, "GTK details divider resizes");
            gtk_paned_set_position(ui.Split, position);
            await Click(ui.DetailsButton);
            await Render(ui, "workspace-list");
            Check(ui.Split == 0 && ui.Browser.List && Position(0).Y < Position(1).Y, "GTK full list");
            await Click(ui.SelectButtons[1]);
            Check(ui.Browser.Selected == ui.Layouts[1], "GTK list selects without opening the editor");
            await Click(ui.SortButton);
            Check(ui.Browser.Sort == 1 && ui.Browser.Selected == ui.Layouts[1], "GTK sort preserves selection");
            gtk_combo_box_set_active(ui.FilterChoice, 1);
            Check(ui.Cards.Count == samples.Count(l => l.FocusMode), "GTK Focus filter");
            Check(ui.HomeKey('f', 4) && gtk_widget_is_focus(ui.SearchEntry), "Ctrl+F focuses search");
            gtk_entry_set_text(ui.SearchEntry, "no results");
            Check(ui.Cards.Count == 0 && ui.Browser.Selected == null, "GTK empty search clears selection");
            gtk_entry_set_text(ui.SearchEntry, "journal");
            Check(ui.Cards.Count == 2 && ui.HomeKey(0xff54, 0) && gtk_widget_is_focus(ui.SelectButtons[0]),
                "GTK app search and result focus");
            Check(ui.HomeKey(0xff1b, 0) && ui.Cards.Count == 9, "Escape clears filters");
            await Click(ui.SortButton);
            await Click(ui.SortButton);
            await Click(ui.SelectButtons[0]);
            await Click(ui.DetailsButton);
            gtk_window_resize(ui.Window, 1024, 700);
            await Render(ui, "workspace-details-small");
            Check(gtk_widget_get_allocated_width(Content(ui)) <= 1024 && gtk_widget_get_allocated_height(Content(ui)) <= 700 &&
                gtk_widget_translate_coordinates(ui.PresetButtons[3], Content(ui), 0, 0, out int right, out int bottom) &&
                right + gtk_widget_get_allocated_width(ui.PresetButtons[3]) <= 1024 &&
                bottom + gtk_widget_get_allocated_height(ui.PresetButtons[3]) <= 700,
                "GTK compact details fit beside the list");
            await Click(ui.PresetButtons[1]);
            Check(ui.Editor!.HasChanges && fake.Moves == 0 && fake.Launches == 0 &&
                store.Load()[0].Name == samples[0].Name, "GTK shortcut opens a draft only");
            ui.Home();
            await Click(ui.PlacementButtons[1]);
            Check(ui.Editor != null && !ui.Editor.HasChanges && fake.Moves == 0, "GTK placement opens an unmodified draft");
            ui.Home();
            Check(ui.HomeKey('g', 0) && !ui.Browser.List, "G selects gallery view");
            await Render(ui, "gallery-small");
            gtk_window_resize(ui.Window, 1280, 800);
            await Task.Delay(220);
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
            int width = gtk_widget_get_allocated_width(Content(ui)), height = gtk_widget_get_allocated_height(Content(ui));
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
            Check(ui.HomeKey(0xff0d, 0), "GTK Enter applies the selected workspace");
            await Complete();
            Check(fake.Moves == 9 && ui.HomeKey(0xff0d, 0), "GTK Enter on an applied workspace runs Undo");
            await Complete();
            Check(fake.Moves == 12, "GTK keyboard Undo restores the saved positions");
            gtk_window_resize(ui.Window, 580, 560);
            await Render(ui, "gallery-narrow");
            Check(Position(0).X == Position(1).X && Position(0).Y < Position(1).Y &&
                gtk_widget_get_allocated_width(ui.Cards[0].Card) < gtk_widget_get_allocated_width(Content(ui)),
                "narrow GTK gallery reflows into one column");
            Check(ui.HomeKey('l', 0), "L reopens the list");
            await Render(ui, "workspace-details-narrow");
            Check(gtk_widget_translate_coordinates(ui.PlacementButtons[0], Content(ui), 0, 0, out _, out int placementY) &&
                placementY > Position(0).Y + gtk_widget_get_allocated_height(ui.Cards[0].Card),
                "GTK narrow details stack below the list");
            Check(ui.HomeKey(0xffbf, 0), "F2 starts rename from the list");
            await Complete();
            Check(gtk_widget_is_focus(ui.NameEntry) && Read(ui.NameEntry) == samples[1].Name &&
                !ui.HasUnsavedChanges, "GTK rename focuses the selected saved name");
        }
        finally { gtk_widget_destroy(ui.Window); }
    }

    static async Task SavedWaylandLayout(string folder)
    {
        var store = new Store(folder);
        var first = D with { Handle = -4 };
        var latest = first with { Bounds = new Box(120, 90, 600, 450) };
        var layout = MonitorProfiles.Create("Planning", [first], false, [MainScreen]);
        layout = MonitorProfiles.Save(layout, [latest], [MainScreen, Left]);
        store.Save([layout, MonitorProfiles.Create("Legacy", [A], false, [Left])]);
        var fake = new Fake();
        var ui = new MainWindow(store, fake);
        try
        {
            await Render(ui, "wayland-disconnected");
            Check(ui.Cards.All(c => gtk_widget_get_sensitive(c.Edit) && !gtk_widget_get_sensitive(c.Apply) &&
                !gtk_widget_get_sensitive(c.QuickUpdate)) && !ui.HomeKey('n', 4),
                "Wayland allows saved edits without enabling live actions");
            await ui.Run(ui.Layouts[1]);
            await ui.QuickUpdate(ui.Layouts[1]);
            Check(fake.Moves == 0 && fake.Launches == 0 && fake.Delay == 0, "no offline desktop operations");
            await ui.Edit(ui.Layouts[0]);
            Check(ui.RefreshDraft == null && !gtk_widget_get_sensitive(ui.EditorControls.Refresh) &&
                ui.Editor!.Result.Single() == latest && ui.Editor.Nudge(10, 0), "offline editor uses saved geometry");
            ui.SaveDraft!();
            var saved = store.Load();
            Check(saved[0].Windows.Single() == (latest with { Bounds = latest.Bounds with { X = 130 } }) &&
                saved[0].Monitors!.SequenceEqual(layout.Monitors!) && saved[0].Profiles!.Single().Windows.Single() == first &&
                saved[1].Windows.Single() == A, "offline edits preserve unused displays, other profiles and X11 windows");
        }
        finally { gtk_widget_destroy(ui.Window); }
    }

    static async Task ConnectedWaylandLayout(string folder)
    {
        var store = new Store(folder);
        var desktop = GnomeTests.ApprovedDesktop();
        var ui = new MainWindow(store, desktop);
        try
        {
            var before = desktop.Scan();
            await ui.Edit(null, true);
            gtk_entry_set_text(ui.NameEntry, "Studio");
            Check(ui.Editor!.Result.Length == 2 && ui.Editor.Nudge(10, 0), "GTK captures approved native windows");
            ui.SaveDraft!();
            var layout = ui.Layouts.Single();
            await ui.Run(layout);
            Check(desktop.Scan()[0].Bounds != before[0].Bounds, "GTK applies a native layout");
            await ui.Run(layout);
            Check(desktop.Scan().SequenceEqual(before), "GTK Undo restores native windows");
            await ui.QuickUpdate(layout);
            await ui.Edit(ui.Layouts.Single());
            Check(ui.Editor!.Nudge(20, 0), "draft ready before access ends");
            var draft = ui.Editor.Result;
            desktop.Revoke();
            await ui.RefreshDraft!();
            Check(ui.RefreshDraft == null && !gtk_widget_get_sensitive(ui.EditorControls.Refresh) &&
                ui.Editor.Result.SequenceEqual(draft), "losing access disables Refresh and preserves the draft");
            ui.SaveDraft!();
            // MonitorBounds describes the live GTK display and is never serialized.
            var persisted = draft.Select(w => w with { Screen = w.Screen with { MonitorBounds = null } });
            Check(store.Load().Single().Windows.SequenceEqual(persisted) && !gtk_widget_get_sensitive(ui.Cards.Single().Apply),
                "draft remains savable after revocation and Apply stays disabled");
        }
        finally { gtk_widget_destroy(ui.Window); }
    }

    static void Gui(bool dialogsOnly = false)
    {
        if (!gtk_init_check(0, 0)) throw new Exception("No GTK display");
        if (Environment.GetEnvironmentVariable("GDK_BACKEND") == "wayland")
            Check(MainWindow.DisplayType == "GdkWaylandDisplay" && Environment.GetEnvironmentVariable("DISPLAY") == null,
                "native GTK Wayland without DISPLAY");
        else if (Environment.GetEnvironmentVariable("GDK_BACKEND") == "x11")
            Check(MainWindow.DisplayType == "GdkX11Display", "native GTK X11");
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
                    if (MainWindow.DisplayType == "GdkWaylandDisplay")
                    {
                        await SavedWaylandLayout(Path.Combine(root.FullName, "wayland"));
                        await ConnectedWaylandLayout(Path.Combine(root.FullName, "gnome"));
                    }
                    await GalleryTests(Path.Combine(root.FullName, "gallery"));
                    await EditorDesignTests(Path.Combine(root.FullName, "editor-design"));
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
                    await TestPalettePicker(ui, root.FullName);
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
