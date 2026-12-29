// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using static Jam.Gtk;

namespace Jam;

internal sealed partial class MainWindow
{
    readonly CornerClick cornerClick = new();
    internal nint CornerTarget { get; } = gtk_event_box_new();
    internal (nint Dialog, nint Text, nint Scroll) LicenseView { get; private set; }

    nint CornerOverlay()
    {
        // Repeated Shift presses do not indicate a change. A release always cancels.
        Connect(Window, "key-press-event", new Event((_, ev, _) =>
        {
            if (cornerClick.Active && (!gdk_event_get_keyval(ev, out var key) || key is not (0xffe1 or 0xffe2)))
                cornerClick.Cancel();
            return 0;
        }));
        Connect(Window, "key-release-event", new Event(CancelCorner));
        Connect(Window, "focus-out-event", new Event(CancelCorner));
        var overlay = gtk_overlay_new();
        Add(overlay, root);
        AddShade(overlay, Window);
        var target = CornerTarget;
        gtk_event_box_set_visible_window(target, false);
        gtk_overlay_add_overlay(overlay, target);
        // Anchor to the client area, outside page margins and scrolling content.
        // Explicit coordinates keep this on the left in right-to-left locales too.
        Connect(overlay, "get-child-position", new PositionChild((nint _, nint child, out Allocation rect, nint _) =>
        {
            if (child != target) { rect = default; return 0; }
            rect = new(0, 0, 8, 8);
            return 1;
        }));
        const int motion = 1 << 2, press = 1 << 8, release = 1 << 9, leave = 1 << 13;
        gtk_widget_add_events(target, motion | press | release | leave);
        Connect(target, "button-press-event", new Event(CornerEvent));
        Connect(target, "button-release-event", new Event(CornerEvent));
        Connect(target, "motion-notify-event", new Event(CornerEvent));
        Connect(target, "leave-notify-event", new Event(CancelCorner));
        Connect(target, "grab-broken-event", new Event(CancelCorner));
        Connect(target, "grab-notify", new GrabChanged((_, _, _) => cornerClick.Cancel()));
        On(target, "unmap", cornerClick.Cancel);
        return overlay;
    }

    int CancelCorner(nint widget, nint ev, nint data)
    {
        cornerClick.Cancel();
        return 0;
    }

    int CornerEvent(nint widget, nint ev, nint data)
    {
        var source = gdk_event_get_source_device(ev);
        if (source == 0 || gdk_device_get_source(source) is not (0 or 6) || // mouse or touchpad
            !gdk_event_get_coords(ev, out var x, out var y) || !gdk_event_get_state(ev, out var state))
        {
            cornerClick.Cancel();
            return 0;
        }
        gdk_event_get_button(ev, out var button);
        return CornerPointer(gdk_event_get_event_type(ev), button, state, x, y) ? 1 : 0;
    }

    internal bool CornerPointer(int type, uint button, uint state, double x, double y)
    {
        const uint shift = 1, primary = 1 << 8;
        const uint modifiers = 0x1c001fed; // Keyboard modifiers and buttons, excluding Caps and Num Lock.
        const int motion = 3, press = 4, release = 7;
        state &= modifiers;
        if (type == press && !cornerClick.Active)
            return cornerClick.Begin(x, y, button == 1 && state == shift && !Busy && LicenseView.Dialog == 0);
        if (!cornerClick.Active) return false;
        // Some backends clear the primary bit on the last motion before release.
        bool eligible = (state & ~primary) == shift;
        if (type == motion) cornerClick.Move(x, y, eligible);
        else if (cornerClick.End(x, y, type == release && button == 1 && eligible)) ShowLicense();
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
        RunDialog(Window, dialog);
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
