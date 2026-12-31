// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using Jam;
using static Jam.Gtk;

static partial class Program
{
    [DllImport(LIB)] static extern bool gtk_widget_activate(nint widget);

    static async Task EditorDesignTests(string folder)
    {
        var store = new Store(folder);
        var primary = new Display("one", "Display 1", new(0, 0, 1920, 1080), true);
        var second = new Display("two", "Display 2", new(1920, 0, 1920, 1080), false);
        var windows = new[]
        {
            Sample("Atlas", 11, primary, new(0, 0, 1280, 1080)),
            Sample("Field Notes", 12, primary, new(1280, 0, 640, 540)),
            Sample("Library", 13, primary, new(1280, 540, 640, 540))
        };
        var fake = new Fake
        {
            Monitors = [primary, second],
            Open = [.. windows, Sample("Sketchpad", 14, primary, primary.Work) with { Maximized = true },
                Sample("Color Lab", 15, second, second.Work), Sample("Files", 16, second, second.Work),
                Sample("Writer", 17, primary, primary.Work), Sample("Code", 18, primary, primary.Work),
                Sample("Terminal", 19, primary, primary.Work)]
        };
        store.Save([MonitorProfiles.Create("Research", windows, true, fake.Monitors),
            MonitorProfiles.Create(new string('W', 64), [fake.Open[3]], false, fake.Monitors)]);
        var ui = new MainWindow(store, fake, true);
        try
        {
            var saved = ui.Layouts[0];
            await ui.Edit(saved);
            await Render(ui, "editor-design");
            gtk_window_resize(ui.Window, 1024, 700);
            await Render(ui, "editor-1024");
            CheckEditorHeader(ui);
            Check(gtk_widget_get_allocated_width(Content(ui)) <= 1024 &&
                gtk_widget_get_allocated_height(Content(ui)) <= 700 &&
                gtk_widget_translate_coordinates(ui.FocusCheck, Content(ui), 0, 0, out int x, out int y) &&
                x + gtk_widget_get_allocated_width(ui.FocusCheck) <= 1024 && y < 155,
                "GTK compact editor fits with a 64-character workspace in the picker");
            Check(!ui.HasUnsavedChanges && ui.Editor!.InitialPreset() == 2 &&
                ui.Editor.Result.SequenceEqual(windows), "GTK initial preset keeps positions unchanged");
            bool SidebarOnLeft() => gtk_widget_translate_coordinates(ui.Editor!.MoveSidebar, ui.Editor.QuickLayout,
                0, 0, out int offset, out _) && offset < 0;
            Check(!SidebarOnLeft(), "GTK Windows panel starts on the right");
            Focus(ui.Editor!.MoveSidebar);
            gtk_button_clicked(ui.Editor.MoveSidebar);
            await Render(ui, "editor-sidebar-left");
            Check(SidebarOnLeft() && gtk_widget_is_focus(ui.Editor.MoveSidebar) && !ui.HasUnsavedChanges &&
                ui.Editor.Result.SequenceEqual(windows), "GTK Windows panel changes sides and keeps focus and draft");

            await ui.Edit(saved, windowIndex: 2, preset: 2);
            await Render(ui, "editor-sidebar-retained");
            Check(SidebarOnLeft(), "GTK remembers the panel side when reopening the editor");
            gtk_button_clicked(ui.Editor!.MoveSidebar);
            await Render(ui, "editor-sidebar-right");
            Check(!SidebarOnLeft(), "GTK Windows panel returns to the right");
            var arranged = ui.Editor!.Result;
            Check(arranged[2].Bounds == windows[0].Bounds && arranged[0].Bounds == windows[1].Bounds &&
                arranged[1].Bounds == windows[2].Bounds && ui.HasUnsavedChanges &&
                store.Load()[0].Windows.SequenceEqual(windows), "GTK shortcut arranges the chosen window first in a draft");
            Check(ui.EditorKey(0xffbf, 0) && gtk_widget_is_focus(ui.NameEntry), "GTK F2 starts inline rename");
            gtk_entry_set_text(ui.NameEntry, "Discarded name");
            Check(ui.EditorKey(0xff1b, 0) && Read(ui.NameEntry) == saved.Name &&
                ui.Editor.Result.SequenceEqual(arranged), "GTK Escape cancels only the rename");
            ui.Home();

            await ui.Edit(saved, windowIndex: 1, rename: true);
            Check(gtk_widget_is_focus(ui.NameEntry) && !ui.HasUnsavedChanges, "GTK rename shortcut focuses the workspace name");
            gtk_entry_set_text(ui.NameEntry, ui.Layouts[1].Name);
            gtk_widget_activate(ui.NameEntry);
            Check(gtk_widget_is_focus(ui.NameEntry) && store.Load()[0].Name == saved.Name,
                "GTK rejects duplicate draft names before saving");
            gtk_entry_set_text(ui.NameEntry, "Planning");
            gtk_widget_activate(ui.NameEntry);
            Check(!gtk_widget_get_mapped(ui.NameEntry) && ui.HasUnsavedChanges &&
                ui.Editor!.Nudge(-10, 0) && ui.Editor.Result[1].Bounds.X == 1270,
                "GTK accept rename preserves the requested window selection");
            Check(ui.EditorKey('s', 4) && ui.HomeVisible && store.Load()[0].Name == "Planning" &&
                fake.Moves == 0 && fake.Launches == 0, "GTK Ctrl+S saves a renamed draft without changing the desktop");
        }
        finally { gtk_widget_destroy(ui.Window); }
    }
}
