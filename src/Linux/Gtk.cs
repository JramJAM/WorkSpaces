// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;

namespace Jam;

// GTK 3 owns the widget tree. Keep delegates alive exactly as long as their
// native signals, including when switching pages or dismissing menus.
internal static partial class Gtk
{
    internal const string LIB = "libgtk-3.so.0";
    internal const string Object = "libgobject-2.0.so.0";
    internal const string Glib = "libglib-2.0.so.0";
    internal delegate void Signal(nint obj, nint data);
    internal delegate int Event(nint obj, nint ev, nint data);
    internal delegate void Notification(nint obj, nint spec, nint data);
    delegate void DestroyNotify(nint data, nint closure);
    static readonly DestroyNotify release = (data, _) => GCHandle.FromIntPtr(data).Free();

    [DllImport(Object)] static extern ulong g_signal_connect_data(nint obj, string signal, nint fn,
        nint data, DestroyNotify destroy, int flags);
    [DllImport(Object)] internal static extern void g_object_unref(nint obj);
    [DllImport(Glib)] internal static extern void g_free(nint data);
    [DllImport(LIB)] static extern nint gtk_box_new(int orientation, int spacing);
    [DllImport(LIB)] static extern void gtk_box_pack_start(nint box, nint child, bool expand, bool fill, uint pad);
    [DllImport(LIB)] static extern nint gtk_label_new(string text);
    [DllImport(LIB)] internal static extern void gtk_label_set_xalign(nint label, float align);
    [DllImport(LIB)] internal static extern void gtk_label_set_line_wrap(nint label, bool wrap);
    [DllImport(LIB)] internal static extern void gtk_label_set_ellipsize(nint label, int mode);
    [DllImport(LIB)] static extern void gtk_label_set_line_wrap_mode(nint label, int mode);
    [DllImport(LIB)] static extern void gtk_label_set_text(nint label, string text);
    [DllImport(LIB)] static extern nint gtk_button_new_with_label(string text);
    [DllImport(LIB)] internal static extern nint gtk_icon_theme_get_default();
    [DllImport(LIB)] internal static extern bool gtk_icon_theme_has_icon(nint theme, string name);
    [DllImport(LIB)] internal static extern nint gtk_image_new_from_icon_name(string name, int size);
    [DllImport(LIB)] static extern nint gtk_check_button_new_with_label(string text);
    [DllImport(LIB)] static extern bool gtk_toggle_button_get_active(nint check);
    [DllImport(LIB)] static extern void gtk_toggle_button_set_active(nint check, bool active);
    [DllImport(LIB)] static extern nint gtk_scrolled_window_new(nint h, nint v);
    [DllImport(LIB)] static extern void gtk_container_add(nint parent, nint child);
    [DllImport(LIB)] static extern void gtk_container_foreach(nint parent, Signal callback, nint data);
    [DllImport(LIB)] internal static extern void gtk_widget_destroy(nint widget);
    [DllImport(LIB)] internal static extern void gtk_widget_hide(nint widget);
    [DllImport(LIB)] static extern void gtk_widget_show_all(nint widget);
    [DllImport(LIB)] internal static extern nint gtk_widget_get_style_context(nint widget);
    [DllImport(LIB)] static extern void gtk_style_context_add_class(nint context, string name);
    [DllImport(LIB)] static extern void gtk_style_context_remove_class(nint context, string name);
    [DllImport(LIB)] static extern void gtk_widget_set_margin_start(nint widget, int size);
    [DllImport(LIB)] internal static extern void gtk_widget_set_margin_end(nint widget, int size);
    [DllImport(LIB)] static extern void gtk_widget_set_margin_top(nint widget, int size);
    [DllImport(LIB)] static extern void gtk_widget_set_margin_bottom(nint widget, int size);
    [DllImport(LIB)] static extern void gtk_widget_set_tooltip_text(nint widget, string text);
    [DllImport(LIB)] static extern nint gtk_widget_get_accessible(nint widget);
    [DllImport("libatk-1.0.so.0")] static extern void atk_object_set_name(nint obj, string name);
    [DllImport(LIB)] static extern void gtk_widget_grab_focus(nint widget);
    [DllImport(LIB)] static extern void gtk_widget_set_sensitive(nint widget, bool enabled);
    [DllImport(LIB)] static extern void gtk_widget_set_size_request(nint widget, int width, int height);
    [DllImport(LIB)] internal static extern int gtk_widget_get_allocated_width(nint widget);
    [DllImport(LIB)] internal static extern int gtk_widget_get_allocated_height(nint widget);
    [DllImport(LIB)] internal static extern nint gtk_window_get_focus(nint window);
    [DllImport(LIB)] internal static extern void gtk_box_set_spacing(nint box, int spacing);
    [DllImport(LIB)] internal static extern void gtk_entry_set_placeholder_text(nint entry, string text);
    [DllImport(LIB)] internal static extern void gtk_editable_select_region(nint entry, int start, int end);
    [DllImport(LIB)] internal static extern nint gtk_paned_new(int orientation);
    [DllImport(LIB)] internal static extern void gtk_paned_pack1(nint paned, nint child, bool resize, bool shrink);
    [DllImport(LIB)] internal static extern void gtk_paned_pack2(nint paned, nint child, bool resize, bool shrink);
    [DllImport(LIB)] internal static extern void gtk_paned_set_position(nint paned, int position);
    [DllImport(LIB)] internal static extern int gtk_paned_get_position(nint paned);
    [DllImport(LIB)] static extern void gtk_orientable_set_orientation(nint widget, int orientation);
    [DllImport(LIB)] internal static extern void gtk_widget_set_valign(nint widget, int alignment);
    [DllImport(LIB)] static extern nint gtk_entry_new();
    [DllImport(LIB)] static extern void gtk_entry_set_max_length(nint entry, int limit);
    [DllImport(LIB)] internal static extern void gtk_entry_set_text(nint entry, string text);
    [DllImport(LIB)] static extern nint gtk_entry_get_text(nint entry);
    [DllImport(LIB)] static extern nint gtk_combo_box_text_new();
    [DllImport(LIB)] static extern void gtk_combo_box_text_append_text(nint combo, string text);
    [DllImport(LIB)] static extern int gtk_combo_box_get_active(nint combo);
    [DllImport(LIB)] internal static extern void gtk_combo_box_set_active(nint combo, int index);

    internal static ulong Connect(nint widget, string signal, Delegate callback)
    {
        var handle = GCHandle.Alloc(callback);
        ulong id = g_signal_connect_data(widget, signal, Marshal.GetFunctionPointerForDelegate(callback),
            GCHandle.ToIntPtr(handle), release, 0);
        if (id == 0)
        {
            handle.Free();
            throw new InvalidOperationException("Unsupported GTK signal " + signal);
        }
        return id;
    }

    internal static void On(nint widget, string signal, Action callback) =>
        Connect(widget, signal, new Signal((_, _) => callback()));
    internal static nint Box(bool vertical, int spacing = 8) => gtk_box_new(vertical ? 1 : 0, spacing);
    // Reflow outside GTK's size allocation pass and ignore queued work for a replaced page.
    internal static void OnResize(nint widget, Action<int, int> resized)
    {
        bool pending = false, destroyed = false;
        int width = 0, height = 0;
        On(widget, "destroy", () => destroyed = true);
        Connect(widget, "size-allocate", new Notification((_, _, _) =>
        {
            if (pending || destroyed) return;
            pending = true;
            new GtkContext().Post(_ =>
            {
                pending = false;
                if (destroyed) return;
                var size = (gtk_widget_get_allocated_width(widget), gtk_widget_get_allocated_height(widget));
                if (size == (width, height)) return;
                (width, height) = size;
                resized(width, height);
            }, null);
        }));
    }
    internal static void StackWhen(nint container, nint box, Func<int, bool> narrow)
    {
        // GTK ignores resize requests made inside a size allocation. Reflow
        // on the next main loop iteration, unless the page has gone away.
        bool stacked = false, pending = false, destroyed = false;
        On(box, "destroy", () => destroyed = true);
        Connect(container, "size-allocate", new Notification((_, _, _) =>
        {
            if (pending || destroyed || stacked == narrow(gtk_widget_get_allocated_width(container))) return;
            pending = true;
            new GtkContext().Post(_ =>
            {
                pending = false;
                if (destroyed) return;
                stacked = narrow(gtk_widget_get_allocated_width(container));
                gtk_orientable_set_orientation(box, stacked ? 1 : 0);
            }, null);
        }));
    }
    internal static void Pack(nint box, nint child, bool expand = false) =>
        gtk_box_pack_start(box, child, expand, true, 0);
    internal static nint Label(string text, string? style = null)
    {
        var label = gtk_label_new(text);
        gtk_label_set_xalign(label, 0);
        gtk_label_set_line_wrap(label, true);
        gtk_label_set_line_wrap_mode(label, 2);
        if (style != null) Style(label, style);
        return label;
    }
    internal static void Text(nint label, string text) => gtk_label_set_text(label, text);
    internal static nint Button(string text, Action click, string? style = null)
    {
        var button = gtk_button_new_with_label(text);
        if (style != null) Style(button, style);
        On(button, "clicked", click);
        gtk_widget_set_valign(button, 3);
        return button;
    }
    internal static void ButtonSymbol(nint button, string icon, string caption)
    {
        Clear(button);
        Style(button, "editor-symbol");
        var child = gtk_icon_theme_has_icon(gtk_icon_theme_get_default(), icon)
            ? gtk_image_new_from_icon_name(icon, 1) : Label(caption);
        Add(button, child);
        Show(child);
        Name(button, caption);
        Tip(button, caption);
    }
    internal static nint Check(string text, bool active, Action<bool> toggled)
    {
        var check = gtk_check_button_new_with_label(text);
        Active(check, active);
        On(check, "toggled", () => toggled(Active(check)));
        return check;
    }
    internal static bool Active(nint check) => gtk_toggle_button_get_active(check);
    internal static void Active(nint check, bool active) => gtk_toggle_button_set_active(check, active);
    internal static nint Scroll(nint child)
    {
        var scroll = gtk_scrolled_window_new(0, 0);
        Add(scroll, child);
        return scroll;
    }
    internal static void Add(nint parent, nint child) => gtk_container_add(parent, child);
    internal static void Clear(nint container) =>
        gtk_container_foreach(container, (child, _) => gtk_widget_destroy(child), 0);
    internal static void Show(nint widget) => gtk_widget_show_all(widget);
    internal static void Style(nint widget, string cssClass, bool add = true)
    {
        var context = gtk_widget_get_style_context(widget);
        if (add) gtk_style_context_add_class(context, cssClass);
        else gtk_style_context_remove_class(context, cssClass);
    }
    internal static void Margin(nint widget, int margin)
    {
        gtk_widget_set_margin_start(widget, margin);
        gtk_widget_set_margin_end(widget, margin);
        gtk_widget_set_margin_top(widget, margin);
        gtk_widget_set_margin_bottom(widget, margin);
    }
    internal static void Tip(nint widget, string tooltip) => gtk_widget_set_tooltip_text(widget, tooltip);
    internal static void Name(nint widget, string accessible) =>
        atk_object_set_name(gtk_widget_get_accessible(widget), accessible);
    internal static void Focus(nint widget) => gtk_widget_grab_focus(widget);
    internal static void Enable(nint widget, bool enabled) => gtk_widget_set_sensitive(widget, enabled);
    internal static void Size(nint widget, int width, int height) => gtk_widget_set_size_request(widget, width, height);
    internal static nint Entry(string text, string name)
    {
        var entry = gtk_entry_new();
        gtk_entry_set_max_length(entry, 64);
        gtk_entry_set_text(entry, text);
        Name(entry, name);
        return entry;
    }
    internal static string Read(nint entry) => Marshal.PtrToStringUTF8(gtk_entry_get_text(entry))!;
    internal static nint Combo(IEnumerable<string> options, int index, Action<int> changed)
    {
        var combo = gtk_combo_box_text_new();
        foreach (var text in options) gtk_combo_box_text_append_text(combo, text);
        gtk_combo_box_set_active(combo, index);
        On(combo, "changed", () => changed(gtk_combo_box_get_active(combo)));
        return combo;
    }
}
