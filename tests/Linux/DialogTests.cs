// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using Jam;
using System.Runtime.InteropServices;
using static Jam.Gtk;

static partial class Program
{
    [DllImport(LIB)] static extern bool gtk_widget_get_has_tooltip(nint widget);
    [DllImport(LIB)] static extern bool gtk_event_box_get_visible_window(nint widget);
    [DllImport(LIB)] static extern nint gtk_widget_get_window(nint widget);
    [DllImport("libgdk-3.so.0")] static extern nint gdk_window_peek_children(nint window);
    [DllImport("libgdk-3.so.0")] static extern void gdk_window_get_user_data(nint window, out nint widget);
    [DllImport("libgdk-3.so.0")] static extern void gdk_window_get_geometry(nint window, out int x, out int y, out int width, out int height);
    [DllImport(LIB)] static extern nint gtk_window_get_transient_for(nint window);
    [DllImport(LIB)] static extern bool gtk_window_get_resizable(nint window);
    [DllImport(LIB)] static extern bool gtk_window_get_modal(nint window);
    [DllImport(LIB)] static extern nint gtk_window_get_title(nint window);
    [DllImport(LIB)] static extern void gtk_window_close(nint window);
    [DllImport(LIB)] static extern nint gtk_label_get_text(nint label);
    [DllImport(LIB)] static extern bool gtk_label_get_line_wrap(nint label);
    [DllImport(LIB)] static extern bool gtk_label_get_selectable(nint label);
    [DllImport(LIB)] static extern nint gtk_scrolled_window_get_vadjustment(nint scroll);
    [DllImport(LIB)] static extern double gtk_adjustment_get_value(nint adjustment);
    [DllImport(LIB)] static extern double gtk_adjustment_get_upper(nint adjustment);
    [DllImport(LIB)] static extern double gtk_adjustment_get_page_size(nint adjustment);
    [DllImport(LIB)] static extern nint gtk_dialog_get_widget_for_response(nint dialog, int response);
    [DllImport(Gtk.Object)] static extern void g_signal_emit_by_name(nint widget, string signal);

    static async Task DialogTests(MainWindow ui)
    {
        void CheckTarget(bool narrow = false)
        {
            var (logo, target, actions) = ui.Brand;
            Check(logo != 0 && target != 0 && gtk_widget_get_mapped(target) &&
                !gtk_event_box_get_visible_window(target) && !gtk_widget_get_can_focus(target) &&
                !gtk_widget_get_has_tooltip(target), "GTK target has no visible or keyboard affordance");
            var children = gdk_window_peek_children(gtk_widget_get_window(target));
            Check(children != 0, "GTK input window exists");
            var input = Marshal.ReadIntPtr(children);
            gdk_window_get_user_data(input, out var owner);
            gdk_window_get_geometry(input, out var left, out var top, out var width, out var height);
            Check(owner == target && (left, top, width, height) == (0, 0, 8, 8),
                "GTK event coordinates use the 8px target as their origin");
            int bottom = gtk_widget_get_allocated_height(logo);
            Check(gtk_widget_translate_coordinates(actions, logo, 0, 0, out _, out var commands) &&
                (!narrow || commands > bottom), "GTK header reflows on a narrow window");
            int offset = commands > bottom ? Math.Min(8, (commands - bottom) / 2) : 8;
            Check(gtk_widget_get_allocated_width(target) == 8 && gtk_widget_get_allocated_height(target) == 8 &&
                gtk_widget_translate_coordinates(target, logo, 4, 4, out var x, out var y) &&
                x == gtk_widget_get_allocated_width(logo) / 2 && y == bottom + offset &&
                (commands <= bottom || y + 4 <= commands),
                "GTK target follows the actual logo");
        }

        const uint shift = 1, held = 257;
        const int press = 4, motion = 3, release = 7;
        bool Start() => ui.BrandPointer(press, 1, shift, 4, 4);
        bool Finish() => ui.BrandPointer(release, 1, held, 4, 4);
        CheckTarget();
        foreach (uint state in new uint[] { 0, 5, 9, 65, 129, 513, 1025, 1 << 26 | 1 })
            Check(!ui.BrandPointer(press, 1, state, 4, 4) && !Finish(), "GTK ignores other modifiers and buttons");
        Check(!ui.BrandPointer(press, 3, shift, 4, 4) && !Finish(), "GTK ignores secondary click");
        Check(Start() && ui.BrandPointer(motion, 0, held, 8, 4) && !Finish(), "GTK rejects leave and return");
        Check(Start() && ui.BrandPointer(motion, 0, 256, 4, 4) && !Finish(), "GTK rejects dropped Shift");
        Check(Start(), "GTK accepts eligible press");
        ui.Themes();
        Check(ui.Brand == default && !Finish() && !Start(), "GTK cancels when the logo goes away");
        gtk_button_clicked(ui.ThemesDone);
        int originalWidth = gtk_widget_get_allocated_width(ui.Window), originalHeight = gtk_widget_get_allocated_height(ui.Window);
        gtk_window_resize(ui.Window, 340, 520);
        await Task.Delay(200);
        CheckTarget(narrow: true);
        gtk_window_resize(ui.Window, originalWidth, originalHeight);
        await Task.Delay(160);
        CheckTarget();

        // Call the input handler with synthetic values. Exercise GTK's actual modal
        // loop and native dismissal actions without synthesizing device input.
        foreach (string action in new[] { "button", "close", "window" })
        {
            Check(Start(), "GTK accepts Shift and primary button");
            async Task Inspect()
            {
                await Task.Delay(120);
                var (dialog, text, scroll) = ui.LicenseView;
                Check(dialog != 0, "GTK opens the license");
                try
                {
                    Check(gtk_widget_get_mapped(dialog) && gtk_window_get_transient_for(dialog) == ui.Window &&
                        gtk_window_get_modal(dialog) && gtk_window_get_resizable(dialog) && !Start() &&
                        Marshal.PtrToStringUTF8(gtk_window_get_title(dialog)) == AppLicense.Title, "GTK single owned modal");
                    Check(gtk_label_get_line_wrap(text) && gtk_label_get_selectable(text) &&
                        Marshal.PtrToStringUTF8(gtk_label_get_text(text)) == AppLicense.Text, "GTK selectable verbatim terms");
                    var vertical = gtk_scrolled_window_get_vadjustment(scroll);
                    Check(gtk_adjustment_get_value(vertical) == 0 &&
                        gtk_adjustment_get_upper(vertical) > gtk_adjustment_get_page_size(vertical) &&
                        gtk_widget_get_allocated_width(text) <= gtk_widget_get_allocated_width(scroll),
                        "GTK terms wrap and scroll from the top");
                }
                finally
                {
                    if (action == "button") gtk_button_clicked(gtk_dialog_get_widget_for_response(dialog, -7));
                    else if (action == "close") g_signal_emit_by_name(dialog, "close"); // GtkDialog's Escape action
                    else gtk_window_close(dialog);
                }
            }
            var inspect = Inspect();
            Check(Finish(), "GTK handles eligible release");
            await inspect;
            Check(ui.LicenseView == default && ui.HomeVisible && !ui.Busy, "GTK returns to the home page");
        }
    }
}
