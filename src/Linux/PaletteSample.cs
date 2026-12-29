// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using G = Jam.Gtk;

namespace Jam;

// Theme Builder's fixed album sample uses only the candidate palette. Keep it
// independent of the workspace editor, real windows and applied app colors.
internal sealed partial class VisualEditor
{
    [DllImport(Cairo)] static extern void cairo_translate(nint cr, double x, double y);
    [DllImport(Cairo)] static extern void cairo_curve_to(nint cr, double x, double y, double x2, double y2, double x3, double y3);
    [DllImport(Cairo)] static extern void cairo_fill_preserve(nint cr);
    [DllImport(Cairo)] static extern void cairo_select_font_face(nint cr, string name, int slant, int weight);
    [DllImport(Cairo)] static extern void cairo_set_font_size(nint cr, double size);
    [DllImport(Cairo)] static extern void cairo_show_text(nint cr, string text);

    internal static nint PaletteIcon()
    {
        var icon = gtk_drawing_area_new();
        G.Size(icon, 19, 19);
        G.Connect(icon, "draw", new G.Event((widget, cr, _) =>
        {
            gtk_style_context_get_color(gtk_widget_get_style_context(widget), 0, out var ink);
            cairo_set_source_rgba(cr, ink.R, ink.G, ink.B, ink.A);
            cairo_translate(cr, G.gtk_widget_get_allocated_width(widget) / 2d, G.gtk_widget_get_allocated_height(widget) / 2d);
            cairo_scale(cr, 19d / 24, 19d / 24);
            cairo_translate(cr, -12, -12);
            cairo_set_line_width(cr, 1.8);
            cairo_move_to(cr, 12, 2);
            cairo_curve_to(cr, 6, 2, 2, 6, 2, 12);
            cairo_curve_to(cr, 2, 18, 7, 22, 12, 22);
            cairo_curve_to(cr, 15, 22, 15, 20, 14, 18);
            cairo_curve_to(cr, 13, 16, 14, 15, 16, 15);
            cairo_line_to(cr, 18, 15);
            cairo_curve_to(cr, 21, 15, 22, 13, 22, 11);
            cairo_curve_to(cr, 22, 6, 17, 2, 12, 2);
            cairo_stroke(cr);
            foreach (var (x, y) in new[] { (6.5, 12d), (9, 7.5), (14, 6.8), (18, 10) })
            {
                cairo_arc(cr, x, y, 1.6, 0, Math.Tau);
                cairo_fill(cr);
            }
            return 1;
        }));
        return icon;
    }

    internal static nint PaletteSample(PalettePreview preview)
    {
        var sample = gtk_drawing_area_new();
        G.Size(sample, -1, 140);
        G.Connect(sample, "draw", new G.Event((widget, cr, _) =>
        {
            gtk_widget_get_allocation(widget, out var size);
            new Painter(widget, cr).Album(preview.Current, size.Width, size.Height);
            return 1;
        }));
        return sample;
    }

    sealed partial class Painter
    {
        internal void Album(AppPalette theme, int width, int height)
        {
            void Panel(double x, double y, double w, double h, string role, double r = 4)
            {
                Shape(new Rect(x, y, w, h), r);
                Ink(Hex(theme.Color(role)));
                cairo_fill(cr);
            }
            void Text(string caption, double x, double baseline, double size, string role = "primaryText")
            {
                cairo_select_font_face(cr, "Sans", 0, 1);
                cairo_set_font_size(cr, size);
                Ink(Hex(theme.Color(role)));
                cairo_move_to(cr, x, baseline);
                cairo_show_text(cr, caption);
            }

            cairo_save(cr);
            double scale = Math.Min(width / 288d, (height - 24) / 116d);
            if (scale <= 0) { cairo_restore(cr); return; }
            cairo_scale(cr, scale, scale);
            double w = width / scale;
            Shape(new Rect(.5, .5, w - 1, 115), 6);
            cairo_clip(cr);
            Ink(Hex(theme.Color("appBackground")));
            cairo_paint(cr);
            Text("Live preview", 9, 17, 12);
            Panel(w - 65, 5, 58, 16, "selectedBackground", 8);
            Text("Normal", w - 55, 16, 9, "selectedForeground");
            Panel(6, 26, w - 12, 84, "surface", 5);
            Panel(6, 26, 64, 84, "navigationBackground");
            Text("Gallery", 14, 43, 11, "navigationText");
            Text("Library", 14, 61, 9, "navigationText");
            Panel(10, 66, 55, 17, "selectedBackground");
            Text("Albums", 14, 78, 9, "selectedForeground");
            Text("Favorites", 14, 98, 9, "navigationText");
            Text("Edit album", 75, 43, 11);
            cairo_save(cr);
            cairo_translate(cr, 75, 49);
            AlbumLandscape(theme, (int)(w - 185), 54);
            cairo_restore(cr);
            Text("Album name", w - 103, 59, 9, "secondaryText");
            Panel(w - 103, 64, 90, 17, "inputBackground");
            Text("Weekend away", w - 98, 76, 9, "inputText");
            Panel(w - 59, 86, 46, 17, "primaryAction");
            Text("Save", w - 49, 98, 10, "onPrimaryAction");
            cairo_restore(cr);

            double step = (width + 3) / 5d;
            foreach (var (i, key) in ThemeFile.Swatches.Index())
            {
                Shape(new Rect(i * step + .5, height - 14.5, step - 4, 14), 3);
                Ink(Hex(theme.Swatch(key)));
                cairo_fill_preserve(cr);
                cairo_set_source_rgba(cr, .52, .55, .6, .65);
                cairo_set_line_width(cr, 1);
                cairo_stroke(cr);
            }
        }

        void AlbumLandscape(AppPalette theme, int width, int height)
        {
            Color Lookup(string key) => Hex(ThemeFile.Swatches.Contains(key) ? theme.Swatch(key) : theme.Color(key));
            void Fill(string key, double opacity = 1)
            {
                Ink(Lookup(key), opacity);
                cairo_fill(cr);
            }
            void Gradient(int top, int bottom, params (double Offset, string Key)[] stops)
            {
                var gradient = cairo_pattern_create_linear(0, top, 0, bottom);
                foreach (var (offset, key) in stops)
                {
                    var c = Lookup(key);
                    cairo_pattern_add_color_stop_rgb(gradient, offset, c.R, c.G, c.B);
                }
                cairo_set_source(cr, gradient);
                cairo_pattern_destroy(gradient);
                cairo_rectangle(cr, 0, top, 600, bottom - top);
                cairo_fill(cr);
            }
            void Ridge(string key, double opacity, params double[] points)
            {
                cairo_move_to(cr, points[0], points[1]);
                for (var i = 2; i < points.Length; i += 2) cairo_line_to(cr, points[i], points[i + 1]);
                Fill(key, opacity);
            }

            // The same seeded landscape is redrawn in the current palette at any scale.
            var random = new Random(1945);
            double Next() => random.NextDouble();
            void Pines(int x, int count, int step, int y, double scale)
            {
                for (int i = 0; i < count; i++)
                {
                    cairo_save(cr);
                    cairo_translate(cr, x + step * i, y + i * .48);
                    double size = scale * (.25 + Next() * .8) * (1 - .63 * i / count);
                    cairo_scale(cr, size, size);
                    Ridge("s2", 1, 0,-75, 6,-55, 3,-56, 9,-41, 5,-42, 12,-26, 7,-27, 15,-11,
                        9,-12, 17,0, -17,0, -10,-11, -16,-10, -7,-29, -11,-29, -5,-45, -8,-45, -3,-57, -5,-57);
                    cairo_restore(cr);
                }
            }

            cairo_save(cr);
            cairo_rectangle(cr, 0, 0, width, height);
            cairo_clip(cr);
            cairo_scale(cr, width / 600d, height / 300d);
            Gradient(0, 211, (0, "alternateSurface"), (.63, "s4"), (1, "graphicAccent"));
            for (int i = 0; i < 43; i++)
            {
                cairo_arc(cr, Next() * 600, Next() * 108, Next() * .95 + .4, 0, Math.Tau);
                Fill("s1", .4 + Next() * .45);
            }
            cairo_save(cr);
            cairo_translate(cr, 410, 94);
            cairo_scale(cr, 600d / width, 300d / height);
            cairo_arc(cr, 0, 0, Math.Min(width * .069, height * .17), 0, Math.Tau);
            Fill("graphicAccent");
            cairo_restore(cr);
            Ridge("s1", .37, 308,107, 345,104, 366,100, 387,102, 463,107);
            Ridge("s1", .37, 38,83, 95,76, 123,79, 172,83);
            Ridge("s4", 1, 0,156, 61,116, 128,158, 188,118, 231,144, 319,89, 356,126, 374,116, 408,141,
                487,90, 509,101, 557,66, 600,83, 600,207, 0,207);
            Ridge("s5", .54, 0,164, 80,136, 148,171, 211,118, 234,139, 312,100, 292,134, 315,127,
                345,161, 407,145, 468,111, 487,90, 501,121, 543,101, 600,53, 600,207, 0,207);
            Ridge("s5", 1, 0,178, 45,133, 73,141, 115,102, 137,119, 213,56, 238,81, 259,87,
                292,120, 307,113, 387,170, 413,161, 458,191, 458,208, 0,208);
            Ridge("primaryText", 1, 82,132, 115,102, 137,119, 213,56, 238,81, 259,87, 292,120, 253,96,
                249,106, 234,97, 221,81, 214,100, 205,94, 190,116, 191,105, 159,127, 157,116, 134,131,
                118,113, 111,125, 106,121);
            Ridge("s4", .56, 213,56, 185,100, 157,116, 134,131, 163,98);
            Ridge("s2", .58, 0,130, 92,160, 128,151, 198,176, 220,168, 307,200, 325,205, 0,205);
            Ridge("s2", .58, 600,106, 562,99, 487,147, 464,142, 369,178, 332,196, 302,206, 600,206);
            Gradient(203, 300, (0, "s4"), (1, "s5"));
            Ridge("s5", .55, 0,203, 600,203, 547,218, 481,214, 388,241, 404,224, 358,219, 307,207,
                272,226, 223,248, 180,229, 115,228, 0,274);
            for (int i = 0; i < 65; i++)
            {
                cairo_rectangle(cr, Next() * 600, 204 + Next() * 94, Next() * 52, Next() * 1.5);
                Fill("s1", .3);
            }
            for (int i = 0; i < 24; i++)
            {
                cairo_rectangle(cr, 386 + Next() * 34, 205 + i * 3, Next() * 50, 2.3 - i * .07);
                Fill("graphicAccent", .9);
            }
            Ridge("s2", 1, 0,171, 54,177, 99,193, 132,192, 186,203, 257,209, 0,215);
            Ridge("s2", 1, 600,139, 558,151, 533,166, 507,170, 466,186, 409,191, 361,200, 310,204, 600,205);
            Pines(0, 52, 4, 182, .9);
            Pines(600, 58, -4, 172, 1.05);
            Pines(0, 40, 4, 250, 1.13);
            Pines(600, 36, -4, 254, 1.22);
            Ridge("s2", 1, 0,214, 71,222, 153,254, 203,259, 277,288, 321,300, 0,300);
            Ridge("s2", 1, 600,226, 534,240, 501,264, 454,271, 388,300, 600,300);
            cairo_restore(cr);
        }
    }
}
