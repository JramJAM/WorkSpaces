// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using static Jam.Gtk;

namespace Jam;

internal sealed partial class MainWindow
{
    nint actionStack, identitySlot, detailsBody;
    double navigatorWidth = .21;
    internal nint DetailsPreview { get; private set; }

    nint WorkbenchView()
    {
        columns = 1;
        var navigator = Gtk.Box(true, 0);
        Name(navigator, "Workspace navigator");
        Style(navigator, "navigator");
        HomeHeading(navigator);
        Pack(navigator, collection, true);
        var setup = Gtk.Box(false);
        Style(setup, "setup");
        Pack(setup, gtk_image_new_from_icon_name("video-display-symbolic", 1));
        Pack(setup, Line("Current setup"), true);
        Pack(setup, Line(Count(DisplayCount, "display")));
        Pack(navigator, setup);
        panel = Gtk.Box(true, 0);
        var details = Scroll(panel);
        Name(details, "Workspace details");
        Style(details, "details-panel");
        var split = Split = gtk_paned_new(0);
        gtk_paned_set_wide_handle(split, true);
        Name(split, "Resize details");
        gtk_paned_pack1(split, navigator, true, true);
        gtk_paned_pack2(split, details, true, true);

        // Keep keyboard and pointer resizing. Stack the panels on narrow screens
        // without losing the preferred horizontal divider position.
        int allocated = 0;
        bool vertical = false;
        int Position(double ratio) => Math.Clamp((int)Math.Round(allocated * ratio), 216, allocated - 460);
        OnResize(split, (width, height) =>
        {
            vertical = width < 720;
            Style(details, "compact", height < 620 || vertical);
            gtk_orientable_set_orientation(split, vertical ? 1 : 0);
            allocated = width;
            gtk_paned_set_position(split, vertical ? Math.Max(150, height / 3) : Position(navigatorWidth));
        });
        Connect(split, "notify::position", new Notification((_, _, _) =>
        {
            if (vertical || allocated == 0 || allocated != gtk_widget_get_allocated_width(split)) return;
            int position = gtk_paned_get_position(split);
            double ratio = (double)position / allocated;
            int bounded = Position(ratio);
            if (position != bounded) gtk_paned_set_position(split, bounded);
            else navigatorWidth = ratio;
        }));
        return split;
    }

    void RefreshNavigator()
    {
        Clear(panel);
        DetailsPreview = 0;
        if (rows.Length == 0)
        {
            Pack(panel, EmptyHome(), true);
            Show(panel);
            return;
        }

        var header = Gtk.Box(false);
        Style(header, "workspace-header");
        identitySlot = Gtk.Box(false);
        Pack(header, identitySlot, true);
        actionStack = gtk_stack_new();
        Pack(header, actionStack);
        Pack(panel, header);
        StackWhen(panel, header, width => width < 620);
        detailsBody = Gtk.Box(true, 0);
        Pack(panel, detailsBody, true);

        var items = Gtk.Box(true, 0);
        foreach (var item in rows) Pack(items, WorkspaceCard(item));
        Pack(collection, Scroll(items), true);
        Show(panel);
    }

    static nint NavigatorRow(nint info, Live[] windows)
    {
        var row = Gtk.Box(false, 12);
        var preview = VisualEditor.Preview(windows, miniature: true);
        Size(preview, 55, 35);
        gtk_widget_set_valign(preview, 3);
        Pack(row, preview);
        Pack(row, info, true);
        return row;
    }

    void Details(Layout item)
    {
        var profile = MonitorProfiles.Select(item, screens);
        var placed = MonitorProfiles.Preview(profile, screens);
        Clear(identitySlot);
        Clear(detailsBody);
        PlacementButtons.Clear();
        PresetButtons.Clear();
        Pack(identitySlot, Title(item, "heading"));
        Pack(identitySlot, Line(Count(1 + (item.Profiles?.Length ?? 0), "profile"), "meta"));
        gtk_stack_set_visible_child_name(actionStack, Array.IndexOf(rows, item).ToString());
        var summary = Gtk.Box(false, 12);
        Style(summary, "summary");
        Pack(summary, Label("Saved positions", "section"));
        var statusText = CanEdit(item) ? Setup(profile, screens) : BackendHint(item);
        var status = Line(statusText);
        Tip(status, statusText);
        Pack(summary, status, true);
        Pack(summary, Label(Count(placed.Length, "window")));
        Pack(detailsBody, summary);
        DetailsPreview = Preview(item, placed, detailed: true);
        Pack(detailsBody, DetailsPreview, true);
        Pack(detailsBody, ArrangementBar(item, placed));
        Pack(detailsBody, PlacementTable(item, placed));
        Show(panel);
    }

    nint ArrangementBar(Layout item, Live[] placed)
    {
        var bar = Gtk.Box(false, 4);
        Style(bar, "arrangement");
        Pack(bar, Line("Window placement", "section"), true);
        Pack(bar, Line("Arrange in editor", "meta"));
        var (start, available) = WorkspaceBrowser.Arrangement(placed);
        for (int i = 0; i < VisualEditor.Presets.Length; i++)
        {
            int index = i;
            var preset = VisualEditor.Presets[index];
            var button = ContentButton(VisualEditor.PresetIcon(preset), preset.Label + " · Arrange in editor",
                () => _ = Edit(item, windowIndex: start, preset: index));
            Style(button, "preset");
            Enable(button, CanEdit(item) && available >= preset.Panes.Length);
            if (available < preset.Panes.Length) Tip(button, $"Needs {preset.Panes.Length} windows on one display");
            Pack(bar, button);
            PresetButtons.Add(button);
        }
        return bar;
    }

    nint PlacementTable(Layout item, Live[] placed)
    {
        var table = Gtk.Box(true, 0);
        Style(table, "placement");
        var header = Coordinates(Line("Window"), "Display", "Position", "Size", "State", "");
        Style(header, "table-heading");
        Pack(table, header);
        var entries = Gtk.Box(true, 0);
        for (int i = 0; i < placed.Length; i++)
        {
            int index = i;
            var w = placed[i];
            var app = Gtk.Box(false, 7);
            Pack(app, VisualEditor.AppIcon(w));
            Pack(app, Line(w.Name, "application-name"), true);
            var b = w.Bounds;
            string position = $"{b.X - w.Screen.Work.X}, {b.Y - w.Screen.Work.Y}";
            var data = Coordinates(app, w.Screen.Label, position, $"{b.W} × {b.H}", w.StateLabel, "›");
            var row = ContentButton(data, $"Edit {w.Name} · {w.Screen.Label} · {w.StateLabel} · " +
                $"{position} · {b.W} × {b.H}", () => _ = Edit(item, windowIndex: index));
            Enable(row, CanEdit(item));
            Style(row, "placement-row");
            Pack(entries, row);
            PlacementButtons.Add(row);
        }
        var windows = Scroll(entries);
        gtk_scrolled_window_set_propagate_natural_height(windows, true);
        gtk_scrolled_window_set_max_content_height(windows, 168);
        Pack(table, windows);
        return table;
    }

    static nint Coordinates(nint app, string display, string position, string size, string state, string arrow)
    {
        var data = Gtk.Box(false, 6);
        Pack(data, app, true);
        var screen = Line(display);
        var origin = Line(position, "digits");
        var dimensions = Line(size, "digits");
        var mode = Line(state);
        Pack(data, screen);
        Pack(data, origin);
        Pack(data, dimensions);
        Pack(data, mode);
        var indicator = Label(arrow);
        Size(indicator, 12, -1);
        Pack(data, indicator);
        OnResize(data, (width, _) =>
        {
            Size(screen, Math.Clamp((int)(width * .17), 55, 210), -1);
            Size(origin, Math.Max(72, (int)(width * .15)), -1);
            Size(dimensions, Math.Max(90, (int)(width * .18)), -1);
            Size(mode, Math.Max(70, (int)(width * .15)), -1);
        });
        return data;
    }

    [DllImport(LIB)] static extern void gtk_stack_set_visible_child_name(nint stack, string name);
}
