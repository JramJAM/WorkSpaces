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
        return list;
    }

    nint ListColumns(nint info, Layout? item, Live[] windows, string setup, string profiles)
    {
        var columns = Gtk.Box(false, 8);
        nint preview = 0, apps, profile;
        if (item != null)
        {
            preview = VisualEditor.Preview(windows, miniature: true);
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

    [DllImport(LIB)] static extern void gtk_widget_set_visible(nint widget, bool visible);
    [DllImport(LIB)] static extern void gtk_paned_set_wide_handle(nint split, bool wide);
    [DllImport(LIB)] static extern void gtk_orientable_set_orientation(nint widget, int orientation);
    [DllImport(LIB)] static extern void gtk_scrolled_window_set_max_content_height(nint scroll, int height);
}
