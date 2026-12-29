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

    static bool IsGnomeSession()
    {
        var session = Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "";
        return DisplayType == "GdkWaylandDisplay" && Environment.GetEnvironmentVariable("XDG_SESSION_TYPE") == "wayland" &&
            ((session.Length == 0 && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WSL_DISTRO_NAME"))) ||
                session.Contains("GNOME", StringComparison.OrdinalIgnoreCase) ||
                session.Contains("Zorin", StringComparison.OrdinalIgnoreCase));
    }

    // Keep X11 and native Wayland captures distinct. A unique executable
    // match must never silently substitute a window from the other backend.
    bool Compatible(Layout item) => MonitorProfiles.All(item).All(profile =>
        profile.Windows.All(w => (w.Handle < 0) == (desktop is GnomeDesktop)));

    string BackendHint => desktop is GnomeDesktop
        ? "This layout needs X11. Reopen WorkSpaces without connecting to GNOME."
        : "Connect to GNOME to use this Wayland layout.";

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
            var hint = desktop is GnomeDesktop ? "GNOME access ended." :
                fallbackSupported ? "Only XWayland windows are available." : "Wayland window access is off.";
            Pack(connection, Label(hint + " Enable the companion extension to arrange native windows.",
                "dim-label"), true);
            Pack(connection, Button("Connect to GNOME", RequestAccess));
        }
        Show(connection);
    }

    void RequestAccess()
    {
        if (Busy || !HomeVisible) return;
        var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
        if (!Message(Window, "Connect to the JAM WorkSpaces extension?\n\n" +
            $"Your code is {code}. Only allow the GNOME request if it shows this code. " +
            "Access ends when you disconnect, close WorkSpaces or lock the screen. " +
            "Switching connections clears the last Undo.\n\n" +
            "First time? Follow the companion setup in app/README.md.", true)) return;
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
        }
        RefreshHome();
    }
}
