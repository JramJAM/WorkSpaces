// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using static Jam.Gtk;

namespace Jam;

internal sealed partial class MainWindow
{
    internal readonly List<(nint Card, nint Preview, nint QuickUpdate, nint Edit, nint Apply)> Cards = [];

    nint PageHeading(string title, string? style = null)
    {
        var row = Gtk.Box(false, 10);
        var heading = Gtk.Box(false, 10);
        if (style != null) Style(row, style);
        if (style == "chrome" && IconLoaded) AddBrand(heading);
        Pack(heading, Label(title, "title"), true);
        Pack(row, heading, true);
        var actions = Gtk.Box(false, 10);
        Pack(row, actions);
        Pack(page, row);
        // Keep the commands together when a large font or a small window
        // leaves too little space for the heading beside them.
        StackWhen(row, row, width =>
        {
            gtk_widget_get_preferred_width(heading, out _, out var titleWidth);
            gtk_widget_get_preferred_width(actions, out _, out var actionsWidth);
            return width < titleWidth + actionsWidth + 10;
        });
        return actions;
    }

    void AddBrand(nint chrome)
    {
        var icon = gdk_pixbuf_scale_simple(gtk_window_get_icon(Window), 30, 30, 2);
        if (icon == 0) return;
        var logo = gtk_image_new_from_pixbuf(icon);
        g_object_unref(icon);
        Pack(chrome, logo);
    }

    static nint IconButton(string text, string icon, Action click, string? style = null)
    {
        var button = Button(text, click, style);
        if (gtk_icon_theme_has_icon(gtk_icon_theme_get_default(), icon))
        {
            var image = gtk_image_new_from_icon_name(icon, 1);
            gtk_widget_set_margin_end(image, 4);
            gtk_button_set_image(button, image);
            gtk_button_set_always_show_image(button, true);
        }
        return button;
    }

    nint Gallery(Display[] displays)
    {
        var grid = gtk_flow_box_new();
        Style(grid, "gallery");
        Name(grid, "Saved workspaces");
        gtk_flow_box_set_selection_mode(grid, 0);
        gtk_flow_box_set_homogeneous(grid, true);
        gtk_flow_box_set_min_children_per_line(grid, 1);
        gtk_flow_box_set_max_children_per_line(grid, 4);
        gtk_flow_box_set_column_spacing(grid, 16);
        gtk_flow_box_set_row_spacing(grid, 16);
        gtk_widget_set_valign(grid, 1);
        foreach (var item in Layouts)
            gtk_flow_box_insert(grid, WorkspaceCard(item, displays), -1);
        return Scroll(grid);
    }

    nint WorkspaceCard(Layout item, Display[] displays)
    {
        bool compatible = Compatible(item);
        var profile = MonitorProfiles.Select(item, displays);
        var windows = MonitorProfiles.Preview(profile, displays);
        var saved = WorkspacePreview.Create(profile.Windows);
        var card = Gtk.Box(true, 0);
        Size(card, 362, -1);
        Style(card, "card");
        Style(card, "workspace");
        var preview = Button("", () => _ = Edit(item), "landscape");
        Clear(preview);
        Add(preview, VisualEditor.Preview(profile.Windows, Cards.Count, Appearance));
        string description = $"Edit {item.Name} in the Visual Editor. {saved.Description}";
        Name(preview, description);
        Tip(preview, compatible ? description : BackendHint);
        Enable(preview, compatible);
        Pack(card, preview);

        var info = Gtk.Box(true, 6);
        Style(info, "caption");
        var title = Gtk.Box(false);
        var name = Label(item.Name, "heading");
        gtk_label_set_max_width_chars(name, 26);
        Pack(title, name, true);
        if (item.FocusMode)
        {
            var badge = Label("Focus", "badge");
            Name(badge, "Focus mode on");
            Tip(badge, "Minimize other windows when applying this workspace.");
            gtk_widget_set_valign(badge, 3);
            Pack(title, badge);
        }
        Pack(info, title);
        var details = Count(windows.Length, "window") + "  ·  " +
            saved.DisplayCount(windows.DistinctBy(w => w.Screen.Id).Count());
        bool exact = MonitorProfiles.Exact(profile, displays);
        if (item.Profiles?.Length > 0 || item.Monitors != null && !exact)
            details += "  ·  " + (exact ? "Current setup" : "Closest layout") +
                "  ·  " + Count(1 + (item.Profiles?.Length ?? 0), "profile");
        if (!compatible) details += item.Windows[0].Handle < 0 ? "  ·  Connect to GNOME" : "  ·  X11 layout";
        var summary = Label(details, "dim-label");
        Name(card, $"{item.Name}, {details}, Focus mode {(item.FocusMode ? "on" : "off")}");
        gtk_label_set_max_width_chars(summary, 40);
        Tip(summary, string.Join("  ·  ", windows.Select(w => w.Name)));
        Pack(info, summary);
        Pack(card, info, true);

        var actions = Gtk.Box(false, 6);
        Style(actions, "actions");
        nint Action(string text, string icon, Action click, bool enabled, string? style = null)
        {
            var button = IconButton(text, icon, click, style);
            Name(button, text + " " + item.Name);
            Enable(button, enabled);
            Pack(actions, button);
            return button;
        }
        var update = Action("Quick Update", "view-refresh-symbolic", () => _ = QuickUpdate(item), supported && compatible, "flat");
        Tip(update, "Save the current positions of matching windows.");
        Pack(actions, Gtk.Box(false), true);
        var edit = Action("Edit", "document-edit-symbolic", () => _ = Edit(item), compatible);
        bool undo = pending?.Item == item;
        var apply = Action(undo ? "Undo" : "Apply", undo ? "edit-undo-symbolic" : "media-playback-start-symbolic",
            () => _ = Run(item), supported && compatible, "suggested-action");
        Pack(card, actions);
        Cards.Add((card, preview, update, edit, apply));
        return card;
    }

    [DllImport(LIB)] static extern nint gtk_flow_box_new();
    [DllImport(LIB)] static extern void gtk_flow_box_set_selection_mode(nint grid, int mode);
    [DllImport(LIB)] static extern void gtk_flow_box_set_homogeneous(nint grid, bool homogeneous);
    [DllImport(LIB)] static extern void gtk_flow_box_set_min_children_per_line(nint grid, uint min);
    [DllImport(LIB)] static extern void gtk_flow_box_set_max_children_per_line(nint grid, uint max);
    [DllImport(LIB)] static extern void gtk_flow_box_set_column_spacing(nint grid, uint spacing);
    [DllImport(LIB)] static extern void gtk_flow_box_set_row_spacing(nint grid, uint spacing);
    [DllImport(LIB)] static extern void gtk_flow_box_insert(nint grid, nint child, int position);
    [DllImport(LIB)] static extern nint gtk_window_get_icon(nint window);
    [DllImport("libgdk_pixbuf-2.0.so.0")] static extern nint gdk_pixbuf_scale_simple(nint pixbuf, int width, int height, int interpolation);
    [DllImport(LIB)] static extern nint gtk_image_new_from_pixbuf(nint pixbuf);
    [DllImport(LIB)] static extern void gtk_widget_get_preferred_width(nint widget, out int minimum, out int natural);
    [DllImport(LIB)] static extern void gtk_label_set_max_width_chars(nint label, int chars);
    [DllImport(LIB)] static extern nint gtk_icon_theme_get_default();
    [DllImport(LIB)] static extern bool gtk_icon_theme_has_icon(nint theme, string name);
    [DllImport(LIB)] static extern nint gtk_image_new_from_icon_name(string name, int size);
    [DllImport(LIB)] static extern void gtk_button_set_always_show_image(nint button, bool show);
    [DllImport(LIB)] static extern void gtk_button_set_image(nint button, nint image);
}
