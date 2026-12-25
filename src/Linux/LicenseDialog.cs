// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using static Jam.Gtk;

namespace Jam;

internal sealed partial class MainWindow
{
    readonly BrandClick brandClick = new();
    internal (nint Logo, nint Target, nint Actions) Brand { get; private set; }
    internal (nint Dialog, nint Text, nint Scroll) LicenseView { get; private set; }

    void WatchBrandClick()
    {
        // Repeated Shift presses do not indicate a change. A release always cancels.
        Connect(Window, "key-press-event", new Event((_, ev, _) =>
        {
            if (brandClick.Active && (!gdk_event_get_keyval(ev, out var key) || key is not (0xffe1 or 0xffe2)))
                brandClick.Cancel();
            return 0;
        }));
        Connect(Window, "key-release-event", new Event(CancelBrand));
        Connect(Window, "focus-out-event", new Event(CancelBrand));
    }

    int CancelBrand(nint widget, nint ev, nint data)
    {
        brandClick.Cancel();
        return 0;
    }

    nint BrandOverlay(nint row, nint logo, nint actions)
    {
        var overlay = gtk_overlay_new();
        Add(overlay, row);
        var target = gtk_event_box_new();
        Brand = (logo, target, actions);
        gtk_event_box_set_visible_window(target, false);
        gtk_overlay_add_overlay(overlay, target);
        // This input-only window gets a native leave event even when GTK
        // coalesces pointer motion. The overlay adds no space to the header.
        Connect(overlay, "get-child-position", new PositionChild((nint _, nint _, out Allocation rect, nint _) =>
        {
            rect = default;
            if (!gtk_widget_translate_coordinates(logo, overlay, 0, 0, out var x, out var y)) return 0;
            int bottom = y + gtk_widget_get_allocated_height(logo);
            int offset = 8;
            if (gtk_widget_translate_coordinates(actions, overlay, 0, 0, out _, out int top) && top > bottom)
                offset = Math.Min(offset, (top - bottom) / 2);
            rect = new(x + gtk_widget_get_allocated_width(logo) / 2 - 4, bottom + offset - 4, 8, 8);
            return 1;
        }));
        const int motion = 1 << 2, press = 1 << 8, release = 1 << 9, leave = 1 << 13;
        gtk_widget_add_events(target, motion | press | release | leave);
        Connect(target, "button-press-event", new Event(BrandEvent));
        Connect(target, "button-release-event", new Event(BrandEvent));
        Connect(target, "motion-notify-event", new Event(BrandEvent));
        Connect(target, "leave-notify-event", new Event(CancelBrand));
        Connect(target, "grab-broken-event", new Event(CancelBrand));
        Connect(target, "grab-notify", new GrabChanged((_, _, _) => brandClick.Cancel()));
        On(target, "unmap", brandClick.Cancel);
        On(target, "destroy", () => Brand = default);
        return overlay;
    }

    int BrandEvent(nint widget, nint ev, nint data)
    {
        var source = gdk_event_get_source_device(ev);
        if (source == 0 || gdk_device_get_source(source) is not (0 or 6) || // mouse or touchpad
            !gdk_event_get_coords(ev, out var x, out var y) || !gdk_event_get_state(ev, out var state))
        {
            brandClick.Cancel();
            return 0;
        }
        gdk_event_get_button(ev, out var button);
        return BrandPointer(gdk_event_get_event_type(ev), button, state, x, y) ? 1 : 0;
    }

    internal bool BrandPointer(int type, uint button, uint state, double x, double y)
    {
        const uint shift = 1, primary = 1 << 8;
        const uint modifiers = 0x1c001fed; // Keyboard modifiers and buttons, excluding Caps and Num Lock.
        const int motion = 3, press = 4, release = 7;
        x -= 4;
        y -= 4;
        state &= modifiers;
        if (type == press && !brandClick.Active)
            return brandClick.Begin(x, y, button == 1 && state == shift && !Busy && HomeVisible && LicenseView.Dialog == 0);
        if (!brandClick.Active) return false;
        if (type == motion) brandClick.Move(x, y, state == (shift | primary));
        else if (brandClick.End(x, y, type == release && button == 1 && state == (shift | primary))) ShowLicense();
        return true;
    }

    void ShowLicense()
    {
        var dialog = gtk_dialog_new_with_buttons(AppLicense.Title, Window, 3, "Close", -7, 0);
        Style(dialog, "workspaces");
        gtk_window_set_position(dialog, 4); // GTK_WIN_POS_CENTER_ON_PARENT
        gtk_window_set_resizable(dialog, true);
        gtk_window_set_default_size(dialog, 646, 520);
        Size(dialog, 380, 300);
        var content = Gtk.Box(true, 12);
        Margin(content, 16);
        Pack(gtk_dialog_get_content_area(dialog), content, true);
        Pack(content, Label("License", "heading"));
        var text = Label(AppLicense.Text);
        gtk_label_set_selectable(text, true);
        gtk_widget_set_valign(text, 1);
        Margin(text, 10);
        var scroll = Scroll(text);
        gtk_scrolled_window_set_policy(scroll, 2, 1); // Wrap at viewport width, scroll vertically.
        Pack(content, scroll, true);
        Pack(content, Label("GNOME Shell companion (GPL-2.0-or-later) · See app/gnome/COPYING.", "dim-label"));
        LicenseView = (dialog, text, scroll);
        Focus(gtk_dialog_get_widget_for_response(dialog, -7));
        Show(dialog);
        gtk_dialog_run(dialog);
        LicenseView = default;
        if (!Closed) gtk_widget_destroy(dialog);
    }

    const string Gdk = "libgdk-3.so.0";
    readonly record struct Allocation(int X, int Y, int Width, int Height);
    delegate int PositionChild(nint overlay, nint child, out Allocation rect, nint data);
    delegate void GrabChanged(nint widget, int previous, nint data);
    [DllImport(LIB)] static extern nint gtk_overlay_new();
    [DllImport(LIB)] static extern void gtk_overlay_add_overlay(nint overlay, nint child);
    [DllImport(LIB)] static extern nint gtk_event_box_new();
    [DllImport(LIB)] static extern void gtk_event_box_set_visible_window(nint box, bool visible);
    [DllImport(LIB)] static extern bool gtk_widget_translate_coordinates(nint from, nint to, int x, int y, out int left, out int top);
    [DllImport(LIB)] static extern int gtk_widget_get_allocated_width(nint widget);
    [DllImport(LIB)] static extern int gtk_widget_get_allocated_height(nint widget);
    [DllImport(LIB)] static extern void gtk_widget_add_events(nint widget, int events);
    [DllImport(Gdk)] static extern nint gdk_event_get_source_device(nint ev);
    [DllImport(Gdk)] static extern int gdk_device_get_source(nint device);
    [DllImport(Gdk)] static extern int gdk_event_get_event_type(nint ev);
    [DllImport(Gdk)] static extern bool gdk_event_get_button(nint ev, out uint button);
    [DllImport(Gdk)] static extern bool gdk_event_get_coords(nint ev, out double x, out double y);
    [DllImport(Gdk)] static extern bool gdk_event_get_state(nint ev, out uint state);
    [DllImport(LIB)] static extern nint gtk_dialog_new_with_buttons(string title, nint parent, int flags,
        string close, int response, nint end);
    [DllImport(LIB)] static extern nint gtk_dialog_get_content_area(nint dialog);
    [DllImport(LIB)] static extern nint gtk_dialog_get_widget_for_response(nint dialog, int response);
    [DllImport(LIB)] static extern void gtk_window_set_position(nint window, int position);
    [DllImport(LIB)] static extern void gtk_window_set_resizable(nint window, bool resizable);
    [DllImport(LIB)] static extern void gtk_label_set_selectable(nint label, bool selectable);
    [DllImport(LIB)] static extern void gtk_scrolled_window_set_policy(nint scroll, int horizontal, int vertical);
}
