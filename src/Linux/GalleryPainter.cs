// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using G = Jam.Gtk;

namespace Jam;

internal sealed partial class VisualEditor
{
    internal static nint AppIcon(Live window)
    {
        var area = gtk_drawing_area_new();
        G.Size(area, 20, 20);
        G.gtk_widget_set_valign(area, 3);
        G.Connect(area, "draw", new G.Event((widget, cr, _) =>
        {
            new Painter(widget, cr).AppMark(window, 10, 10, 20);
            return 1;
        }));
        return area;
    }

    internal static nint PresetIcon(Preset preset)
    {
        var area = gtk_drawing_area_new();
        G.Size(area, 33, 20);
        G.Connect(area, "draw", new G.Event((widget, cr, _) =>
        {
            new Painter(widget, cr).Shortcut(preset, G.gtk_widget_get_allocated_width(widget));
            return 1;
        }));
        return area;
    }

    internal static nint Preview(Live[] windows, bool miniature = false, bool detailed = false)
    {
        var area = gtk_drawing_area_new();
        G.Size(area, -1, miniature ? 35 : detailed ? 158 : 98);
        G.Connect(area, "draw", new G.Event((widget, cr, _) =>
        {
            gtk_widget_get_allocation(widget, out var size);
            new Painter(widget, cr).Gallery(windows, size, miniature, detailed);
            return 1;
        }));
        return area;
    }

    sealed partial class Painter
    {
        static Color Hex(string hex)
        {
            int rgb = Convert.ToInt32(hex[1..], 16);
            return new((rgb >> 16) / 255d, ((rgb >> 8) & 255) / 255d, (rgb & 255) / 255d, 1);
        }

        internal void Shortcut(Preset preset, int width)
        {
            foreach (var pane in preset.Panes)
            {
                double scale = 2d / 3;
                Shape(new((width - 32) / 2d + pane.X * scale, pane.Y * scale,
                    pane.Width * scale, pane.Height * scale), 1);
                Ink(text, pane == preset.Panes[0] ? 1 : .55);
                cairo_fill(cr);
            }
        }

        internal void Gallery(Live[] windows, Allocation size, bool miniature, bool detailed)
        {
            // Use the same GTK colors, grid, display labels and app marks as the editor.
            int space = detailed ? Panel() : 0;
            var layout = WorkspacePreview.Create(windows, size.Width, Math.Max(1, size.Height - space));
            if (miniature)
            {
                foreach (var (zone, _) in layout.Stacks)
                {
                    Shape(zone, 1);
                    Ink(text, .7);
                    cairo_fill(cr);
                }
                return;
            }
            if (detailed)
            {
                var displays = windows.Select(w => w.Screen).DistinctBy(d => d.Id).ToArray();
                var captions = VisualEditorGeometry.Captions(layout.Frames, size.Width);
                for (int i = 0; i < displays.Length; i++)
                    Screen(layout.Frames[i], captions[i], displays[i], true);
            }
            else
            {
                foreach (var r in layout.Frames)
                {
                    var bezel = new Rect(r.X - 2, r.Y - 2, r.Width + 4, r.Height + 4);
                    Shape(bezel, 4);
                    Ink(text, .09);
                    cairo_fill(cr);
                    Outline(bezel, 4, text, .55, 1);
                }
            }
            foreach (var (tile, items) in layout.Stacks)
            {
                if (detailed && items.Length == 1)
                {
                    var item = items[0];
                    Window(new Tile(-1, item, tile, VisualEditorGeometry.Visible(item, item.Screen)), false, resizeGrip: false);
                }
                else Thumbnail(tile, items);
            }
        }

        void Thumbnail(Rect r, Live[] items)
        {
            bool minimized = items.All(w => w.Minimized);
            cairo_save(cr);
            Shape(r, 4);
            cairo_clip(cr);
            Ink(surface);
            cairo_paint(cr);
            Ink(minimized ? text : accent, minimized ? .13 : .035);
            cairo_paint(cr);
            Ink(text, .13);
            cairo_rectangle(cr, r.X, r.Y, r.Width, 9);
            cairo_fill(cr);
            if (minimized) cairo_set_dash(cr, [4, 3], 2, 0);
            Outline(r, 4, text, minimized ? 1 : .65, minimized ? 3 : 1.6);
            cairo_set_dash(cr, [], 0, 0);
            foreach (var (item, slot) in WorkspacePreview.Identities(r, items))
                DrawIdentity(slot, item);
            cairo_restore(cr);
        }

        void DrawIdentity(Rect r, Live item)
        {
            if (r.Width >= 14 && r.Height >= 10)
            {
                Ink(text);
                if (item.Maximized)
                {
                    cairo_rectangle(cr, r.Right - 10, r.Y + 2.5, 6, 4.5);
                    cairo_set_line_width(cr, 1);
                    cairo_stroke(cr);
                }
                if (item.Minimized)
                {
                    cairo_rectangle(cr, r.Right - (item.Maximized ? 20 : 10), r.Y + 6, 6, 1.5);
                    cairo_fill(cr);
                }
            }
            if (r.Width >= 23 && r.Height >= 28)
            {
                bool caption = r.Width >= 55 && r.Height >= 52;
                int size = (int)Math.Min(24, Math.Min(r.Width - 5, r.Height - (caption ? 34 : 13)));
                double y = r.Y + (r.Height + 9 - (caption ? 20 : 0)) / 2;
                AppMark(item, r.X + r.Width / 2, y, size);
                if (caption) Label(item.Name, r.X + 4, y + size / 2d + 2, r.Width - 8, text, true);
            }
        }

        internal void AppMark(Live item, double x, double y, int size)
        {
            // Ask GTK only for a simple icon name. Never open saved paths,
            // parse desktop launchers or query a running application.
            var name = Path.GetFileName(item.App.Exe);
            if (Native.CanMatchByApp(item.App) && name.Length > 0 && char.IsAsciiLetterOrDigit(name[0]) &&
                name.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '.' or '_'))
            {
                int scale = gtk_widget_get_scale_factor(widget);
                const int forceSize = 1 << 4;
                var icon = gtk_icon_theme_load_icon_for_scale(gtk_icon_theme_get_default(), name, size, scale, forceSize, 0);
                if (icon != 0)
                {
                    cairo_save(cr);
                    cairo_scale(cr, 1d / scale, 1d / scale);
                    gdk_cairo_set_source_pixbuf(cr, icon, Math.Round((x - size / 2d) * scale), Math.Round((y - size / 2d) * scale));
                    cairo_paint(cr);
                    cairo_restore(cr);
                    G.g_object_unref(icon);
                    return;
                }
            }

            Shape(new(x - size / 2d, y - size / 2d, size, size), size * .27);
            Ink(accent);
            cairo_fill(cr);
            var layout = gtk_widget_create_pango_layout(widget, WorkspacePreview.Initials(item.Name));
            pango_layout_get_pixel_size(layout, out int w, out int h);
            double fit = size * .75 / Math.Max(1, Math.Max(w, h));
            cairo_save(cr);
            cairo_scale(cr, fit, fit);
            cairo_move_to(cr, x / fit - w / 2d, y / fit - h / 2d);
            Ink(onAccent);
            pango_cairo_show_layout(cr, layout);
            G.g_object_unref(layout);
            cairo_restore(cr);
        }
    }

    [DllImport(G.LIB)] static extern nint gtk_icon_theme_get_default();
    [DllImport(G.LIB)] static extern nint gtk_icon_theme_load_icon_for_scale(nint theme, string name, int size, int scale, int flags, nint error);
    [DllImport(Gdk)] static extern void gdk_cairo_set_source_pixbuf(nint cr, nint pixbuf, double x, double y);
    [DllImport(Cairo)] static extern void cairo_scale(nint cr, double x, double y);
    [DllImport(Cairo)] static extern void cairo_set_dash(nint cr, double[] dashes, int count, double offset);
}
