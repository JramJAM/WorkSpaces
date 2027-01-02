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
            Check(SidebarOnLeft(), "GTK Windows panel starts on the left");
            Focus(ui.Editor!.MoveSidebar);
            gtk_button_clicked(ui.Editor.MoveSidebar);
            await Render(ui, "editor-sidebar-right");
            Check(!SidebarOnLeft() && gtk_widget_is_focus(ui.Editor.MoveSidebar) && !ui.HasUnsavedChanges &&
                ui.Editor.Result.SequenceEqual(windows), "GTK Windows panel changes sides and keeps focus and draft");

            var editor = ui.Editor!;
            Check(gtk_widget_get_mapped(editor.PopOut) && gtk_widget_get_can_focus(editor.PopOut) &&
                gtk_widget_translate_coordinates(editor.PopOut, Content(ui), 0, 0, out int left, out int top) &&
                left >= 0 && left + gtk_widget_get_allocated_width(editor.PopOut) <= 1024 && top is > 0 and < 240,
                "GTK Pop Out is visible and keyboard accessible at compact size");
            gtk_button_clicked(editor.PopOut);
            var detached = editor.CanvasWindow;
            await Render(ui, "editor-detached-controls");
            Check(detached != 0 && !gtk_window_get_modal(detached) && gtk_window_get_resizable(detached) &&
                gtk_widget_get_toplevel(editor.Board) == detached && gtk_widget_get_mapped(editor.Board) &&
                gtk_widget_get_toplevel(editor.DisplayChoice) == ui.Window && gtk_widget_get_sensitive(editor.DisplayChoice) &&
                editor.Result.SequenceEqual(windows) && !ui.HasUnsavedChanges,
                "GTK detached canvas is a modeless resizable window sharing the main draft");
            gtk_window_resize(detached, 760, 460);
            await Render(ui, "editor-detached", detached);
            gtk_combo_box_set_active(editor.DisplayChoice, 1);
            Check(editor.Result[0].Screen == second && editor.Nudge(10, 0) &&
                Marshal.PtrToStringUTF8(gtk_label_get_text(editor.PositionLabel))!.Contains("X 10") &&
                store.Load()[0].Windows.SequenceEqual(windows),
                "GTK main display choice and detached canvas update the same unsaved placement");
            var modified = editor.Result;
            gtk_button_clicked(ui.EditorControls.Mode);
            await Render(ui, "editor-detached-mode", detached);
            Check(editor.CanvasWindow == detached && editor.Result.SequenceEqual(modified),
                "GTK appearance change preserves detached canvas and placement");
            gtk_window_close(detached);
            await Render(ui, "editor-redocked");
            Check(editor.CanvasWindow == 0 && gtk_widget_get_toplevel(editor.Board) == ui.Window &&
                gtk_widget_get_mapped(editor.Board) && editor.Result.SequenceEqual(modified) && ui.HasUnsavedChanges,
                "GTK closing the detached window docks the live canvas and retains edits");
            Check(ui.EditorKey('P', 5) && editor.CanvasWindow != 0, "GTK Ctrl+Shift+P detaches the canvas");
            gtk_button_clicked(editor.PopOut);
            Check(editor.CanvasWindow == 0 && editor.Result.SequenceEqual(modified), "GTK repeated Pop Out and Dock keep edits");
            editor.ResetWindow();
            Check(!ui.HasUnsavedChanges, "GTK reset after docking returns to the original placement");
            gtk_button_clicked(editor.PopOut);
            await ui.Edit(saved, windowIndex: 2, preset: 2);
            Check(editor.CanvasWindow == 0 && ui.Editor != editor, "GTK changing drafts closes the old canvas");
            await Render(ui, "editor-sidebar-retained");
            Check(!SidebarOnLeft(), "GTK remembers the panel side when reopening the editor");
            gtk_button_clicked(ui.Editor!.MoveSidebar);
            await Render(ui, "editor-sidebar-left");
            Check(SidebarOnLeft(), "GTK Windows panel returns to the left");
            var arranged = ui.Editor!.Result;
            Check(arranged[2].Bounds == windows[0].Bounds && arranged[0].Bounds == windows[1].Bounds &&
                arranged[1].Bounds == windows[2].Bounds && ui.HasUnsavedChanges &&
                store.Load()[0].Windows.SequenceEqual(windows), "GTK shortcut arranges the chosen window first in a draft");
            Check(ui.EditorKey(0xffbf, 0) && gtk_widget_is_focus(ui.NameEntry), "GTK F2 starts inline rename");
            gtk_entry_set_text(ui.NameEntry, "Discarded name");
            Check(ui.EditorKey(0xff1b, 0) && Read(ui.NameEntry) == saved.Name &&
                ui.Editor.Result.SequenceEqual(arranged), "GTK Escape cancels only the rename");
            editor = ui.Editor!;
            gtk_button_clicked(editor.PopOut);
            ui.Home();
            Check(editor.CanvasWindow == 0 && store.Load()[0].Windows.SequenceEqual(windows),
                "GTK leaving the editor closes its detached canvas without saving");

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
            editor = ui.Editor!;
            gtk_button_clicked(editor.PopOut);
            Check(ui.EditorKey('s', 4) && editor.CanvasWindow == 0 && ui.HomeVisible && store.Load()[0].Name == "Planning" &&
                fake.Moves == 0 && fake.Launches == 0, "GTK Ctrl+S saves a renamed draft without changing the desktop");
        }
        finally { gtk_widget_destroy(ui.Window); }
        var closing = new MainWindow(store, fake, true);
        try
        {
            await closing.Edit(closing.Layouts[0]);
            gtk_button_clicked(closing.Editor!.PopOut);
        }
        finally { gtk_widget_destroy(closing.Window); }
        Check(closing.Editor!.CanvasWindow == 0, "GTK parent shutdown closes a detached canvas");
    }
}
