// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using G = Jam.Gtk;
using Geometry = Jam.VisualEditorGeometry;

namespace Jam;

internal sealed partial class VisualEditor
{
    readonly record struct Tile(int Index, Live Item, Rect Bounds);
    Rect[] BoardFrames => Frames(board, displays);
    bool SnapEnabled => G.Active(snap);
    Rect? vertical, horizontal;
    string? cursor;

    // Editor and home both use a schematic. No desktop pixels or icons are captured.
    internal static nint Preview(WorkspacePreview layout)
    {
        var area = gtk_drawing_area_new();
        G.Size(area, WorkspacePreview.Width, WorkspacePreview.Height);
        G.gtk_widget_set_valign(area, 3);
        G.Name(area, layout.Description);
        G.Tip(area, layout.Description);
        G.Connect(area, "draw", new G.Event((widget, cr, _) =>
        {
            var painter = new Painter(widget, cr);
            foreach (var frame in layout.Frames) painter.Screen(frame, null);
            foreach (var tile in layout.Tiles.Reverse()) painter.Thumbnail(WorkspacePreview.InsetTile(tile));
            return 1;
        }));
        return area;
    }

    static Rect[] Frames(nint widget, Display[] screens)
    {
        gtk_widget_get_allocation(widget, out var size);
        return Geometry.Frames(screens, new Size(size.Width, size.Height));
    }

    static Rect Bounds(Live item, Display[] screens, Rect[] frames)
    {
        var display = Geometry.Screen(item, screens);
        return Geometry.Preview(item, display, frames[Array.IndexOf(screens, display)]);
    }

    IEnumerable<Tile> Tiles(Rect[] frames)
    {
        // Paint the selection last and hit-test in the opposite order.
        for (int i = 0; i < choices.Count; i++)
            if (i != index && choices[i].Included)
                yield return new(i, choices[i].Item, Bounds(choices[i].Item, displays, frames));
        if (Current != null) yield return new(index, Current.Item, Bounds(Current.Item, displays, frames));
    }

    nint MakeBoard()
    {
        var area = gtk_drawing_area_new();
        G.Size(area, 320, 150);
        G.Tip(area, "Drag to move. Drag the selected window’s lower-right corner to resize. Escape cancels a drag.");
        const int motion = 1 << 2, press = 1 << 8, release = 1 << 9, keys = 1 << 10, leave = 1 << 13;
        gtk_widget_add_events(area, motion | press | release | keys | leave);
        G.Connect(area, "draw", new G.Event((widget, cr, _) =>
        {
            var painter = new Painter(widget, cr);
            var frames = Frames(widget, displays);
            painter.Panel();
            for (int i = 0; i < displays.Length; i++) painter.Screen(frames[i], displays[i]);
            foreach (var tile in Tiles(frames)) painter.Window(tile, tile.Index == index);
            if (gesture != null)
            {
                if (vertical is Rect v) painter.Guide(v, true);
                if (horizontal is Rect h) painter.Guide(h, false);
            }
            return 1;
        }));
        G.Connect(area, "button-press-event", new G.Event(Press));
        G.Connect(area, "motion-notify-event", new G.Event(Motion));
        G.Connect(area, "button-release-event", new G.Event((_, e, _) =>
        {
            if (gesture == null || !LeftButton(e)) return 0;
            // GTK can coalesce motion events. Use the actual drop point, too.
            gdk_event_get_state(e, out var modifiers);
            if (gdk_event_get_coords(e, out var x, out var y) != 0) DragToPoint(new Point(x, y), (modifiers & 4) != 0);
            EndDrag();
            return 1;
        }));
        G.Connect(area, "leave-notify-event", new G.Event((_, _, _) => { if (gesture == null) Cursor(null); return 0; }));
        G.Connect(area, "grab-broken-event", new G.Event((_, _, _) => CancelGesture() ? 1 : 0));
        G.Connect(area, "key-press-event", new G.Event(Navigate));
        return area;
    }

    static bool LeftButton(nint e) => gdk_event_get_button(e, out uint button) != 0 && button == 1;

    (int Index, bool Resize) Hit(Rect[] frames, Point p)
    {
        foreach (var tile in Tiles(frames).Reverse())
        {
            var r = tile.Bounds;
            if (r.Contains(p)) return (tile.Index, tile.Index == index &&
                r.Right - p.X < Math.Min(22, r.Width / 2) && r.Bottom - p.Y < Math.Min(22, r.Height / 2));
        }
        return (-1, false);
    }

    int Press(nint widget, nint e, nint data)
    {
        if (!LeftButton(e) || gdk_event_get_coords(e, out var x, out var y) == 0) return 0;
        G.Focus(board);
        var frames = Frames(widget, displays);
        var p = new Point(x, y);
        var hit = Hit(frames, p);
        if (hit.Index < 0) return 0;
        SelectWindow(hit.Index);
        BeginDrag(p, hit.Resize);
        Cursor(hit.Resize ? "se-resize" : "move");
        return 1;
    }

    int Motion(nint widget, nint e, nint data)
    {
        if (gdk_event_get_coords(e, out var x, out var y) == 0) return 0;
        var p = new Point(x, y);
        if (gesture != null)
        {
            gdk_event_get_state(e, out var modifiers);
            if ((modifiers & (1 << 8)) == 0) CancelGesture(); // Lost the implicit button grab.
            else DragToPoint(p, (modifiers & 4) != 0);
            return 1;
        }
        var hit = Hit(Frames(widget, displays), p);
        Cursor(hit.Index < 0 ? null : hit.Resize ? "se-resize" : "move");
        return 0;
    }

    void ShowGuides(Rect? x, Rect? y)
    {
        vertical = x;
        horizontal = y;
        gtk_widget_queue_draw(board);
    }

    void EndDrag()
    {
        gesture = null;
        Cursor(null);
        UpdatePreset();
        gtk_widget_queue_draw(board);
    }

    void Cursor(string? name)
    {
        if (cursor == name) return;
        var window = gtk_widget_get_window(board);
        if (window == 0) return;
        cursor = name;
        var value = name == null ? 0 : gdk_cursor_new_from_name(gtk_widget_get_display(board), name);
        gdk_window_set_cursor(window, value);
        if (value != 0) G.g_object_unref(value);
    }

    int Navigate(nint widget, nint e, nint data)
    {
        gdk_event_get_keyval(e, out var key);
        gdk_event_get_state(e, out var modifiers);
        if (key == 0xff1b && CancelGesture()) return 1;
        if (gesture != null || Current == null || (modifiers & 8) != 0) return 0;
        int step = (modifiers & 4) != 0 ? 1 : 10;
        int dx = key switch { 0xff51 => -step, 0xff53 => step, _ => 0 };
        int dy = key switch { 0xff52 => -step, 0xff54 => step, _ => 0 };
        if (dx == 0 && dy == 0) return 0;
        Nudge(dx, dy, (modifiers & 1) != 0);
        return 1;
    }

    [StructLayout(LayoutKind.Sequential)]
    readonly record struct Color(double R, double G, double B, double A);

    sealed class Painter
    {
        readonly nint widget, cr;
        readonly Color text, surface, accent, onAccent;
        int captionHeight;

        internal Painter(nint widget, nint cr)
        {
            this.widget = widget;
            this.cr = cr;
            var context = gtk_widget_get_style_context(widget);
            Color Lookup(string key, Color fallback) =>
                gtk_style_context_lookup_color(context, key, out var value) != 0 ? value : fallback;
            gtk_style_context_get_color(context, 0, out text);
            surface = Lookup("theme_bg_color", new(1 - text.R, 1 - text.G, 1 - text.B, 1));
            accent = Lookup("theme_selected_bg_color", text);
            onAccent = Lookup("theme_selected_fg_color", surface);
        }

        void Ink(Color color, double opacity = 1) =>
            cairo_set_source_rgba(cr, color.R, color.G, color.B, color.A * opacity);

        void Shape(Rect r, double radius)
        {
            double a = Math.Min(radius, Math.Min(r.Width, r.Height) / 2);
            cairo_new_sub_path(cr);
            cairo_arc(cr, r.Right - a, r.Y + a, a, -Math.PI / 2, 0);
            cairo_arc(cr, r.Right - a, r.Bottom - a, a, 0, Math.PI / 2);
            cairo_arc(cr, r.X + a, r.Bottom - a, a, Math.PI / 2, Math.PI);
            cairo_arc(cr, r.X + a, r.Y + a, a, Math.PI, Math.PI * 1.5);
            cairo_close_path(cr);
        }

        void Outline(Rect r, double radius, Color color, double opacity, double width)
        {
            Shape(r, radius);
            Ink(color, opacity);
            cairo_set_line_width(cr, width);
            cairo_stroke(cr);
        }

        internal void Panel()
        {
            var sample = gtk_widget_create_pango_layout(widget, "Mg");
            pango_layout_get_pixel_size(sample, out _, out int height);
            G.g_object_unref(sample);
            captionHeight = height + 8;
            gtk_widget_get_allocation(widget, out var size);
            var r = new Rect(1, 1, Math.Max(1, size.Width - 2), Math.Max(1, size.Height - 2));
            Shape(r, 8);
            Ink(text, .035);
            cairo_fill(cr);
            bool focus = gtk_widget_has_focus(widget) != 0;
            Outline(r, 8, text, focus ? 1 : .2, focus ? 2 : 1);
        }

        internal void Screen(Rect frame, Display? display)
        {
            double pad = display == null ? 1.5 : 3;
            var bezel = new Rect(frame.X - pad, frame.Y - pad, frame.Width + pad * 2, frame.Height + pad * 2);
            Shape(bezel, 5);
            Ink(text, .065);
            cairo_fill(cr);
            Outline(bezel, 5, text, .6, display == null ? 1 : 1.5);
            if (display == null || frame.Width < 26) return;
            var caption = display.Label + (display.Primary && frame.Width >= 145 ? " · Primary" : "");
            if (frame.Width >= (display.Primary ? 230 : 170)) caption += $" · {display.Work.W} × {display.Work.H}";
            Label(caption, frame.X, frame.Bottom + 6, frame.Width, text, true);
        }

        internal void Guide(Rect r, bool vertical)
        {
            int dx = vertical ? 1 : 6, dy = vertical ? 6 : 1;
            Ink(surface);
            cairo_rectangle(cr, r.X - dx, r.Y - dy, r.Width + 2 * dx, r.Height + 2 * dy);
            cairo_fill(cr);
            Ink(text);
            double length = (vertical ? r.Height : r.Width) + 8;
            for (int i = 0; i < length; i += 12)
            {
                double dash = Math.Min(8, length - i);
                if (vertical) cairo_rectangle(cr, r.X, r.Y - 4 + i, 2, dash);
                else cairo_rectangle(cr, r.X - 4 + i, r.Y, dash, 2);
            }
            cairo_fill(cr);
        }

        internal void Diagram(Preset preset)
        {
            // Keep contrasting gaps even when the menu highlights the active row.
            Ink(surface);
            cairo_paint(cr);
            foreach (var pane in preset.Panes)
            {
                var r = new Rect(pane.X + .5, pane.Y + .5, pane.Width - 1, pane.Height - 1);
                Shape(r, 2);
                Ink(accent);
                cairo_fill(cr);
                Outline(r, 2, text, 1, 1);
            }
        }

        internal void Thumbnail(Rect r)
        {
            Shape(r, 2);
            Ink(surface);
            cairo_fill(cr);
            Shape(r, 2);
            Ink(accent, .35);
            cairo_fill(cr);
            Outline(r, 2, text, .8, 1);
            if (r.Width >= 7 && r.Height >= 8)
            {
                Shape(new Rect(r.X + 1, r.Y + 1, r.Width - 2, 3), 1);
                Ink(accent);
                cairo_fill(cr);
            }
        }

        internal void Window(Tile tile, bool active)
        {
            var r = tile.Bounds;
            cairo_save(cr);
            Shape(r, 5);
            cairo_clip(cr);
            Ink(surface);
            cairo_paint(cr);
            if (active)
            {
                Ink(accent, .10);
                cairo_paint(cr);
            }
            var item = tile.Item;
            var suffix = item.Minimized ? " · Minimized" : item.Maximized ? " · Maximized" : "";
            var title = r.Width < 64 ? $"{tile.Index + 1}" : $"{tile.Index + 1}. {item.Name}{suffix}";
            Ink(active ? accent : text, active ? 1 : .12);
            cairo_rectangle(cr, r.X, r.Y, r.Width, captionHeight);
            cairo_fill(cr);
            if (r.Width > 20 && r.Height > 12)
                Label(title, r.X + 6, r.Y + 3, r.Width - 12, active ? onAccent : text, false);
            Outline(r, 5, active ? accent : text, active ? 1 : .75, active ? 5 : 2);
            if (active)
            {
                Ink(r.Height < captionHeight + 10 ? onAccent : text);
                cairo_set_line_width(cr, 2);
                for (int i = 10; i <= 17; i += 7)
                {
                    cairo_move_to(cr, r.Right - i, r.Bottom - 5);
                    cairo_line_to(cr, r.Right - 5, r.Bottom - i);
                }
                cairo_stroke(cr);
            }
            cairo_restore(cr);
        }

        void Label(string caption, double x, double y, double width, Color color, bool center)
        {
            var layout = gtk_widget_create_pango_layout(widget, caption);
            try
            {
                pango_layout_set_width(layout, (int)(width * 1024));
                pango_layout_set_ellipsize(layout, 3);
                if (center) pango_layout_set_alignment(layout, 1);
                Ink(color);
                cairo_move_to(cr, Math.Round(x), Math.Round(y));
                pango_cairo_show_layout(cr, layout);
            }
            finally { G.g_object_unref(layout); }
        }
    }

    const string Gdk = "libgdk-3.so.0", Cairo = "libcairo.so.2", Pango = "libpango-1.0.so.0";
    [DllImport(G.LIB)] static extern nint gtk_drawing_area_new();
    [DllImport(G.LIB)] static extern void gtk_widget_add_events(nint widget, int mask);
    [DllImport(G.LIB)] static extern int gtk_widget_has_focus(nint widget);
    [DllImport(G.LIB)] static extern nint gtk_widget_get_style_context(nint widget);
    [DllImport(G.LIB)] static extern void gtk_style_context_get_color(nint context, int flags, out Color value);
    [DllImport(G.LIB)] static extern int gtk_style_context_lookup_color(nint context, string name, out Color value);
    [DllImport(G.LIB)] static extern nint gtk_widget_get_window(nint widget);
    [DllImport(G.LIB)] static extern nint gtk_widget_get_display(nint widget);
    [DllImport(Gdk)] static extern int gdk_event_get_button(nint e, out uint button);
    [DllImport(Gdk)] static extern int gdk_event_get_coords(nint e, out double x, out double y);
    [DllImport(Gdk)] static extern int gdk_event_get_keyval(nint e, out uint key);
    [DllImport(Gdk)] static extern int gdk_event_get_state(nint e, out uint modifiers);
    [DllImport(Gdk)] static extern nint gdk_cursor_new_from_name(nint display, string name);
    [DllImport(Gdk)] static extern void gdk_window_set_cursor(nint window, nint cursor);
    [DllImport(G.LIB)] static extern nint gtk_widget_create_pango_layout(nint widget, string text);
    [DllImport(Pango)] static extern void pango_layout_set_width(nint layout, int width);
    [DllImport(Pango)] static extern void pango_layout_get_pixel_size(nint layout, out int width, out int height);
    [DllImport(Pango)] static extern void pango_layout_set_ellipsize(nint layout, int mode);
    [DllImport(Pango)] static extern void pango_layout_set_alignment(nint layout, int alignment);
    [DllImport("libpangocairo-1.0.so.0")] static extern void pango_cairo_show_layout(nint cr, nint layout);
    [DllImport(Cairo)] static extern void cairo_save(nint cr);
    [DllImport(Cairo)] static extern void cairo_restore(nint cr);
    [DllImport(Cairo)] static extern void cairo_new_sub_path(nint cr);
    [DllImport(Cairo)] static extern void cairo_close_path(nint cr);
    [DllImport(Cairo)] static extern void cairo_arc(nint cr, double x, double y, double radius, double start, double end);
    [DllImport(Cairo)] static extern void cairo_rectangle(nint cr, double x, double y, double width, double height);
    [DllImport(Cairo)] static extern void cairo_set_source_rgba(nint cr, double r, double g, double b, double a);
    [DllImport(Cairo)] static extern void cairo_set_line_width(nint cr, double width);
    [DllImport(Cairo)] static extern void cairo_move_to(nint cr, double x, double y);
    [DllImport(Cairo)] static extern void cairo_line_to(nint cr, double x, double y);
    [DllImport(Cairo)] static extern void cairo_stroke(nint cr);
    [DllImport(Cairo)] static extern void cairo_fill(nint cr);
    [DllImport(Cairo)] static extern void cairo_paint(nint cr);
    [DllImport(Cairo)] static extern void cairo_clip(nint cr);
}
