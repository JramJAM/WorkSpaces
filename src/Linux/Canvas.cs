// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using G = Jam.Gtk;
using Geometry = Jam.VisualEditorGeometry;

namespace Jam;

internal sealed partial class VisualEditor
{
    readonly record struct Tile(int Index, Live Item, Rect Bounds, Box Placement);
    Rect[] BoardFrames => Frames(board, displays);
    bool SnapEnabled => G.Active(snap);
    Rect? vertical, horizontal;
    string? cursor;

    int labelSpace = 24;
    Rect[] Frames(nint widget, Display[] screens)
    {
        gtk_widget_get_allocation(widget, out var size);
        int inset = Math.Clamp(size.Width / 36, 6, 36);
        return Geometry.Frames(screens, new Size(size.Width - 2 * inset, size.Height), labelSpace)
            .Select(r => r with { X = r.X + inset }).ToArray();
    }

    Tile WindowTile(int i, Rect[] frames)
    {
        var item = choices[i].Item;
        var display = Geometry.Screen(item, displays);
        var bounds = Geometry.Preview(item, display, frames[Array.IndexOf(displays, display)]);
        return new(i, item, bounds, Geometry.Visible(item, display));
    }

    IEnumerable<Tile> Tiles(Rect[] frames)
    {
        // Paint the selection last and hit-test in the opposite order.
        for (int i = 0; i < choices.Count; i++)
            if (i != index && choices[i].Included)
                yield return WindowTile(i, frames);
        if (Current != null) yield return WindowTile(index, frames);
    }

    nint MakeBoard()
    {
        var area = gtk_drawing_area_new();
        G.Size(area, 320, 150);
        G.Tip(area, "Drag to move. Drag a window’s lower-right corner to resize. Escape cancels a drag.");
        const int motion = 1 << 2, press = 1 << 8, release = 1 << 9, keys = 1 << 10, leave = 1 << 13;
        gtk_widget_add_events(area, motion | press | release | keys | leave);
        G.Connect(area, "draw", new G.Event((widget, cr, _) =>
        {
            var painter = new Painter(widget, cr);
            labelSpace = painter.Panel();
            var frames = Frames(widget, displays);
            gtk_widget_get_allocation(widget, out var size);
            var captions = Geometry.Captions(frames, size.Width);
            for (int i = 0; i < displays.Length; i++)
                painter.Screen(frames[i], captions[i], displays[i], choices.Any(c => c.Included &&
                    Geometry.Screen(c.Item, displays) == displays[i]));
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
            if (r.Contains(p)) return (tile.Index, r.Right - p.X < Math.Min(22, r.Width / 2) &&
                r.Bottom - p.Y < Math.Min(22, r.Height / 2));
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

    sealed partial class Painter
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

        internal int Panel()
        {
            var sample = gtk_widget_create_pango_layout(widget, "Mg");
            pango_layout_get_pixel_size(sample, out _, out int height);
            G.g_object_unref(sample);
            captionHeight = height + 8;
            gtk_widget_get_allocation(widget, out var size);
            var r = new Rect(1, 1, Math.Max(1, size.Width - 2), Math.Max(1, size.Height - 2));
            Ink(surface);
            cairo_paint(cr);
            Shape(r, 0);
            Ink(text, .055);
            cairo_fill(cr);
            Ink(text, .15);
            for (int y = 9; y < size.Height - 6; y += 16)
            {
                cairo_rectangle(cr, 0, y, y % 64 == 9 ? 10 : 6, 1.5);
                for (int x = 16; x < size.Width - 6; x += 16)
                    cairo_rectangle(cr, x, y, 1.5, 1.5);
            }
            cairo_fill(cr);
            bool focus = gtk_widget_has_focus(widget) != 0;
            if (focus) Outline(r, 0, accent, 1, 2);
            return captionHeight;
        }

        internal void Screen(Rect frame, Rect label, Display display, bool occupied)
        {
            Shape(frame, 0);
            Ink(text, .065);
            cairo_fill(cr);
            Outline(frame, 0, text, .6, 1);
            if (!occupied && frame.Width > 80 && frame.Height > captionHeight)
                Label("No windows", frame.X, frame.Y + (frame.Height - captionHeight + 8) / 2, frame.Width, text, true);
            if (label.Width < 26) return;
            var caption = display.Label + (display.Primary && label.Width >= 145 ? " · Primary" : "");
            if (label.Width >= (display.Primary ? 230 : 170)) caption += $" · {display.Bounds.W} × {display.Bounds.H}";
            Label(caption, label.X, label.Y, label.Width, text, true);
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
            // Keep the accent panes distinct on a selected menu row.
            Ink(surface);
            cairo_paint(cr);
            foreach (var pane in preset.Panes)
            {
                var r = new Rect(pane.X + .5, pane.Y + .5, pane.Width - 1, pane.Height - 1);
                Shape(r, 2);
                Ink(accent, pane == preset.Panes[0] ? 1 : .6);
                cairo_fill(cr);
                Outline(r, 2, text, .45, 1);
            }
        }

        internal void Window(Tile tile, bool active, bool resizeGrip = true)
        {
            var r = tile.Bounds;
            cairo_save(cr);
            Shape(r, 2);
            cairo_clip(cr);
            Ink(surface);
            cairo_paint(cr);
            if (active)
            {
                Ink(accent, .10);
                cairo_paint(cr);
            }
            var item = tile.Item;
            var state = item.Minimized ? "Minimized" : item.Maximized ? "Maximized" : "";
            var titleColor = active ? onAccent : text;
            Ink(active ? accent : text, active ? 1 : .06);
            cairo_rectangle(cr, r.X, r.Y, r.Width, captionHeight);
            cairo_fill(cr);

            // Keep the name on compact tiles. Larger panes have room for the
            // selected state above the app icon, name and actual work-area size.
            if (r.Width >= 90 && r.Height >= captionHeight * 3 + 36)
            {
                Ink(titleColor);
                double top = Math.Round(r.Y + (captionHeight - 10) / 2);
                cairo_set_line_width(cr, 1);
                cairo_rectangle(cr, r.X + 9, top, 11, 10);
                cairo_rectangle(cr, r.X + 9, top, 11, 3);
                cairo_rectangle(cr, r.X + 9, top + 3, 4, 7);
                cairo_stroke(cr);
                if (active || state != "")
                    Label(active ? "Selected" : state, r.X + 28, r.Y + 4, r.Width - 34, titleColor, false);
                else
                {
                    cairo_rectangle(cr, r.Right - 16, top + 1, 8, 8);
                    cairo_stroke(cr);
                }
                double center = r.X + r.Width / 2;
                int size = r.Height >= captionHeight * 3 + 54 ? 32 : 22;
                double y = r.Y + (r.Height + captionHeight - size - 2 * captionHeight) / 2;
                AppMark(item, center, y + size / 2d, size);
                var name = active && state != "" ? $"{item.Name} · {state}" : item.Name;
                Label(name, r.X + 5, y + size + 6, r.Width - 10, text, true);
                Label($"{tile.Placement.W} × {tile.Placement.H}", r.X + 5, y + size + captionHeight + 5,
                    r.Width - 10, text, true);
            }
            else
            {
                string name = r.Width < 64 ? WorkspacePreview.Initials(item.Name) : item.Name;
                if (state != "") name += $" · {state}";
                if (r.Width > 20 && r.Height > 12)
                    Label(name, r.X + 6, r.Y + 3, r.Width - 12, titleColor, false);
                if (r.Width >= 46 && r.Height >= captionHeight + 36)
                    AppMark(item, r.X + r.Width / 2, r.Y + (r.Height + captionHeight) / 2, 22);
            }
            Outline(r, 2, active ? accent : text, active ? 1 : .75, active ? 4 : 2);
            if (resizeGrip && r.Height >= captionHeight + 14 && r.Width >= 26)
            {
                Ink(active ? accent : text);
                cairo_set_line_width(cr, 1.2);
                double x = r.Right - 5, y = r.Bottom - 5;
                cairo_move_to(cr, x - 4, y);
                cairo_line_to(cr, x, y);
                cairo_line_to(cr, x, y - 4);
                cairo_move_to(cr, x, y);
                cairo_line_to(cr, x - 8, y - 8);
                cairo_line_to(cr, x - 8, y - 4);
                cairo_move_to(cr, x - 8, y - 8);
                cairo_line_to(cr, x - 4, y - 8);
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
