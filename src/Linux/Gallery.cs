// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using static Jam.Gtk;

namespace Jam;

internal sealed partial class MainWindow
{
    internal readonly List<(nint Card, nint Preview, nint QuickUpdate, nint Edit, nint Apply)> Cards = [];

    nint PageHeading(string title)
    {
        var row = Gtk.Box(false, 10);
        var heading = Gtk.Box(false, 10);
        Style(row, "page-title");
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

    [DllImport(LIB)] static extern nint gtk_flow_box_new();
    [DllImport(LIB)] static extern void gtk_flow_box_set_selection_mode(nint grid, int mode);
    [DllImport(LIB)] static extern void gtk_flow_box_set_homogeneous(nint grid, bool homogeneous);
    [DllImport(LIB)] static extern void gtk_flow_box_set_min_children_per_line(nint grid, uint min);
    [DllImport(LIB)] static extern void gtk_flow_box_set_max_children_per_line(nint grid, uint max);
    [DllImport(LIB)] static extern void gtk_flow_box_set_column_spacing(nint grid, uint spacing);
    [DllImport(LIB)] static extern void gtk_flow_box_set_row_spacing(nint grid, uint spacing);
    [DllImport(LIB)] static extern void gtk_flow_box_insert(nint grid, nint child, int position);
    [DllImport(LIB)] static extern void gtk_widget_get_preferred_width(nint widget, out int minimum, out int natural);
    [DllImport(LIB)] static extern void gtk_label_set_max_width_chars(nint label, int chars);
    [DllImport(LIB)] static extern void gtk_button_set_always_show_image(nint button, bool show);
    [DllImport(LIB)] static extern void gtk_button_set_image(nint button, nint image);

    static nint Symbol(string title, string icon, Action click)
    {
        var button = Button("", click, "flat");
        ButtonSymbol(button, icon, title);
        return button;
    }

    static nint Line(string text, string? style = null)
    {
        var label = Label(text, style);
        gtk_label_set_line_wrap(label, false);
        gtk_label_set_ellipsize(label, 3);
        return label;
    }

    static nint ContentButton(nint child, string description, Action click, string style = "flat")
    {
        var button = Button("", click, style);
        Clear(button);
        Add(button, child);
        Name(button, description);
        Tip(button, description);
        gtk_widget_set_valign(button, 0);
        return button;
    }

    nint Gallery()
    {
        var grid = gtk_flow_box_new();
        Style(grid, "gallery");
        Name(grid, "Saved workspaces");
        gtk_flow_box_set_selection_mode(grid, 0);
        gtk_flow_box_set_homogeneous(grid, true);
        gtk_flow_box_set_column_spacing(grid, 10);
        gtk_flow_box_set_row_spacing(grid, 10);
        gtk_widget_set_valign(grid, 1);
        var scroll = Scroll(grid);
        foreach (var item in rows)
            gtk_flow_box_insert(grid, WorkspaceCard(item), -1);
        void Reflow(int width, int height)
        {
            columns = width >= 950 ? 3 : width >= 650 ? 2 : 1;
            gtk_flow_box_set_min_children_per_line(grid, (uint)columns);
            gtk_flow_box_set_max_children_per_line(grid, (uint)columns);
            int cardHeight = columns < 3 ? 202 : Math.Max(168, (height - 20) / 3);
            foreach (var card in Cards) Size(card.Card, -1, cardHeight);
        }
        Reflow(gtk_widget_get_allocated_width(Window) - 24, gtk_widget_get_allocated_height(Window) - 140);
        OnResize(scroll, Reflow);
        return scroll;
    }

    static nint Title(Layout item, string style)
    {
        var title = Gtk.Box(false, 6);
        var name = Line(item.Name, style);
        Tip(name, item.Name);
        Pack(title, name);
        if (item.FocusMode)
        {
            var badge = Label("◎ Focus", "focus-mode");
            Name(badge, "Focus mode on");
            Tip(badge, "Minimize other windows when applying this workspace.");
            Pack(title, badge);
        }
        return title;
    }

    nint Preview(Layout item, Live[] windows, bool detailed = false)
    {
        var picture = VisualEditor.Preview(windows, detailed: detailed);
        var button = ContentButton(picture, $"Edit {item.Name} in the Visual Editor. " +
            WorkspacePreview.Create(windows).Description, () => _ = Edit(item), "landscape");
        Enable(button, CanEdit(item));
        if (!CanEdit(item)) Tip(button, BackendHint(item));
        return button;
    }

    static string Setup(MonitorProfile profile, Display[] screens) =>
        screens.Length == 0 || profile.Monitors == null ? "Saved layout" :
        MonitorProfiles.Exact(profile, screens) ? "Current setup" : "⚠ Closest layout";

    nint WorkspaceCard(Layout item)
    {
        bool list = Browser.List, compatible = supported && Compatible(item);
        var profile = MonitorProfiles.Select(item, screens);
        var windows = MonitorProfiles.Preview(profile, screens);
        var saved = WorkspacePreview.Create(profile.Windows);
        var card = Gtk.Box(!list, 0);
        Style(card, list ? "workspace-row" : "workspace");
        var caption = list ? card : Gtk.Box(false, 4);
        Style(caption, "caption");
        var info = Gtk.Box(true, 3);
        gtk_widget_set_valign(info, 3);
        var title = Title(item, "workspace-name");
        Pack(info, title);
        var details = Count(windows.Length, "window") + " · " +
            saved.DisplayCount(windows.DistinctBy(w => w.Screen.Id).Count());
        var profiles = Count(1 + (item.Profiles?.Length ?? 0), "profile");
        string setup = Setup(profile, screens);
        if (!compatible) details += item.Windows[0].Handle < 0 ? " · Wayland layout" : " · X11 layout";
        else if (setup.StartsWith('⚠'))
        {
            if (list) Pack(title, Label("⚠"));
            else details += " · " + setup;
        }
        else if (!list && item.Profiles?.Length > 0) details += " · " + profiles;
        var summary = Line(details, "meta");
        Pack(info, summary);
        var description = $"{item.Name}, {details}, {setup}, Focus mode {(item.FocusMode ? "on" : "off")}";
        Name(card, description);
        var body = Workbench ? NavigatorRow(info, profile.Windows) :
            list ? ListColumns(info, item, profile.Windows, setup, profiles) : info;
        var select = ContentButton(body, $"Select {description}", () => SelectWorkspace(item));
        Style(select, "select-workspace");
        SelectButtons.Add(select);
        Tip(select, description + "\n" + string.Join(", ", windows.Select(w => w.Name)));
        var preview = list ? select : Preview(item, profile.Windows);
        if (!list) Pack(card, preview, true);
        var actions = Gtk.Box(false, 3);
        var update = Workbench
            ? IconButton("Quick Update", "view-refresh-symbolic", () => _ = QuickUpdate(item), "flat")
            : Symbol("Quick Update", "view-refresh-symbolic", () => _ = QuickUpdate(item));
        Name(update, "Quick Update " + item.Name);
        Tip(update, "Quick Update · Save matching positions and states");
        var edit = Workbench
            ? IconButton("Edit", "document-edit-symbolic", () => _ = Edit(item))
            : Symbol("Edit", "document-edit-symbolic", () => _ = Edit(item));
        Name(edit, "Edit " + item.Name);
        Tip(edit, "Edit " + item.Name + " in Visual Editor");
        bool undo = pending?.Item == item;
        string command = undo ? "Undo" : "Apply";
        var apply = Workbench
            ? IconButton(command, undo ? "edit-undo-symbolic" : "media-playback-start-symbolic", () => _ = Run(item), "apply")
            : Button(command, () => _ = Run(item), "apply");
        Tip(apply, command + " " + item.Name + " · Enter");
        Name(apply, command + " " + item.Name);
        Enable(update, compatible);
        Enable(edit, CanEdit(item));
        Enable(apply, compatible);
        if (!compatible)
        {
            Tip(update, BackendHint(item));
            Tip(apply, BackendHint(item));
        }
        Pack(actions, update);
        Pack(actions, edit);
        Pack(actions, apply);
        if (list)
        {
            Pack(caption, select, true);
            if (Workbench) gtk_stack_add_named(actionStack, actions, Cards.Count.ToString());
            else Pack(caption, actions);
        }
        else
        {
            // Let the summary use the full width under the commands on compact cards.
            var overlay = gtk_overlay_new();
            Add(overlay, select);
            gtk_overlay_add_overlay(overlay, actions);
            gtk_widget_set_halign(actions, 2);
            Pack(caption, overlay, true);
            Pack(card, caption);
            OnResize(overlay, (width, _) =>
            {
                bool compact = width < 355;
                gtk_widget_get_preferred_width(actions, out _, out int available);
                gtk_widget_set_margin_end(title, available + 4);
                gtk_widget_set_margin_end(summary, compact ? 0 : available + 4);
                gtk_widget_set_valign(actions, compact ? 1 : 3);
                gtk_box_set_spacing(info, compact ? 9 : 3);
            });
        }
        Cards.Add((card, preview, update, edit, apply));
        return card;
    }
}
