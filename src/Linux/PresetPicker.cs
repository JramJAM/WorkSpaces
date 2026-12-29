// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using G = Jam.Gtk;

namespace Jam;

internal sealed partial class VisualEditor
{
    // Apply before adding an image renderer. This caps only the text cell's natural
    // width, so long workspace names never force the editor wider than the screen.
    internal static void LimitCaption(nint combo, int characters)
    {
        var cells = gtk_cell_layout_get_cells(combo);
        if (cells == 0) return;
        var text = Marshal.ReadIntPtr(cells);
        g_list_free(cells);
        g_object_set(text, "ellipsize", 3, 0);
        g_object_set(text, "max-width-chars", characters, 0);
    }

    // Keep GTK's text cell and native selection, keyboard and accessibility behavior.
    // GTK uses this same cell layout in the menu and in the closed combo.
    static void AddPresetDiagrams(nint combo)
    {
        var cell = gtk_cell_renderer_pixbuf_new();
        gtk_cell_renderer_set_padding(cell, 3, 0);
        gtk_cell_layout_pack_start(combo, cell, false);
        gtk_cell_layout_reorder(combo, cell, 0);
        gtk_cell_layout_set_cell_data_func(combo, cell, drawPreset, combo, 0);
    }

    delegate void CellData(nint layout, nint cell, nint model, nint iter, nint combo);
    static readonly CellData drawPreset = DrawPreset;

    static void DrawPreset(nint layout, nint cell, nint model, nint iter, nint combo)
    {
        var path = gtk_tree_model_get_path(model, iter);
        if (path == 0) return;
        int index = Marshal.ReadInt32(gtk_tree_path_get_indices(path));
        gtk_tree_path_free(path);
        if ((uint)index >= Presets.Length) return;

        var preset = Presets[index];
        int scale = gtk_widget_get_scale_factor(combo);
        const int width = 32, height = 19;
        var image = cairo_image_surface_create(0, width * scale, height * scale);
        cairo_surface_set_device_scale(image, scale, scale);
        var cr = cairo_create(image);
        try
        {
            cairo_scale(cr, width / (double)preset.Display.W, height / (double)preset.Display.H);
            new Painter(combo, cr).Diagram(preset);
            g_object_set(cell, "surface", image, 0);
        }
        finally
        {
            cairo_destroy(cr);
            cairo_surface_destroy(image);
        }
    }

    [DllImport(G.LIB)] static extern nint gtk_cell_layout_get_cells(nint combo);
    [DllImport(G.Glib)] static extern void g_list_free(nint list);
    [DllImport(G.LIB)] static extern nint gtk_cell_renderer_pixbuf_new();
    [DllImport(G.LIB)] static extern void gtk_cell_renderer_set_padding(nint cell, int x, int y);
    [DllImport(G.LIB)] static extern void gtk_cell_layout_pack_start(nint layout, nint cell, bool expand);
    [DllImport(G.LIB)] static extern void gtk_cell_layout_reorder(nint layout, nint cell, int position);
    [DllImport(G.LIB)] static extern void gtk_cell_layout_set_cell_data_func(nint layout, nint cell, CellData func, nint data, nint destroy);
    [DllImport(G.LIB)] static extern nint gtk_tree_model_get_path(nint model, nint iter);
    [DllImport(G.LIB)] static extern nint gtk_tree_path_get_indices(nint path);
    [DllImport(G.LIB)] static extern void gtk_tree_path_free(nint path);
    [DllImport(G.LIB)] static extern int gtk_widget_get_scale_factor(nint widget);
    [DllImport(G.Object)] static extern void g_object_set(nint obj, string key, nint value, nint end);
    [DllImport(Cairo)] static extern nint cairo_image_surface_create(int format, int width, int height);
    [DllImport(Cairo)] static extern void cairo_surface_set_device_scale(nint surface, double x, double y);
    [DllImport(Cairo)] static extern nint cairo_create(nint surface);
    [DllImport(Cairo)] static extern void cairo_destroy(nint context);
    [DllImport(Cairo)] static extern void cairo_surface_destroy(nint surface);
}
