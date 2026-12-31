// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using static Jam.Gtk;

namespace Jam;

internal sealed partial class MainWindow
{
    // Some desktops have no XEmbed status area. Never hide unless the icon
    // is actually embedded, and reveal the window if the panel goes away.
    [DllImport(LIB)] static extern nint gtk_status_icon_new_from_file(string path);
    [DllImport(LIB)] static extern void gtk_status_icon_set_tooltip_text(nint icon, string text);
    [DllImport(LIB)] static extern bool gtk_status_icon_is_embedded(nint icon);
    [DllImport(LIB)] static extern void gtk_status_icon_set_visible(nint icon, bool visible);
    [DllImport(LIB)] static extern nint gtk_menu_new();
    [DllImport(LIB)] static extern nint gtk_menu_item_new_with_label(string label);
    [DllImport(LIB)] static extern void gtk_menu_shell_append(nint menu, nint item);
    [DllImport(LIB)] static extern void gtk_menu_item_set_submenu(nint item, nint submenu);
    [DllImport(LIB)] static extern void gtk_menu_popup(nint menu, nint shell, nint parent,
        Position position, nint data, uint button, uint time);
    [DllImport(LIB)] static extern void gtk_status_icon_position_menu(nint menu, out int x,
        out int y, out int pushIn, nint icon);
    delegate void Popup(nint icon, uint button, uint time, nint data);
    delegate void Position(nint menu, out int x, out int y, out int pushIn, nint icon);
    static readonly Position position = gtk_status_icon_position_menu;
    nint tray;
    bool hidden, returnToTray;
    internal bool TrayAvailable => indicatorConnected || (tray != 0 && gtk_status_icon_is_embedded(tray));

    internal void StartTray()
    {
        // GtkStatusIcon requires XEmbed and can issue critical warnings
        // on GTK's native Wayland display.
        if (DisplayType == "GdkWaylandDisplay") { WatchIndicator(); return; }
        if (DisplayType != "GdkX11Display") return;
        var level = gtk_main_level();
        tray = gtk_status_icon_new_from_file(Icon);
        gtk_status_icon_set_tooltip_text(tray, "JAM WorkSpaces");
        On(tray, "activate", Present);
        Connect(tray, "popup-menu", new Popup((_, button, time, _) =>
        {
            if (gtk_main_level() != level) return;
            var menu = TrayMenu();
            On(menu, "selection-done", () => gtk_widget_destroy(menu));
            Show(menu);
            gtk_menu_popup(menu, 0, 0, position, tray, button, time);
        }));
        Connect(tray, "notify::embedded", new Notification((_, _, _) =>
        {
            if (Closed) return;
            if (!TrayAvailable) PresentIfHidden();
            RefreshHome();
        }));
        RefreshHome();
    }

    void StopTray()
    {
        StopIndicator();
        if (tray == 0) return;
        gtk_status_icon_set_visible(tray, false);
        g_object_unref(tray);
        tray = 0;
    }

    internal void Hide()
    {
        if (!TrayAvailable || !HomeVisible) return;
        hidden = true;
        gtk_widget_hide(Window);
        UpdateIndicator();
    }

    void PresentIfHidden() { if (hidden) Present(); }

    internal void Present()
    {
        hidden = false;
        gtk_window_present(Window);
        UpdateIndicator();
    }

    internal nint TrayMenu(nint menu = 0)
    {
        bool Ready() => !Closed && HomeVisible && !Busy && supported && !InDialog;
        if (menu == 0) menu = gtk_menu_new();
        static nint Item(nint parent, string text, Action? command, bool enabled = true)
        {
            var item = gtk_menu_item_new_with_label(text);
            gtk_menu_shell_append(parent, item);
            if (command != null) On(item, "activate", command);
            Enable(item, enabled);
            return item;
        }
        Item(menu, "Open JAM WorkSpaces", () => { if (!Closed && !InDialog) Present(); });
        var apply = Item(menu, "Apply workspace", null, Ready() && Layouts.Any(Compatible));
        var submenu = gtk_menu_new();
        gtk_menu_item_set_submenu(apply, submenu);
        foreach (var item in Layouts)
            Item(submenu, item.Name, () => { if (Ready() && Layouts.Contains(item)) _ = Run(item, true); }, Compatible(item));
        var undo = pending;
        Item(menu, undo == null ? "Undo" : "Undo  ·  " + undo.Value.Item.Name, () =>
        {
            if (Ready() && undo is { } snapshot && pending == undo) _ = Run(snapshot.Item);
        }, Ready() && undo != null);
        Item(menu, "Capture new workspace", () =>
        {
            if (!Ready()) return;
            returnToTray = hidden;
            Present();
            _ = Edit(null, true);
        }, Ready());
        if (operation is { } active)
            Item(menu, "Cancel operation", () => { if (operation == active) active.Cancel(); });
        if (!hidden && TrayAvailable) Item(menu, "Hide to tray", () =>
        {
            if (!Closed && !InDialog && !Busy) Hide();
        }, HomeVisible && !Busy);
        Item(menu, "Exit", () => { if (!Closed && !InDialog) RequestClose(); });
        return menu;
    }
}
