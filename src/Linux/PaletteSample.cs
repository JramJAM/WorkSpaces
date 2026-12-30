// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using G = Jam.Gtk;

namespace Jam;

// The fixed workspace sample uses only the candidate palette. Keep it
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
            new Painter(widget, cr).WorkspaceSample(preview.Current, size.Width, size.Height);
            return 1;
        }));
        return sample;
    }

    sealed partial class Painter
    {
        internal void WorkspaceSample(AppPalette theme, int width, int height)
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
            Panel(0, 0, w, 116, "controlBorder", 9);
            Panel(1, 1, w - 2, 114, "appBackground", 8);
            Text("Workspaces", 10, 25, 15);
            Panel(w - 127, 9, 117, 22, "primaryAction");
            Text("+  New workspace", w - 119, 24, 10, "onPrimaryAction");

            // A side-by-side layout and a stacked layout, as in the WPF picker.
            double card = (w - 28) / 2;
            void Layout(double x, bool stacked)
            {
                Panel(x, 38, card, 69, "decorativeBorder", 8);
                Panel(x + 1, 39, card - 2, 67, "surface", 7);
                Panel(x + 7, 45, card - 14, 29, stacked ? "selectedBackground" : "graphicAccent", 5);
                double left = x + (card - 62) / 2;
                if (stacked)
                {
                    Panel(left, 50, 62, 9, "selectedForeground", 2);
                    Panel(left, 61, 62, 9, "selectedForeground", 2);
                    Text("2 windows", x + 7, 93, 10, "secondaryText");
                    Panel(x + card - 44, 80, 37, 20, "secondaryAction");
                    Text("Edit", x + card - 37, 94, 10, "onSecondaryAction");
                }
                else
                {
                    Panel(left, 50, 30, 20, "surface", 2);
                    Panel(left + 32, 50, 30, 20, "surface", 2);
                    Text("Workspace", x + 7, 93, 10);
                    Panel(x + card - 52, 80, 45, 20, "primaryAction");
                    Text("Apply", x + card - 45, 94, 10, "onPrimaryAction");
                }
            }
            Layout(10, false);
            Layout(18 + card, true);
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
    }
}
