// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using static Jam.Gtk;

namespace Jam;

internal sealed partial class MainWindow
{
    readonly List<(nint Apps, nint Profile, nint Preview)> listColumns = [];

    nint ListView()
    {
        columns = 1;
        listColumns.Clear();
        var list = Gtk.Box(true, 0);
        Style(list, "workspace-list");
        Name(list, "Workspaces");
        var header = Gtk.Box(false, 4);
        Style(header, "table-heading");
        Pack(header, ListColumns(Line("Workspace"), null, [], "", ""), true);
        var actions = Label("Actions");
        gtk_label_set_xalign(actions, 1);
        Size(actions, 136, -1);
        Pack(header, actions);
        Pack(list, header);
        var items = Gtk.Box(true, 0);
        foreach (var item in rows) Pack(items, WorkspaceCard(item));
        var scroll = Scroll(items);
        Pack(list, scroll, true);
        OnResize(scroll, (width, height) =>
        {
            foreach (var (apps, profile, preview) in listColumns)
            {
                gtk_widget_set_visible(profile, width >= 825);
                gtk_widget_set_visible(apps, width >= 500);
                int available = width - 174 - (width >= 825 ? 140 : 0);
                Size(apps, (int)(available * .45), -1);
                if (preview == 0) continue;
                gtk_widget_set_visible(preview, width >= 570);
                Size(preview, width >= 825 ? 100 : width >= 667 ? 72 : 52, width >= 667 ? 48 : 35);
            }
            int rowHeight = Math.Clamp(height / 9, 54, 105);
            foreach (var card in Cards) Size(card.Card, -1, rowHeight);
        });
        if (!Browser.Details) return list;

        var split = Split = gtk_paned_new(0);
        gtk_paned_set_wide_handle(split, true);
        Name(split, "Resize details");
        panel = Gtk.Box(true, 0);
        var details = Scroll(panel);
        Name(details, "Workspace details");
        Style(details, "details-panel");
        gtk_paned_pack1(split, list, true, true);
        gtk_paned_pack2(split, details, true, true);
        // Give compact windows a top/bottom split. Remember the horizontal ratio
        // across view changes, including native keyboard resizing with F8.
        int allocated = 0;
        bool vertical = false;
        OnResize(split, (width, height) =>
        {
            vertical = width < 700;
            Style(details, "compact", height < 620 || vertical);
            gtk_orientable_set_orientation(split, vertical ? 1 : 0);
            allocated = width;
            gtk_paned_set_position(split, vertical ? height * 2 / 5 : SplitPosition(width, detailsWidth));
        });
        Connect(split, "notify::position", new Notification((_, _, _) =>
        {
            if (vertical || allocated == 0 || allocated != gtk_widget_get_allocated_width(split)) return;
            int position = gtk_paned_get_position(split);
            double ratio = Math.Clamp(1 - (position + 12d) / allocated, .33, .49);
            int bounded = SplitPosition(allocated, ratio);
            if (position != bounded) gtk_paned_set_position(split, bounded);
            else detailsWidth = ratio;
        }));
        return split;
    }

    static int SplitPosition(int width, double ratio) =>
        width - 12 - Math.Clamp((int)Math.Round(width * ratio), 350, width - 325);

    nint ListColumns(nint info, Layout? item, Live[] windows, string setup, string profiles)
    {
        var columns = Gtk.Box(false, 8);
        nint preview = 0, apps, profile;
        if (item != null)
        {
            preview = VisualEditor.Preview(windows, Array.IndexOf(Layouts, item), Appearance, miniature: true);
            gtk_widget_set_valign(preview, 3);
            Pack(columns, preview);
            var marks = Gtk.Box(false, 4);
            foreach (var window in windows.Take(4)) Pack(marks, VisualEditor.AppIcon(window));
            if (windows.Length > 4) Pack(marks, Label($"+{windows.Length - 4}", "meta"));
            string names = string.Join(", ", windows.Select(w => w.Name));
            apps = Gtk.Box(false, 5);
            gtk_widget_set_valign(apps, 3);
            Pack(apps, marks);
            var text = Line(names, "meta");
            gtk_label_set_max_width_chars(text, 1);
            Pack(apps, text, true);
            StackWhen(apps, apps, width => width < 290);
            profile = Gtk.Box(true, 4);
            gtk_widget_set_valign(profile, 3);
            Pack(profile, Line(setup, "meta"));
            Pack(profile, Line(profiles, "meta"));
        }
        else
        {
            apps = Line("Windows");
            profile = Line("Display profile");
        }
        Size(profile, 132, -1);
        Pack(columns, info, true);
        Pack(columns, apps);
        Pack(columns, profile);
        listColumns.Add((apps, profile, preview));
        return columns;
    }

    void Details(Layout item)
    {
        Clear(panel);
        PlacementButtons.Clear();
        PresetButtons.Clear();
        var profile = MonitorProfiles.Select(item, screens);
        var saved = profile.Windows;
        var placed = MonitorProfiles.Preview(profile, screens);
        bool compatible = CanEdit(item);
        var body = Gtk.Box(true, 0);
        Style(body, "details-body");
        Pack(panel, body, true);
        var title = Gtk.Box(false, 4);
        Size(title, -1, 43);
        Pack(title, Title(item, "heading"), true);
        var rename = Symbol("Rename workspace · F2", "document-edit-symbolic", () => _ = Edit(item, rename: true));
        Enable(rename, compatible);
        Pack(title, rename);
        Pack(title, Symbol("Hide details · F4", "window-close-symbolic", ToggleDetails));
        Pack(body, title);
        var preview = Preview(item, placed);
        Size(preview, -1, 154);
        Pack(body, preview, true);
        var summary = Gtk.Box(false);
        Style(summary, "summary");
        string count = WorkspacePreview.Create(saved).DisplayCount(placed.DistinctBy(w => w.Screen.Id).Count());
        Pack(summary, Line($"{count} · {Count(1 + (item.Profiles?.Length ?? 0), "profile")}"), true);
        Pack(summary, Label(compatible ? Setup(profile, screens) : BackendHint(item)));
        Pack(body, summary);
        var placement = Gtk.Box(false);
        Size(placement, -1, 44);
        Pack(placement, Line("Window placement", "section"), true);
        var edit = IconButton("Edit layout", "view-dual-symbolic", () => _ = Edit(item));
        Enable(edit, compatible);
        Pack(placement, edit);
        Pack(body, placement);
        var table = Gtk.Box(true, 0);
        Style(table, "placement");
        var header = Coordinates(Line("Application"), "Position", "Size", "");
        Style(header, "table-heading");
        Pack(table, header);
        var entries = Gtk.Box(true, 0);
        for (int i = 0; i < saved.Length; i++)
        {
            int index = i;
            var w = placed[i];
            var app = Gtk.Box(false, 6);
            Pack(app, VisualEditor.AppIcon(w));
            var identity = Gtk.Box(true, 2);
            Pack(identity, Line(w.Name, "application-name"));
            Pack(identity, Line(w.Screen.Label + " · " + w.StateLabel, "meta"));
            Pack(app, identity, true);
            var b = w.Bounds;
            string position = $"{b.X - w.Screen.Work.X}, {b.Y - w.Screen.Work.Y}";
            var data = Coordinates(app, position, $"{b.W} × {b.H}", "›");
            var row = ContentButton(data, $"Edit {w.Name} · {w.Screen.Label} · {w.StateLabel} · " +
                $"{position} · {b.W} × {b.H}", () => _ = Edit(item, windowIndex: index));
            Enable(row, compatible);
            Style(row, "placement-row");
            Pack(entries, row);
            PlacementButtons.Add(row);
        }
        var windows = Scroll(entries);
        gtk_scrolled_window_set_propagate_natural_height(windows, true);
        gtk_scrolled_window_set_max_content_height(windows, 192);
        Pack(table, windows);
        Pack(body, table);
        var presets = Gtk.Box(false, 5);
        gtk_box_set_homogeneous(presets, true);
        var (start, available) = WorkspaceBrowser.Arrangement(placed);
        string[] titles = ["Side by side", "Stacked", "Large left", "Grid"];
        for (int i = 0; i < VisualEditor.Presets.Length; i++)
        {
            int index = i;
            var preset = VisualEditor.Presets[index];
            var content = Gtk.Box(true, 2);
            Pack(content, VisualEditor.PresetIcon(preset));
            var label = Label(titles[i], "meta");
            gtk_widget_set_halign(label, 3);
            Pack(content, label);
            var button = ContentButton(content, titles[i] + " · Arrange in editor",
                () => _ = Edit(item, windowIndex: start, preset: index), "preset");
            Enable(button, compatible && available >= preset.Panes.Length);
            if (available < preset.Panes.Length) Tip(button, $"Needs {preset.Panes.Length} windows on one display");
            Pack(presets, button, true);
            PresetButtons.Add(button);
        }
        Pack(body, Label("Arrange in editor", "arrange-label"));
        Pack(body, presets);
        Pack(body, Label(item.FocusMode ? "◎  Other windows minimize on Apply" :
            "Other windows stay open and in place", "details-note"));
        Show(panel);
    }

    static nint Coordinates(nint app, string position, string size, string arrow)
    {
        var data = Gtk.Box(false, 6);
        Pack(data, app, true);
        var origin = Line(position, "digits");
        var dimensions = Line(size, "digits");
        Size(origin, 80, -1);
        Size(dimensions, 96, -1);
        Pack(data, origin);
        Pack(data, dimensions);
        var indicator = Label(arrow);
        Size(indicator, 12, -1);
        Pack(data, indicator);
        return data;
    }

    [DllImport(LIB)] static extern void gtk_widget_set_visible(nint widget, bool visible);
    [DllImport(LIB)] static extern void gtk_paned_set_wide_handle(nint split, bool wide);
    [DllImport(LIB)] static extern void gtk_orientable_set_orientation(nint widget, int orientation);
    [DllImport(LIB)] static extern void gtk_scrolled_window_set_max_content_height(nint scroll, int height);
}
