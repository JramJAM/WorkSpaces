// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using static Jam.Gtk;

namespace Jam;

internal sealed partial class MainWindow
{
    // A native Wayland window can't embed an X11 status icon. Only create
    // the optional indicator when a panel watches the session bus.
    const string Ayatana = "libayatana-appindicator3.so.1";
    const string Gio = "libgio-2.0.so.0";
    delegate void Appeared(nint bus, nint name, nint owner, nint data);
    delegate void Vanished(nint bus, nint name, nint data);
    delegate void ConnectionChanged(nint sender, int connected, nint data);
    [DllImport(Gio)] static extern uint g_bus_watch_name(int type, string name, int flags,
        Appeared appeared, Vanished vanished, nint data, nint destroy);
    [DllImport(Gio)] static extern void g_bus_unwatch_name(uint watch);
    [DllImport(Ayatana)] static extern nint app_indicator_new(string id, string icon, int category);
    [DllImport(Ayatana)] static extern void app_indicator_set_menu(nint indicator, nint menu);
    [DllImport(Ayatana)] static extern void app_indicator_set_status(nint indicator, int status);
    [DllImport(Gtk.Object)] static extern nint g_object_ref_sink(nint obj);

    Appeared? appeared;
    Vanished? vanished;
    uint watch, indicatorLevel;
    nint indicator, indicatorMenu;
    bool indicatorConnected, updatingMenu;
    bool InDialog => Picker != null || indicator != 0 && gtk_main_level() != indicatorLevel;

    void WatchIndicator()
    {
        if (!NativeLibrary.TryLoad(Ayatana, out var library)) return;
        try
        {
            foreach (var name in new[] { "app_indicator_new", "app_indicator_set_menu", "app_indicator_set_status" })
                if (!NativeLibrary.TryGetExport(library, name, out _)) return;
        }
        finally { NativeLibrary.Free(library); }
        indicatorLevel = gtk_main_level();
        appeared = (_, _, _, _) =>
        {
            if (Closed || indicator != 0) return;
            indicator = app_indicator_new("jam-workspaces", Icon, 0);
            if (indicator == 0) return;
            Connect(indicator, "connection-changed", new ConnectionChanged((sender, connected, _) =>
            {
                if (Closed || sender != indicator) return;
                indicatorConnected = connected != 0;
                if (!indicatorConnected) PresentIfHidden();
                RefreshHome();
                UpdateIndicator();
            }));
            indicatorMenu = g_object_ref_sink(TrayMenu());
            Show(indicatorMenu);
            app_indicator_set_menu(indicator, indicatorMenu);
            app_indicator_set_status(indicator, 1);
        };
        vanished = (_, _, _) => RemoveIndicator();
        watch = g_bus_watch_name(2, "org.kde.StatusNotifierWatcher", 0, appeared, vanished, 0, 0);
    }

    // D-Bus exports a persistent menu. Refresh it after GTK has finished
    // dispatching the current action, including asynchronous Apply and Undo.
    void UpdateIndicator()
    {
        if (indicatorMenu == 0 || updatingMenu || Closed) return;
        updatingMenu = true;
        SynchronizationContext.Current!.Post(_ =>
        {
            updatingMenu = false;
            if (indicatorMenu == 0 || Closed) return;
            Clear(indicatorMenu);
            Show(TrayMenu(indicatorMenu));
        }, null);
    }

    void RemoveIndicator()
    {
        if (indicator == 0) return;
        var item = indicator;
        indicator = 0;
        indicatorConnected = false;
        app_indicator_set_status(item, 0);
        g_object_unref(item);
        gtk_widget_destroy(indicatorMenu);
        g_object_unref(indicatorMenu);
        indicatorMenu = 0;
        if (Closed) return;
        PresentIfHidden();
        RefreshHome();
    }

    void StopIndicator()
    {
        if (watch != 0) g_bus_unwatch_name(watch);
        watch = 0;
        RemoveIndicator();
    }
}
