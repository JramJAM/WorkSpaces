// Copyright (C) 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0

using System.Runtime.InteropServices;
using System.Security.Cryptography;
using static Jam.Gtk;

namespace Jam;

internal sealed partial class MainWindow
{
    [DllImport(LIB)] static extern void gtk_application_add_window(nint app, nint window);
    [DllImport("libgdk-3.so.0")] static extern nint gdk_display_get_default();
    [DllImport(Gtk.Object)] static extern nint g_type_name_from_instance(nint instance);
    internal static string? DisplayType => Marshal.PtrToStringUTF8(g_type_name_from_instance(gdk_display_get_default()));

    [DllImport(Gdk)] static extern nint gdk_display_get_monitor_at_point(nint display, int x, int y);
    [DllImport(Gdk)] static extern void gdk_monitor_get_geometry(nint monitor, out Allocation rect);

    // GNOME reports work areas through the companion. Match them to GTK's logical
    // monitor bounds on the UI thread without changing the extension protocol.
    static Display WithMonitorBounds(Display screen)
    {
        var work = screen.Work;
        var monitor = gdk_display_get_monitor_at_point(gdk_display_get_default(),
            work.X + work.W / 2, work.Y + work.H / 2);
        if (monitor == 0) return screen;
        gdk_monitor_get_geometry(monitor, out var r);
        var bounds = new Box(r.X, r.Y, r.Width, r.Height);
        if (!bounds.Valid || bounds.X > work.X || bounds.Y > work.Y ||
            bounds.X + bounds.W < work.X + work.W || bounds.Y + bounds.H < work.Y + work.H)
            return screen;
        return screen with { MonitorBounds = bounds };
    }

    [DllImport(Gdk)] static extern int gdk_display_get_n_monitors(nint display);

    // Desktop names and session variables may be missing or refer to the parent
    // session. Only offer pairing when Shell actually owns its session bus name.
    Appeared? shellAppeared;
    Vanished? shellVanished;
    uint shellWatch;
    bool shellAvailable;

    void WatchShell()
    {
        shellAppeared = (_, _, _, _) => ShellChanged(true);
        shellVanished = (_, _, _) => ShellChanged(false);
        shellWatch = g_bus_watch_name(2, "org.gnome.Shell", 0, shellAppeared, shellVanished, 0, 0);
    }

    void StopShellWatch()
    {
        if (shellWatch != 0) g_bus_unwatch_name(shellWatch);
        shellWatch = 0;
    }

    void ShellChanged(bool available)
    {
        if (Closed || shellAvailable == available) return;
        shellAvailable = available;
        if (!available && desktop is GnomeDesktop gnome)
        {
            gnome.Revoke();
            AccessEnded();
        }
        RefreshHome();
        UpdateIndicator();
    }

    void AccessEnded()
    {
        pending = null;
        if (Editor == null) return;
        RefreshDraft = null;
        Enable(EditorControls.Refresh, false);
        Tell("GNOME access ended. You can save this draft, then reconnect from the workspace list.");
    }

    // Keep X11 and native Wayland captures distinct. A unique executable
    // match must never silently substitute a window from the other backend.
    bool Compatible(Layout item) => MonitorProfiles.All(item).All(profile =>
        profile.Windows.All(w => (w.Handle < 0) == (desktop is GnomeDesktop)));

    bool CanEdit(Layout item) => (nativeWayland && !supported) || Compatible(item);

    string BackendHint(Layout item) => item.Windows[0].Handle < 0
        ? "Connect to GNOME on Wayland to arrange these windows."
        : nativeWayland ? "Use an X11 session or select XWayland if available to arrange these windows."
        : limitation;

    // Even probing DISPLAY can start XWayland. Keep that adapter dormant
    // until the user explicitly requests access to legacy X11 clients.
    void UseXWayland()
    {
        if (Busy || !HomeVisible || supported) return;
        if (!Native.Supported) { Tell(Native.Notice); return; }
        pending = null;
        desktop = new Desktop();
        fallbackSupported = true;
        Home();
    }

    void ConnectionBar()
    {
        if (desktop is GnomeDesktop { Connected: true })
        {
            Pack(connection, Label("GNOME connected  ·  Native Wayland windows on this desktop. Open apps before applying.",
                "dim-label"), true);
            Pack(connection, Button("Disconnect", () => _ = DisconnectWayland()));
        }
        else
        {
            string hint = supported ? "Only XWayland windows are available. Open apps before applying." :
                desktop is GnomeDesktop ? "GNOME access ended. Reconnect to arrange windows." :
                shellAvailable ? "Enable the companion extension to arrange native Wayland windows." :
                "Saved layouts are editable. Native window control requires GNOME Shell and the companion.";
            Pack(connection, Label(hint, "dim-label"), true);
            if (!supported && Environment.GetEnvironmentVariable("DISPLAY")?.StartsWith(':') == true)
                Pack(connection, Button("Use XWayland", UseXWayland));
            if (shellAvailable) Pack(connection, Button("Connect to GNOME", RequestAccess));
        }
        Show(connection);
    }

    void RequestAccess()
    {
        if (Busy || !HomeVisible) return;
        var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
        if (!Confirm("Connect to the JAM WorkSpaces extension?\n\n" +
            $"Your code is {code}. Only allow the GNOME request if it shows this code. " +
            "Access ends when you disconnect, close WorkSpaces or lock the screen. " +
            "Switching connections clears the last Undo.\n\n" +
            "First time? Follow the companion setup in app/README.md.")) return;
        _ = ConnectWayland(code);
    }

    internal Task ConnectWayland(string code) => Work($"Check that GNOME shows {code} before allowing access…", async token =>
    {
        // Wait for the app to regain focus after the GTK confirmation dialog.
        await Task.Delay(300, token);
        var candidate = new GnomeDesktop();
        bool approved = await Task.Run(() => candidate.Connect(code), token);
        if (token.IsCancellationRequested)
        {
            if (approved) await Task.Run(candidate.Release);
            token.ThrowIfCancellationRequested();
        }
        if (!approved)
        {
            Tell("GNOME did not grant access. Check app/README.md, enable the extension and retry from the focused window.");
            return;
        }
        // Undo belongs to the exact windows and desktop that produced it.
        pending = null;
        desktop = candidate;
        Home();
        Tell("Connected. Choose New workspace or apply a Wayland layout.");
    });

    internal Task DisconnectWayland() => Work("Disconnecting from GNOME…", async _ =>
    {
        if (desktop is not GnomeDesktop gnome) return;
        bool released = await Task.Run(gnome.Release);
        pending = null;
        desktop = new Desktop();
        Home();
        Tell(released ? "Disconnected from GNOME. Previous Undo cleared." :
            "Could not confirm disconnection. Close WorkSpaces to end access.");
    });

    async void RefreshMonitors()
    {
        if (Closed) return;
        if (desktop is GnomeDesktop { Connected: true } gnome)
        {
            try { await Task.Run(gnome.Displays); }
            catch (InvalidOperationException) { /* ConnectionBar explains how to reconnect. */ }
            if (Closed || desktop != gnome) return;
            if (gnome.Disconnected) AccessEnded();
        }
        RefreshHome();
    }
}
